using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using JobExperienceWorld.Network;
using JobExperienceWorld.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 장애물 레이스 최고 기록 (지시서 024, 레이스 방의 씬 NetworkObject). 서버 권한:
    /// 완주한 기기가 SubmitRpc(초)를 보내면 서버가 사람(캐릭터 번호, 없으면 접속 번호)마다 최고 기록만 남기고 상위 10개를 NetworkList로 보낸다.
    /// 기록판(출발 홀·골인 옆)은 목록이 바뀔 때만 다시 쓴다. 관제 앱이 Top·ServerReset을 쓴다.
    /// 지시서 039: 종목(_kind)마다 하나씩 등록하고 For(kind)로 찾는다 (레이스·미로 기록이 섞이지 않게).
    /// </summary>
    public class RaceRecords : NetworkBehaviour
    {
        public const int MaxRows = 10;
        public const float MinSeconds = 3f, MaxSeconds = 600f;

        public struct Record : INetworkSerializable, IEquatable<Record>
        {
            public FixedString64Bytes Name;
            public float Seconds;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Name);
                serializer.SerializeValue(ref Seconds);
            }

            public bool Equals(Record other) => Name.Equals(other.Name) && Seconds.Equals(other.Seconds);
        }

        [Tooltip("이 기록판의 종목. 예전 씬(값 없음)은 레이스")]
        [SerializeField] private ZoneKind _kind = ZoneKind.Race;
        [SerializeField] private Text[] _boards = Array.Empty<Text>();

        private NetworkList<Record> _top;
        // 서버만: 사람 키 → (이름, 최고 기록)
        private readonly Dictionary<string, (string name, float seconds)> _best = new Dictionary<string, (string, float)>();

        private static readonly Dictionary<ZoneKind, RaceRecords> ByKind = new Dictionary<ZoneKind, RaceRecords>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ByKind.Clear();

        /// <summary>그 종목의 기록판. 없으면 null (다른 종목으로 대신하지 않는다).</summary>
        public static RaceRecords For(ZoneKind kind) => ByKind.TryGetValue(kind, out var records) && records != null ? records : null;

        public ZoneKind Kind => _kind;

        public IEnumerable<Record> Top
        {
            get
            {
                for (var i = 0; _top != null && i < _top.Count; i++) yield return _top[i];
            }
        }

        private void Awake()
        {
            _top = new NetworkList<Record>();
            if (For(_kind) != null)
            {
                Debug.LogWarning($"[RaceRecords] {_kind} 기록판이 이미 있어 '{name}'은 등록하지 않음");
                return;
            }

            ByKind[_kind] = this;
        }

        public override void OnNetworkSpawn()
        {
            _top.OnListChanged += OnListChanged;
            Redraw();
        }

        public override void OnNetworkDespawn()
        {
            _top.OnListChanged -= OnListChanged;
        }

        public override void OnDestroy()
        {
            if (ByKind.TryGetValue(_kind, out var registered) && registered == this) ByKind.Remove(_kind);
            base.OnDestroy();
        }

        private void OnListChanged(NetworkListEvent<Record> change) => Redraw();

        /// <summary>완주한 기기가 부른다. 서버가 너무 짧거나 긴 기록은 버린다.</summary>
        [Rpc(SendTo.Server)]
        public void SubmitRpc(float seconds, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            if (float.IsNaN(seconds) || seconds < MinSeconds || seconds > MaxSeconds ||
                !NetworkManager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null ||
                !client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player))
            {
                Debug.LogWarning($"[RaceRecords] 클라이언트 {sender} 기록 {seconds:0.00}초 버림");
                return;
            }

            var key = player.CharacterId > 0 ? $"c{player.CharacterId}" : $"p{sender}";
            var name = player.DisplayName;
            if (_best.TryGetValue(key, out var old) && old.seconds <= seconds)
            {
                _best[key] = (name, old.seconds); // 별명이 바뀌었으면 이름만 갱신
            }
            else
            {
                _best[key] = (name, seconds);
                Debug.Log($"[RaceRecords] {name} 최고 기록 {Format(seconds)}");
            }

            Publish();
        }

        public void ServerReset()
        {
            if (!IsServer) return;
            _best.Clear();
            Publish();
            Debug.Log("[RaceRecords] 기록 초기화");
        }

        private void Publish()
        {
            var rows = _best.Values.OrderBy(v => v.seconds).Take(MaxRows).ToList();
            _top.Clear();
            foreach (var (name, seconds) in rows)
            {
                _top.Add(new Record { Name = Truncate(name), Seconds = seconds });
            }
        }

        // FixedString64Bytes는 UTF-8 61바이트까지 (한글 3바이트): 별명은 8자라 넘지 않지만 안전하게 자른다
        private static FixedString64Bytes Truncate(string name)
        {
            while (Encoding.UTF8.GetByteCount(name) > 60) name = name.Substring(0, name.Length - 1);
            return new FixedString64Bytes(name);
        }

        public static string Format(float seconds) => $"{(int)(seconds / 60f)}:{seconds % 60f:00.0}";

        public string BoardText()
        {
            var text = new StringBuilder();
            var rank = 0;
            foreach (var record in Top)
            {
                text.Append($"{++rank}. {record.Name}  {Format(record.Seconds)}\n");
            }

            if (rank == 0) text.Append("아직 완주한 사람이 없어요");
            return text.ToString();
        }

        private void Redraw()
        {
            var text = BoardText();
            foreach (var board in _boards)
            {
                if (board != null) board.text = text;
            }
        }
    }
}
