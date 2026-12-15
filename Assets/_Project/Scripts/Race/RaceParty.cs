using System;
using System.Collections.Generic;
using JobExperienceWorld.Character;
using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Server;
using JobExperienceWorld.World;
using Unity.Netcode;
using UnityEngine;
using Phase = JobExperienceWorld.Race.RacePartyRules.Phase;
using Round = JobExperienceWorld.Race.RacePartyRules.Round;
using EntryState = JobExperienceWorld.Race.RacePartyRules.EntryState;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 레이스 파티 (지시서 052a·052b, 레이스 방의 씬 NetworkObject, 서버 권한).
    /// 비어 있음 → 모이는 중(12초) → 한 판: 레이스 → 버티기 → 결승. 라운드마다 카운트다운(5초) → 진행 → 결과(10초, 결승 15초),
    /// 통과한 사람만 다음 라운드. 결승 1등 = 왕관(다음 판 시작까지). 판이 끝나면 다시 모이는 중.
    /// 레이스·결승 카운트다운은 방 안 사람을 출발 홀로 옮기고 출발 문을 닫는다. 버티기는 참가자를 발판 판(RaceSurvivalPad)에, 나머지는 둘레 길에.
    /// 모이는 중·결과 중에는 출발 문이 열려 있어 예전처럼 혼자 연습·기록 도전을 한다 (RaceTimer·RaceRecords는 그대로).
    /// 레이스 순위는 서버가 각 플레이어의 Feet 위치(레이스 방 기준 x)로 본다: 체크를 순서대로 지나 골인선을 넘은 순서.
    /// 버티기 순위는 끝까지 서 있던 사람 → 오래 버틴 순 (서버가 Feet가 발판 판 위인지 본다).
    /// 규칙 수치는 RacePartyRules. 늦게 온 사람·탈락한 사람은 "유령"(아바타가 푸르스름) — 판이 끝나면 풀린다.
    /// 화면 있는 기기: 유령 색, 내 머리 가까이 들어온 아바타 숨김, 맞은 사람이 날아가는 모습, 왕관, 안내·소리.
    /// 이 오브젝트는 RaceRoom 바로 아래 원점에 있어 로컬 좌표 = 레이스 방 좌표다.
    /// </summary>
    public class RaceParty : NetworkBehaviour
    {
        public struct Entry : INetworkSerializable, IEquatable<Entry>
        {
            public ulong ClientId;
            public byte State; // EntryState
            public byte Rank;  // 완주 순서 (1부터, 0 = 없음)
            public float Seconds;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref ClientId);
                serializer.SerializeValue(ref State);
                serializer.SerializeValue(ref Rank);
                serializer.SerializeValue(ref Seconds);
            }

            public bool Equals(Entry other) =>
                ClientId == other.ClientId && State == other.State && Rank == other.Rank && Seconds.Equals(other.Seconds);
        }

        private const float TickSeconds = 0.1f, VisualSeconds = 0.1f, PlayerListSeconds = 1f;
        private const float NearHeadDistance = 0.7f, HitReportInterval = 0.5f;
        private const float CrownHeight = 0.26f;
        private const ulong NoChampion = ulong.MaxValue;
        // 코인 (지시서 052c, 화면 이름 "코인" = 장식 포인트): 완주 +5, 라운드 통과 +5, 왕관 +20 (2명 이상 판만)
        public const int CoinsFinish = 5, CoinsQualify = 5, CoinsCrown = 20;
        private const float CoinNoteSeconds = 4f;
        private static readonly Color GhostTint = new Color(0.55f, 0.72f, 1f, 1f);
        private static readonly Color CrownColor = new Color(1f, 0.8f, 0.15f, 1f);

        [Tooltip("출발 문 (카운트다운 동안만 켠다)")]
        [SerializeField] private GameObject _gate;
        [Tooltip("순서대로 지나야 하는 체크 x (레이스 방 기준, 오름차순)")]
        [SerializeField] private float[] _checkXs = { 10f, 28f, 48f, 56f };
        [SerializeField] private float _goalX = 74.5f;
        [Tooltip("레이스 방 범위 (x, z 최소·최대, 방 기준)")]
        [SerializeField] private Vector2 _roomMin = new Vector2(-16f, -10f);
        [SerializeField] private Vector2 _roomMax = new Vector2(92f, 10f);
        [Tooltip("버티기 발판 판 (지시서 052b)")]
        [SerializeField] private RaceSurvivalPad _pad;

        // 한 틱에 함께 바뀌면 선언 순서대로 도착한다: 라운드·왕관·참가자를 단계보다 먼저 둬 단계 안내가 새 값을 본다.
        private readonly NetworkVariable<bool> _partyOn = new NetworkVariable<bool>(true);
        private readonly NetworkVariable<byte> _round = new NetworkVariable<byte>((byte)Round.Race);
        private readonly NetworkVariable<int> _seed = new NetworkVariable<int>();
        private readonly NetworkVariable<float> _frozen = new NetworkVariable<float>(-1f); // 버티기가 끝난 시점(초), 진행 중 −1
        private readonly NetworkVariable<ulong> _champion = new NetworkVariable<ulong>(NoChampion);
        private NetworkList<Entry> _entries;
        private readonly NetworkVariable<double> _phaseEnd = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _runStart = new NetworkVariable<double>();
        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>((byte)Phase.Idle);

        // 서버만
        private readonly Dictionary<ulong, int> _nextCheck = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, float> _lastHit = new Dictionary<ulong, float>();
        private double _firstFinish = -1;
        private int _finishCount;
        private float _nextTick;
        private bool _startRequested, _endRequested; // 관제 버튼: 다음 서버 틱에서 처리 (그 틱의 서버 시간으로 계산)
        private int _matchSize; // 이번 판 1라운드 참가 수 (왕관 코인은 2명 이상일 때만)
        private readonly List<Entry> _spotlight = new List<Entry>();

        // 화면 있는 기기
        private readonly List<NetworkPlayer> _players = new List<NetworkPlayer>();
        private readonly Dictionary<NetworkPlayer, (bool ghost, bool hidden)> _shown = new Dictionary<NetworkPlayer, (bool, bool)>();
        private float _nextVisual, _nextPlayerList;
        private int _lastBeep = -1;
        private GameObject _crown;
        private Material _crownMaterial;
        private int _coinNote;
        private float _coinNoteUntil;

        public static RaceParty Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public bool PartyOn => _partyOn.Value;
        public Phase CurrentPhase => (Phase)_phase.Value;
        public Round CurrentRound => (Round)_round.Value;
        /// <summary>지난 결승 1등의 접속 번호 (다음 판 시작까지), 없으면 null.</summary>
        public ulong? Champion => IsSpawned && _champion.Value != NoChampion ? _champion.Value : null;
        public float Remaining => IsSpawned ? Mathf.Max(0f, (float)(_phaseEnd.Value - NetworkManager.ServerTime.Time)) : 0f;
        public int Participants => _entries?.Count ?? 0;

        public IEnumerable<Entry> Entries
        {
            get
            {
                for (var i = 0; _entries != null && i < _entries.Count; i++) yield return _entries[i];
            }
        }

        private void Awake()
        {
            _entries = new NetworkList<Entry>();
            if (Instance != null) Debug.LogWarning($"[RaceParty] 이미 있어 '{name}'은 무시");
            else Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            _phase.OnValueChanged += OnPhaseChanged;
            UpdateGate();
        }

        public override void OnNetworkDespawn()
        {
            _phase.OnValueChanged -= OnPhaseChanged;
            RestoreVisuals();
            if (_pad != null) _pad.Apply(0, -1f);
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_crown != null) Destroy(_crown);
            if (_crownMaterial != null) Destroy(_crownMaterial);
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && Time.time >= _nextTick)
            {
                _nextTick = Time.time + TickSeconds;
                ServerTick();
            }

            UpdateGate();
            UpdatePad();
            if (NetworkVisuals.Renders(this))
            {
                UpdateVisuals();
                UpdateBeeps();
            }
        }

        private void LateUpdate()
        {
            if (IsSpawned && NetworkVisuals.Renders(this)) UpdateCrown();
        }

        private void UpdateGate()
        {
            var closed = _partyOn.Value && CurrentPhase == Phase.Countdown && CurrentRound != Round.Survive;
            if (_gate != null && _gate.activeSelf != closed) _gate.SetActive(closed);
        }

        /// <summary>버티기 발판: 진행 중이면 서버 시간, 결과 중이면 끝난 시점 모양, 그 밖에는 모두 단단함. 모든 기기 (Host 충돌체 포함).</summary>
        private void UpdatePad()
        {
            if (_pad == null) return;
            var elapsed = -1f;
            if (_partyOn.Value && CurrentRound == Round.Survive)
            {
                if (CurrentPhase == Phase.Running) elapsed = Mathf.Max(0f, (float)(NetworkManager.ServerTime.Time - _runStart.Value));
                else if (CurrentPhase == Phase.Results) elapsed = Mathf.Max(0f, _frozen.Value);
            }

            _pad.Apply(_seed.Value, elapsed);
        }

        private bool InRoom(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            return local.x >= _roomMin.x && local.x <= _roomMax.x && local.z >= _roomMin.y && local.z <= _roomMax.y && local.y > -20f;
        }

        // ───────────── 서버 ─────────────

        private void ServerTick()
        {
            var now = NetworkManager.ServerTime.Time;
            if (!_partyOn.Value)
            {
                if (CurrentPhase != Phase.Idle) GoIdle();
                return;
            }

            if (_startRequested)
            {
                _startRequested = false;
                var current = CurrentPhase;
                if (current == Phase.Idle || current == Phase.Gathering)
                {
                    StartMatch(now);
                    return;
                }

                if (current == Phase.Results)
                {
                    AfterResults(now);
                    return;
                }
            }

            if (_endRequested)
            {
                _endRequested = false;
                if (CurrentPhase == Phase.Running)
                {
                    EndRun(now);
                    return;
                }
            }

            switch (CurrentPhase)
            {
                case Phase.Idle:
                    if (AnyoneInRoom()) SetPhase(Phase.Gathering, now + RacePartyRules.GatherSeconds);
                    break;
                case Phase.Gathering:
                    if (!AnyoneInRoom()) GoIdle();
                    else if (now >= _phaseEnd.Value) StartMatch(now);
                    break;
                case Phase.Countdown:
                    if (now >= _phaseEnd.Value)
                    {
                        _runStart.Value = now;
                        _frozen.Value = -1f;
                        var survive = CurrentRound == Round.Survive;
                        SetPhase(Phase.Running, now + (survive ? RacePartyRules.SurviveSeconds : RacePartyRules.MaxRunSeconds));
                        Debug.Log($"[RaceParty] {RacePartyRules.Label(CurrentRound)} 시작: {_entries.Count}명");
                    }
                    break;
                case Phase.Running:
                    if (CurrentRound == Round.Survive) TrackSurvivors(now);
                    else TrackRunners(now);
                    break;
                case Phase.Results:
                    if (now >= _phaseEnd.Value) AfterResults(now);
                    break;
            }
        }

        private void SetPhase(Phase phase, double end)
        {
            _phaseEnd.Value = end;
            _phase.Value = (byte)phase;
        }

        private void GoIdle()
        {
            _entries.Clear();
            _champion.Value = NoChampion;
            _round.Value = (byte)Round.Race;
            SetPhase(Phase.Idle, 0);
        }

        /// <summary>판이 끝났다: 사람이 있으면 모이는 중(왕관은 다음 판 시작까지), 없으면 비어 있음.</summary>
        private void EndMatch(double now)
        {
            if (RacePartyRules.AfterResults(AnyoneInRoom()) == Phase.Gathering)
            {
                _round.Value = (byte)Round.Race;
                SetPhase(Phase.Gathering, now + RacePartyRules.GatherSeconds);
            }
            else GoIdle();
        }

        private IEnumerable<NetworkPlayer> ServerPlayers()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var obj = client.PlayerObject;
                if (obj != null && obj.IsSpawned && obj.TryGetComponent<NetworkPlayer>(out var player) && player.Feet != null)
                    yield return player;
            }
        }

        private bool AnyoneInRoom()
        {
            foreach (var player in ServerPlayers())
                if (InRoom(player.Feet.position)) return true;
            return false;
        }

        /// <summary>새 판: 방 안 사람 모두 참가, 왕관은 내려놓는다.</summary>
        private void StartMatch(double now)
        {
            _champion.Value = NoChampion;
            _entries.Clear();
            foreach (var player in ServerPlayers())
            {
                if (InRoom(player.Feet.position))
                    _entries.Add(new Entry { ClientId = player.OwnerClientId, State = (byte)EntryState.Running });
            }

            if (_entries.Count == 0)
            {
                _round.Value = (byte)Round.Race;
                SetPhase(Phase.Gathering, now + RacePartyRules.GatherSeconds);
                return;
            }

            _matchSize = _entries.Count;
            StartRound(Round.Race, now);
        }

        /// <summary>결과가 끝났다: 통과한 사람(아직 방 안)으로 다음 라운드, 없거나 결승 뒤면 판 끝.</summary>
        private void AfterResults(double now)
        {
            var n = _entries.Count;
            var next = new List<Entry>();
            foreach (var entry in Entries)
            {
                if (!RacePartyRules.IsQualified(entry.State, entry.Rank, n)) continue;
                var player = FindServerPlayer(entry.ClientId);
                if (player != null && InRoom(player.Feet.position))
                    next.Add(new Entry { ClientId = entry.ClientId, State = (byte)EntryState.Running });
            }

            var round = RacePartyRules.NextRound(CurrentRound, next.Count);
            if (round == null)
            {
                Debug.Log($"[RaceParty] 판 끝 ({RacePartyRules.Label(CurrentRound)} 뒤, 다음 참가 {next.Count}명)");
                EndMatch(now);
                return;
            }

            _entries.Clear();
            foreach (var entry in next) _entries.Add(entry);
            StartRound(round.Value, now);
        }

        private void StartRound(Round round, double now)
        {
            _round.Value = (byte)round;
            _nextCheck.Clear();
            _firstFinish = -1;
            _finishCount = 0;
            _frozen.Value = -1f;
            if (round == Round.Survive) _seed.Value = UnityEngine.Random.Range(1, int.MaxValue);
            foreach (var entry in Entries) _nextCheck[entry.ClientId] = 0;

            SetPhase(Phase.Countdown, now + RacePartyRules.CountdownSeconds);
            // 방 안 사람마다 갈 자리를 알린다: 레이스·결승 = 출발 홀, 버티기 = 참가자는 발판(번호대로), 나머지는 둘레 길
            foreach (var player in ServerPlayers())
            {
                if (!InRoom(player.Feet.position)) continue;
                var slot = -1;
                for (var i = 0; i < _entries.Count; i++)
                    if (_entries[i].ClientId == player.OwnerClientId) slot = i;
                MoveRpc((byte)round, slot, RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));
            }

            Debug.Log($"[RaceParty] {RacePartyRules.Label(round)} 카운트다운: {_entries.Count}명");
        }

        private void TrackRunners(double now)
        {
            int finished = 0, running = 0;
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.State == (byte)EntryState.Running)
                {
                    var player = FindServerPlayer(entry.ClientId);
                    if (player == null || !InRoom(player.Feet.position))
                    {
                        entry.State = (byte)EntryState.Left;
                        _entries[i] = entry;
                        Debug.Log($"[RaceParty] 클라이언트 {entry.ClientId} 방을 나감");
                    }
                    else
                    {
                        var next = _nextCheck.TryGetValue(entry.ClientId, out var n) ? n : 0;
                        var x = transform.InverseTransformPoint(player.Feet.position).x;
                        if (RacePartyRules.Advance(_checkXs, _goalX, ref next, x))
                        {
                            entry.State = (byte)EntryState.Finished;
                            entry.Rank = (byte)Mathf.Min(255, ++_finishCount);
                            entry.Seconds = (float)(now - _runStart.Value);
                            _entries[i] = entry;
                            if (_firstFinish < 0) _firstFinish = now;
                            Debug.Log($"[RaceParty] {player.DisplayName} {entry.Rank}등 {RaceRecords.Format(entry.Seconds)}");
                            ServerAward(player, CoinsFinish);
                        }
                        _nextCheck[entry.ClientId] = next;
                    }
                }

                if (entry.State == (byte)EntryState.Finished) finished++;
                else if (entry.State == (byte)EntryState.Running) running++;
            }

            if (RacePartyRules.ShouldEndRun(now, _runStart.Value, _firstFinish, _entries.Count, finished, running, CurrentRound == Round.Final)) EndRun(now);
        }

        private void TrackSurvivors(double now)
        {
            var elapsed = (float)(now - _runStart.Value);
            var standing = 0;
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.State != (byte)EntryState.Running) continue;
                var player = FindServerPlayer(entry.ClientId);
                if (player == null || !InRoom(player.Feet.position))
                {
                    entry.State = (byte)EntryState.Left;
                    _entries[i] = entry;
                    Debug.Log($"[RaceParty] 클라이언트 {entry.ClientId} 방을 나감");
                    continue;
                }

                if (_pad != null && !_pad.OnPad(player.Feet.position))
                {
                    entry.State = (byte)EntryState.Fell;
                    entry.Seconds = elapsed;
                    _entries[i] = entry;
                    Debug.Log($"[RaceParty] {player.DisplayName} 떨어짐 {RaceRecords.Format(elapsed)}");
                    continue;
                }

                standing++;
            }

            if (RacePartyRules.ShouldEndSurvive(elapsed, _entries.Count, standing)) EndRun(now);
        }

        private void EndRun(double now)
        {
            if (CurrentPhase != Phase.Running) return;
            var round = CurrentRound;
            if (round == Round.Survive) RankSurvivors((float)(now - _runStart.Value));
            if (round == Round.Final)
            {
                _champion.Value = NoChampion;
                foreach (var entry in Entries)
                    if (entry.State == (byte)EntryState.Finished && entry.Rank == 1) _champion.Value = entry.ClientId;
            }

            SetPhase(Phase.Results, now + (round == Round.Final ? RacePartyRules.FinalResultSeconds : RacePartyRules.ResultSeconds));
            var qualified = 0;
            foreach (var entry in Entries)
            {
                if (!RacePartyRules.IsQualified(entry.State, entry.Rank, _entries.Count)) continue;
                qualified++;
                if (round != Round.Final) ServerAward(FindServerPlayer(entry.ClientId), CoinsQualify);
            }

            if (round == Round.Final && Champion.HasValue && _matchSize >= 2) ServerAward(FindServerPlayer(Champion.Value), CoinsCrown);
            Debug.Log(round == Round.Final
                ? $"[RaceParty] 결승 끝: 우승 {(Champion.HasValue ? FindServerPlayer(Champion.Value)?.DisplayName ?? $"#{Champion.Value}" : "없음")}"
                : $"[RaceParty] {RacePartyRules.Label(round)} 끝: {_entries.Count}명 중 {qualified}명 통과");
        }

        /// <summary>버티기 끝: 서 있던 사람은 끝까지 버팀(Finished), 순위는 RacePartyRules.SurviveRanks.</summary>
        private void RankSurvivors(float elapsed)
        {
            _frozen.Value = Mathf.Min(elapsed, RacePartyRules.SurviveSeconds);
            var states = new byte[_entries.Count];
            var seconds = new float[_entries.Count];
            for (var i = 0; i < _entries.Count; i++)
            {
                states[i] = _entries[i].State;
                seconds[i] = _entries[i].Seconds;
            }

            var ranks = RacePartyRules.SurviveRanks(states, seconds);
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.State == (byte)EntryState.Running)
                {
                    entry.State = (byte)EntryState.Finished;
                    entry.Seconds = _frozen.Value;
                }

                entry.Rank = ranks[i];
                _entries[i] = entry;
            }
        }

        private NetworkPlayer FindServerPlayer(ulong clientId) =>
            NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null &&
            client.PlayerObject.IsSpawned && client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) && player.Feet != null
                ? player : null;

        /// <summary>서버: 코인 적립 (캐릭터 없이 입장·PC 번호 범위 밖은 안 쌓음) + 그 사람 손 위 줄에 잠깐 "코인 +N".</summary>
        private void ServerAward(NetworkPlayer player, int amount)
        {
            if (player == null || amount <= 0) return;
            var paint = player.GetComponent<PaintPlayerState>();
            var added = paint != null ? paint.ServerAddPoints(amount, "race") : PointsReporter.Add(player.CharacterId, amount, "race");
            if (added) CoinRpc(amount, RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void CoinRpc(int amount, RpcParams rpcParams)
        {
            _coinNote = Time.time < _coinNoteUntil ? _coinNote + amount : amount;
            _coinNoteUntil = Time.time + CoinNoteSeconds;
            PaintSfx.Instance?.Play2D(PaintSfx.Clip.InkPack, 0.5f);
        }

        // ───────────── 서버: 관전 (지시서 052c, SpectatorDirector 레이스 모드) ─────────────

        /// <summary>
        /// 서버: 비출 사람. leader = 아직 달리는 사람 중 가장 앞, 아니면 "통과선 바로 밖"(남은 통과 자리 다음 순서) — 결승·3명 이하는 꼴찌 쪽.
        /// 버티기는 아직 서 있는 사람 중 하나(번갈아). 진행 중이 아니면 null.
        /// </summary>
        public ulong? ServerSpotlight(bool leader)
        {
            if (!IsServer || !_partyOn.Value || CurrentPhase != Phase.Running) return null;
            _spotlight.Clear();
            foreach (var entry in Entries)
                if (entry.State == (byte)EntryState.Running && FindServerPlayer(entry.ClientId) != null) _spotlight.Add(entry);
            if (_spotlight.Count == 0) return null;

            if (CurrentRound == Round.Survive)
                return _spotlight[(int)(Time.unscaledTime / 8f) % _spotlight.Count].ClientId;

            _spotlight.Sort((a, b) => Progress(b.ClientId).CompareTo(Progress(a.ClientId)));
            if (leader) return _spotlight[0].ClientId;
            var n = _entries.Count;
            var spotsLeft = CurrentRound == Round.Final || n <= RacePartyRules.NoEliminationMax
                ? _spotlight.Count - 1
                : RacePartyRules.QualifyCount(n) - Count(EntryState.Finished);
            return _spotlight[Mathf.Clamp(spotsLeft, 0, _spotlight.Count - 1)].ClientId;
        }

        // 코스 진행: 지난 체크 수가 먼저, 같으면 더 앞(x)
        private float Progress(ulong clientId)
        {
            var player = FindServerPlayer(clientId);
            var next = _nextCheck.TryGetValue(clientId, out var n) ? n : 0;
            return next * 1000f + (player != null ? transform.InverseTransformPoint(player.Feet.position).x : 0f);
        }

        /// <summary>관전 화면 한 줄 (서버). 파티가 꺼져 있으면 빈 문자열.</summary>
        public string SpectatorStatus()
        {
            if (!IsSpawned || !_partyOn.Value) return "";
            var seconds = Mathf.CeilToInt(Remaining);
            var n = _entries.Count;
            var round = CurrentRound;
            var label = RacePartyRules.Label(round);
            switch (CurrentPhase)
            {
                case Phase.Gathering:
                    return $"다음 판까지 {seconds}초";
                case Phase.Countdown:
                    return $"{label} · 곧 시작";
                case Phase.Running:
                    if (round == Round.Survive) return $"{label} · 남은 {Count(EntryState.Running)}명 · {seconds}초";
                    return round == Round.Final || n <= RacePartyRules.NoEliminationMax
                        ? $"{label} · 골인 {Count(EntryState.Finished)}/{n} · {seconds}초"
                        : $"{label} · 통과 자리 {Mathf.Max(0, RacePartyRules.QualifyCount(n) - Count(EntryState.Finished))}개 남음 · {seconds}초";
                case Phase.Results:
                    if (round == Round.Final && Champion.HasValue)
                        return $"우승 {FindServerPlayer(Champion.Value)?.DisplayName ?? $"#{Champion.Value}"}";
                    return $"{label} 결과";
                default:
                    return "";
            }
        }

        /// <summary>서버: 모이는 중(또는 대기)이면 바로 새 판, 결과 중이면 바로 다음 라운드.</summary>
        public void ServerStartNow()
        {
            if (IsServer && _partyOn.Value) _startRequested = true;
        }

        /// <summary>서버: 진행 중인 라운드를 바로 결과로.</summary>
        public void ServerEndNow()
        {
            if (IsServer && CurrentPhase == Phase.Running) _endRequested = true;
        }

        /// <summary>서버: 파티 켜기·끄기. 끄면 예전처럼 각자 기록 도전만 (문은 늘 열림).</summary>
        public void ServerSetPartyOn(bool on)
        {
            if (!IsServer || _partyOn.Value == on) return;
            _partyOn.Value = on;
            if (!on) GoIdle();
            Debug.Log($"[RaceParty] 파티 {(on ? "켬" : "끔")}");
        }

        // ───────────── 맞음 → 다른 기기에서 날아가는 모습 ─────────────

        /// <summary>이 기기의 내가 장애물에 맞았다 (RaceObstacle이 부른다). direction = 밀려날 방향 (월드).</summary>
        public void ReportHit(Vector3 direction)
        {
            if (IsSpawned) HitRpc(direction);
        }

        [Rpc(SendTo.Server)]
        private void HitRpc(Vector3 direction, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            var player = FindServerPlayer(sender);
            if (player == null || !InRoom(player.Feet.position) || float.IsNaN(direction.x) ||
                (_lastHit.TryGetValue(sender, out var last) && Time.time - last < HitReportInterval)) return;
            _lastHit[sender] = Time.time;
            FlingRpc(sender, Vector3.ClampMagnitude(direction, 1f));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FlingRpc(ulong clientId, Vector3 direction)
        {
            if (!NetworkVisuals.Renders(this) || (NetworkPlayer.Local != null && NetworkPlayer.Local.OwnerClientId == clientId)) return;
            RefreshPlayers(true);
            foreach (var player in _players)
            {
                if (player == null || player.OwnerClientId != clientId) continue;
                var body = player.GetComponentInChildren<AvatarBody>();
                if (body != null) body.Fling(direction);
                PaintSfx.Instance?.Play(PaintSfx.Clip.Hurt, player.Head != null ? player.Head.position : player.transform.position, 0.5f);
            }
        }

        // ───────────── 카운트다운 시작: 라운드 자리로 ─────────────

        /// <summary>서버 → 방 안 한 사람: 레이스·결승은 출발 홀, 버티기는 slot번 발판(참가자) 또는 둘레 길(slot −1). 페이드로 옮긴다.</summary>
        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void MoveRpc(byte round, int slot, RpcParams rpcParams)
        {
            var local = NetworkPlayer.Local;
            if (local == null) return;
            if ((Round)round != Round.Survive || _pad == null)
            {
                local.MoveRigToZone(ZoneKind.Race, () => { });
                return;
            }

            // 둘레 길 자리: 참가자(떨어지면 갈 곳)는 앞에서부터, 유령은 뒤에서부터 채워 처음엔 겹치지 않게
            var ledge = _pad.LedgePose(slot >= 0 ? slot : 13 - (int)(local.OwnerClientId % 14));
            local.MoveRigTo(slot >= 0 ? _pad.SpawnPose(slot) : ledge, ledge, () => { });
        }

        // ───────────── 화면 있는 기기: 안내 ─────────────

        private Entry? LocalEntry()
        {
            var local = NetworkPlayer.Local;
            if (local == null) return null;
            foreach (var entry in Entries)
                if (entry.ClientId == local.OwnerClientId) return entry;
            return null;
        }

        private bool LocalInRoom()
        {
            var local = NetworkPlayer.Local;
            return local != null && local.Feet != null && InRoom(local.Feet.position);
        }

        private int Count(EntryState state)
        {
            var count = 0;
            foreach (var entry in Entries)
                if (entry.State == (byte)state) count++;
            return count;
        }

        /// <summary>
        /// 유령인가: 판이 진행 중일 때 이번 라운드에 없는 사람(늦게 왔거나 앞 라운드에서 탈락), 버티기에서 떨어진 사람,
        /// 결과가 나온 뒤 통과 못 한 사람. 판이 끝나면(모이는 중) 모두 풀린다.
        /// </summary>
        public bool IsGhost(ulong clientId)
        {
            if (!IsSpawned || !_partyOn.Value) return false;
            var phase = CurrentPhase;
            if (phase == Phase.Idle || phase == Phase.Gathering) return false;
            foreach (var entry in Entries)
            {
                if (entry.ClientId != clientId) continue;
                if (phase == Phase.Results) return !RacePartyRules.IsQualified(entry.State, entry.Rank, _entries.Count);
                return phase == Phase.Running && entry.State == (byte)EntryState.Fell;
            }

            return true;
        }

        private string NameOf(ulong clientId)
        {
            RefreshPlayers(false);
            foreach (var player in _players)
                if (player != null && player.OwnerClientId == clientId) return player.DisplayName;
            return $"#{clientId}";
        }

        private bool LocalIsChampion() => Champion.HasValue && NetworkPlayer.Local != null && NetworkPlayer.Local.OwnerClientId == Champion.Value;

        /// <summary>손 위 판·데스크톱 상단에 쓸 한 줄 (레이스 방 안일 때만). 없으면 null.</summary>
        public string LocalStatus()
        {
            var line = StatusLine();
            if (line != null && Time.time < _coinNoteUntil) line += $" · 코인 +{_coinNote}";
            return line;
        }

        private string StatusLine()
        {
            if (!IsSpawned || !_partyOn.Value || !LocalInRoom()) return null;
            var seconds = Mathf.CeilToInt(Remaining);
            var n = _entries.Count;
            var mine = LocalEntry();
            var round = CurrentRound;
            var label = RacePartyRules.Label(round);
            switch (CurrentPhase)
            {
                case Phase.Gathering:
                    return LocalIsChampion() ? $"우승! 다음 판까지 {seconds}초" : $"다음 판까지 {seconds}초";
                case Phase.Countdown:
                    if (!mine.HasValue) return $"{label} · 유령으로 구경해요";
                    return round == Round.Survive ? $"{label} · 곧 시작 {Mathf.Max(1, seconds)}" : $"{label} · 곧 출발 {Mathf.Max(1, seconds)}";
                case Phase.Running:
                    if (!mine.HasValue) return $"{label} · 유령 ({seconds}초)";
                    if (round == Round.Survive)
                    {
                        if (mine.Value.State == (byte)EntryState.Fell) return $"{label} · 떨어졌어요 ({seconds}초)";
                        var standing = Count(EntryState.Running);
                        return n > RacePartyRules.NoEliminationMax
                            ? $"{label} · 남은 {standing}명 / 통과 {RacePartyRules.QualifyCount(n)}명 · {seconds}초"
                            : $"{label} · 남은 {standing}명 · {seconds}초";
                    }

                    if (mine.Value.State == (byte)EntryState.Finished)
                        return round == Round.Final ? $"결승 {mine.Value.Rank}등 골인!" : $"{label} · {mine.Value.Rank}등 골인! {Verdict(mine.Value, n, round, false)}";
                    return n > RacePartyRules.NoEliminationMax && round != Round.Final
                        ? $"{label} · 골인 {Count(EntryState.Finished)}/{RacePartyRules.QualifyCount(n)}명 통과 · {seconds}초"
                        : $"{label} · 골인 {Count(EntryState.Finished)}/{n} · {seconds}초";
                case Phase.Results:
                    if (!mine.HasValue) return $"{label} 결과 발표 중";
                    if (round == Round.Final) return LocalIsChampion() ? "우승! 왕관을 썼어요" : $"결승 {Place(mine.Value, round)}";
                    return $"{label} 결과: {Place(mine.Value, round)} {Verdict(mine.Value, n, round, true)}";
                default:
                    return null;
            }
        }

        private static string Place(Entry entry, Round round)
        {
            if (entry.State == (byte)EntryState.Left) return "나감";
            if (round == Round.Survive) return entry.Rank > 0 ? $"{entry.Rank}등" : "-";
            return entry.State == (byte)EntryState.Finished ? $"{entry.Rank}등" : "완주 못 함";
        }

        private static string Verdict(Entry entry, int participants, Round round, bool results)
        {
            if (participants <= RacePartyRules.NoEliminationMax) return results ? "· 모두 통과" : "";
            if (RacePartyRules.IsQualified(entry.State, entry.Rank, participants)) return round == Round.Survive ? "· 결승 진출!" : "· 통과!";
            return results ? "· 유령으로 계속!" : "· 아쉽게 탈락";
        }

        private void OnPhaseChanged(byte previous, byte current)
        {
            _lastBeep = -1;
            if (!NetworkVisuals.Renders(this) || !LocalInRoom() || !_partyOn.Value) return;
            var mine = LocalEntry();
            var round = CurrentRound;
            switch ((Phase)current)
            {
                case Phase.Countdown:
                    AnnouncementDisplay.Show(round switch
                    {
                        Round.Race => "레이스 파티 1라운드! 문이 내려가면 달려요",
                        Round.Survive => mine.HasValue ? "2라운드 버티기! 흔들리는 발판에서 옆 칸으로" : "2라운드 버티기 · 둘레에서 구경해요",
                        _ => mine.HasValue ? "결승! 1등이 왕관을 써요" : "결승 · 유령으로 같이 달려요",
                    }, 3f);
                    break;
                case Phase.Running:
                    PaintSfx.Instance?.Play2D(PaintSfx.Clip.Whistle, 0.6f);
                    if (mine.HasValue) AnnouncementDisplay.Show(round == Round.Survive ? "버텨요!" : "출발!", 1.5f);
                    break;
                case Phase.Results:
                    PaintSfx.Instance?.Play2D(PaintSfx.Clip.Whistle, 0.8f);
                    // 결과 줄은 entries 갱신이 늦게 올 수 있어 손 위 판(LocalStatus)이 계속 다시 그린다. 눈앞에는 짧게만.
                    if (round != Round.Final) AnnouncementDisplay.Show(round == Round.Survive ? "버티기 끝!" : "레이스 끝!", 2f);
                    else if (LocalIsChampion()) AnnouncementDisplay.Show("우승! 축하해요", 4f);
                    else AnnouncementDisplay.Show(Champion.HasValue ? $"{NameOf(Champion.Value)} 우승!" : "결승 끝!", 4f);
                    break;
            }
        }

        private void UpdateBeeps()
        {
            if (CurrentPhase != Phase.Countdown || !_partyOn.Value) return;
            var second = Mathf.CeilToInt(Remaining);
            if (second == _lastBeep) return;
            _lastBeep = second;
            if (second >= 1 && LocalInRoom()) PaintSfx.Instance?.Play2D(PaintSfx.Clip.Beep, 0.5f);
        }

        // ───────────── 화면 있는 기기: 유령 색·가까운 아바타 숨김 ─────────────

        private void RefreshPlayers(bool force)
        {
            if (!force && Time.time < _nextPlayerList) return;
            _nextPlayerList = Time.time + PlayerListSeconds;
            _players.Clear();
            _players.AddRange(FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None));
        }

        private void UpdateVisuals()
        {
            if (Time.time < _nextVisual) return;
            _nextVisual = Time.time + VisualSeconds;
            RefreshPlayers(false);

            var local = NetworkPlayer.Local;
            var eye = Camera.main != null ? Camera.main.transform : null;
            var meIn = eye != null && (local == null ? InRoom(eye.position) : LocalInRoom());
            foreach (var player in _players)
            {
                if (player == null || player == local || player.Feet == null) continue;
                var appearance = player.GetComponentInChildren<CharacterAppearance>();
                if (appearance == null) continue;
                var inRoom = InRoom(player.Feet.position);
                var ghost = inRoom && IsGhost(player.OwnerClientId);
                var hidden = meIn && inRoom && player.Head != null && eye != null &&
                             (player.Head.position - eye.position).sqrMagnitude < NearHeadDistance * NearHeadDistance;
                _shown.TryGetValue(player, out var shown);
                if (shown.ghost != ghost) appearance.SetTint(ghost ? GhostTint : Color.white);
                if (shown.hidden != hidden) appearance.SetVisualsHidden(hidden);
                if (ghost || hidden) _shown[player] = (ghost, hidden);
                else _shown.Remove(player);
            }

            // 나간 플레이어 정리
            if (_shown.Count > 0)
            {
                var gone = new List<NetworkPlayer>();
                foreach (var pair in _shown)
                    if (pair.Key == null) gone.Add(pair.Key);
                foreach (var player in gone) _shown.Remove(player);
            }
        }

        // ───────────── 화면 있는 기기: 왕관 (지난 결승 1등, 결승 결과 ~ 다음 판 시작) ─────────────

        private void UpdateCrown()
        {
            Transform head = null;
            var phase = CurrentPhase;
            var show = _partyOn.Value && Champion.HasValue && (phase == Phase.Gathering || (phase == Phase.Results && CurrentRound == Round.Final));
            if (show && !LocalIsChampion() && (NetworkPlayer.Local == null || LocalInRoom()))
            {
                RefreshPlayers(false);
                foreach (var player in _players)
                {
                    if (player == null || player.OwnerClientId != Champion.Value || player.Head == null || player.Feet == null) continue;
                    if (InRoom(player.Feet.position)) head = player.Head;
                }
            }

            if (head == null)
            {
                if (_crown != null && _crown.activeSelf) _crown.SetActive(false);
                return;
            }

            if (_crown == null && !BuildCrown()) return;
            if (!_crown.activeSelf) _crown.SetActive(true);
            _crown.transform.SetPositionAndRotation(head.position + Vector3.up * CrownHeight, Quaternion.Euler(0f, head.eulerAngles.y + Time.time * 40f, 0f));
        }

        /// <summary>왕관: 납작한 원기둥 띠 + 뾰족한 상자 5개 (에셋 없이, 충돌 없음).</summary>
        private bool BuildCrown()
        {
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) return false;
            _crownMaterial = new Material(shader) { name = "RaceCrown (instance)" };
            _crownMaterial.SetColor("_BaseColor", CrownColor);
            _crown = new GameObject("RaceCrown");
            AddCrownPart(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.26f, 0.035f, 0.26f), Quaternion.identity);
            for (var i = 0; i < 5; i++)
            {
                var angle = i * 72f;
                var offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0.07f, 0.11f);
                AddCrownPart(PrimitiveType.Cube, offset, new Vector3(0.055f, 0.055f, 0.055f), Quaternion.Euler(45f, angle, 45f));
            }

            return true;
        }

        private void AddCrownPart(PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            var part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(_crown.transform, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = _crownMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void RestoreVisuals()
        {
            if (_crown != null) _crown.SetActive(false);
            foreach (var pair in _shown)
            {
                if (pair.Key == null) continue;
                var appearance = pair.Key.GetComponentInChildren<CharacterAppearance>();
                if (appearance == null) continue;
                if (pair.Value.ghost) appearance.SetTint(Color.white);
                if (pair.Value.hidden) appearance.SetVisualsHidden(false);
            }

            _shown.Clear();
        }
    }
}
