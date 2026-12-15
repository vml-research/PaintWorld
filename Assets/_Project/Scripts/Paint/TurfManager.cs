using JobExperienceWorld.Network;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JobExperienceWorld.Paint
{
    /// <summary>한 번 칠하기 (서버 → 모든 기기). 늦게 들어온 사람에게 그대로 다시 보내 같은 모양을 찍는다.</summary>
    public struct PaintImpact : INetworkSerializeByMemcpy
    {
        public uint Generation, Sequence;
        public Vector3 Point;
        public Vector3 Normal;
        public float Radius;
        public byte Color;
        public ushort Seed;
    }

    /// <summary>
    /// 아레나 영역 칠하기 (씬에 놓인 NetworkObject, 서버 권한).
    /// - 서버: 모든 PaintableSurface의 칸(25 cm)마다 마지막으로 칠한 색을 기억하고 색별 칸 수를 센다 (GPU 없는 서버에서도 동작).
    ///   색별 칸 수는 초당 4번 NetworkList로 모두에게 보낸다 → 점수판 %.
    /// - 칠하기는 서버가 정해 ImpactRpc로 알리고, 화면이 있는 기기는 공이 도착하는 시간에 맞춰 물감 레이어에 찍는다.
    /// - 최근 칠하기 기록(최대 HistoryLimit개)을 보관해 늦게 들어온 사람에게 나눠 보낸다.
    /// - 클라이언트도 알림을 받을 때 같은 계산으로 칸 색을 갱신한다 → 발자국(ColorAt)용. 점수는 서버 값만 쓴다.
    /// - 운영자 초기화: ServerReset (서버 컨트롤 창 버튼, Host는 F9).
    /// </summary>
    public class TurfManager : NetworkBehaviour
    {
        private const byte NoColor = 255;
        private const float CellHashSize = 1f;
        private const float CountSyncInterval = 0.25f;
        private const int HistoryLimit = 4000;
        private const int HistoryChunk = 120;
        // 칸은 물감 모양(가장자리 들쭉날쭉)의 안쪽만 센다
        private const float CellRadiusScale = 0.85f;

        private readonly NetworkList<int> _colorCounts = new NetworkList<int>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private PaintableSurface[] _surfaces = System.Array.Empty<PaintableSurface>();
        private Vector3[] _cellPositions;
        private Vector3[] _cellNormals;
        private byte[] _owners;
        private int[] _counts;
        private readonly Dictionary<Vector3Int, List<int>> _cellHash = new Dictionary<Vector3Int, List<int>>();
        private readonly List<PaintImpact> _history = new List<PaintImpact>();
        // 같은 NetworkObject의 reliable RPC 순서로 복사 경계와 실시간 입력을 구분한다.
        private uint _generation, _sequence;
        private bool _restoring;
        private readonly List<PaintImpact> _pending = new();
        private readonly Queue<(PaintImpact impact, float due)> _stamps = new();
        private readonly HashSet<ulong> _sending = new();
        internal static uint Generation => Instance != null ? Instance._generation : 0;

        private bool _countsDirty;
        private float _nextCountSync;
        private ushort _seedCounter;
        private bool _visualReady;

        public static TurfManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public int TotalCells => _cellPositions?.Length ?? 0;

        /// <summary>색별 칸 수를 into에 복사한다 (순위 계산용, 053a). 모든 기기에서 쓸 수 있다.</summary>
        public void CopyCounts(List<int> into)
        {
            into.Clear();
            for (var i = 0; i < _colorCounts.Count; i++) into.Add(_colorCounts[i]);
        }

        /// <summary>색별 칠한 비율 (0~100). 모든 기기에서 쓸 수 있다.</summary>
        public float Percent(int color)
        {
            var total = TotalCells;
            return total > 0 && color >= 0 && color < _colorCounts.Count ? _colorCounts[color] * 100f / total : 0f;
        }

        private void Awake()
        {
            Instance = this;
            _surfaces = FindObjectsByType<PaintableSurface>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            System.Array.Sort(_surfaces, (a, b) => a.Index.CompareTo(b.Index));

            // 칸 위치는 정적 물체라 시작할 때 한 번 월드로 바꿔 둔다
            var total = 0;
            foreach (var surface in _surfaces)
            {
                total += surface.CellCount;
            }

            _cellPositions = new Vector3[total];
            _cellNormals = new Vector3[total];
            var index = 0;
            foreach (var surface in _surfaces)
            {
                for (var i = 0; i < surface.CellCount; i++, index++)
                {
                    _cellPositions[index] = surface.CellWorldPosition(i);
                    _cellNormals[index] = surface.CellWorldNormal(i).normalized;
                    var key = HashKey(_cellPositions[index]);
                    if (!_cellHash.TryGetValue(key, out var bucket))
                    {
                        bucket = new List<int>();
                        _cellHash[key] = bucket;
                    }

                    bucket.Add(index);
                }
            }

            _owners = new byte[total];
            for (var i = 0; i < total; i++)
            {
                _owners[i] = NoColor;
            }

            _counts = new int[PaintPalette.Colors.Length];
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _colorCounts.Clear();
                for (var i = 0; i < _counts.Length; i++)
                {
                    _colorCounts.Add(_counts[i]);
                }
            }

            if (NetworkVisuals.Renders(this))
            {
                EnsureVisual();
                if (!IsServer)
                {
                    _restoring = true;
                    RequestHistoryRpc(); // 접속 전에 칠해진 것을 받아 다시 찍는다
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            _sending.Clear();
            _history.Clear();
            _generation++;
            ResetLocal();
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            base.OnDestroy();
        }

        // 화면이 있는 기기에서만 물감 레이어를 만든다 (헤드리스 서버는 GPU가 없음)
        private void EnsureVisual()
        {
            var arena = PaintArena.Instance;
            if (_visualReady || arena == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return;
            }

            _visualReady = true;
            foreach (var surface in _surfaces)
            {
                surface.InitVisual(arena.AvatarOverlayMaterial);
            }
        }

        private void Update()
        {
            while (_stamps.Count > 0 && _stamps.Peek().due <= Time.time)
            {
                var stamp = _stamps.Dequeue().impact;
                if (stamp.Generation == _generation) StampVisual(stamp);
            }

            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (_countsDirty && Time.time >= _nextCountSync)
            {
                ServerFlushCounts();
            }

            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame && IsHost &&
                !JobExperienceWorld.Player.DesktopMenu.BlocksInput)
            {
                ServerReset();
            }
        }

        // ───────────── 서버 ─────────────

        internal void ServerFlushCounts()
        {
            if (!IsServer) return;
            _nextCountSync = Time.time + CountSyncInterval;
            _countsDirty = false;
            for (var i = 0; i < _counts.Length; i++)
                if (_colorCounts[i] != _counts[i]) _colorCounts[i] = _counts[i];
        }

        /// <summary>서버: point 주변 칸을 color로 칠하고, 모든 기기에 delay초 뒤 찍으라고 알린다.</summary>
        public int ServerPaint(Vector3 point, Vector3 normal, float radius, int color, float delay)
        {
            if (!IsServer || !ArenaMatch.CanFire || color < 0 || color >= _counts.Length)
            {
                return 0;
            }

            var impact = new PaintImpact
            {
                Generation = _generation, Sequence = ++_sequence,
                Point = point, Normal = normal.normalized, Radius = radius, Color = (byte)color, Seed = ++_seedCounter,
            };
            var changed = ApplyCells(impact);
            _history.Add(impact);
            if (_history.Count > HistoryLimit)
            {
                _history.RemoveRange(0, _history.Count - HistoryLimit); // 오래된 것은 대부분 덮여 있다
            }

            ImpactRpc(impact, delay);
            return changed;
        }

        public void ServerReset()
        {
            if (!IsServer)
            {
                return;
            }

            ArenaMatch.Instance?.ServerClearResults();
            _generation++;
            _sending.Clear();
            _history.Clear();
            ResetLocal();
            ServerFlushCounts();
            foreach (var gun in PlayerPaintGun.All)
            {
                gun.State?.ServerResetDowns();
            }

            ClearRpc(_generation);
            Debug.Log("[TurfManager] 물감 초기화");
        }

        private int ApplyCells(PaintImpact impact)
        {
            var changed = 0;
            var radius = impact.Radius * CellRadiusScale;
            var min = HashKey(impact.Point - Vector3.one * radius);
            var max = HashKey(impact.Point + Vector3.one * radius);
            var radiusSq = radius * radius;
            for (var x = min.x; x <= max.x; x++)
            for (var y = min.y; y <= max.y; y++)
            for (var z = min.z; z <= max.z; z++)
            {
                if (!_cellHash.TryGetValue(new Vector3Int(x, y, z), out var bucket))
                {
                    continue;
                }

                foreach (var cell in bucket)
                {
                    // 맞은 쪽을 향한 면만 (벽 뒤쪽은 안 칠함) — 셰이더와 같은 기준
                    if ((_cellPositions[cell] - impact.Point).sqrMagnitude > radiusSq || Vector3.Dot(_cellNormals[cell], impact.Normal) < -0.3f)
                    {
                        continue;
                    }

                    var previous = _owners[cell];
                    if (previous == impact.Color)
                    {
                        continue;
                    }

                    if (previous != NoColor)
                    {
                        _counts[previous]--;
                    }

                    _owners[cell] = impact.Color;
                    _counts[impact.Color]++;
                    _countsDirty = true;
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>
        /// 이 지점 바닥(위를 향한 면)의 물감 색. 가장 가까운 칸(0.3 m 안)의 색, 없거나 안 칠해졌으면 -1.
        /// 모든 기기에서 쓸 수 있다 (클라이언트도 칠하기 알림으로 칸을 갱신).
        /// </summary>
        public int ColorAt(Vector3 point)
        {
            const float maxDistance = 0.3f;
            if (_owners == null)
            {
                return -1;
            }

            var best = -1;
            var bestSq = maxDistance * maxDistance;
            var center = HashKey(point);
            for (var x = center.x - 1; x <= center.x + 1; x++)
            for (var y = center.y - 1; y <= center.y + 1; y++)
            for (var z = center.z - 1; z <= center.z + 1; z++)
            {
                if (!_cellHash.TryGetValue(new Vector3Int(x, y, z), out var bucket))
                {
                    continue;
                }

                foreach (var cell in bucket)
                {
                    if (_cellNormals[cell].y < 0.7f)
                    {
                        continue;
                    }

                    var sq = (_cellPositions[cell] - point).sqrMagnitude;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        best = cell;
                    }
                }
            }

            return best >= 0 && _owners[best] != NoColor ? _owners[best] : -1;
        }

        private static Vector3Int HashKey(Vector3 p) =>
            new Vector3Int(Mathf.FloorToInt(p.x / CellHashSize), Mathf.FloorToInt(p.y / CellHashSize), Mathf.FloorToInt(p.z / CellHashSize));

        [Rpc(SendTo.Server)]
        private void RequestHistoryRpc(RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            if (id != NetworkManager.ServerClientId && _sending.Add(id))
                StartCoroutine(SendHistory(id, _generation));
        }

        private IEnumerator SendHistory(ulong clientId, uint generation)
        {
            var snapshot = _history.ToArray();
            BeginHistoryRpc(generation, _sequence, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            for (var start = 0; start < snapshot.Length; start += HistoryChunk)
            {
                if (!IsSpawned || generation != _generation) yield break;
                if (!NetworkManager.ConnectedClients.ContainsKey(clientId)) break;
                var count = Mathf.Min(HistoryChunk, snapshot.Length - start);
                var chunk = new PaintImpact[count];
                System.Array.Copy(snapshot, start, chunk, 0, count);
                HistoryRpc(chunk, RpcTarget.Single(clientId, RpcTargetUse.Temp));
                yield return null;
            }
            if (!IsSpawned || generation != _generation) yield break;
            _sending.Remove(clientId);
            if (NetworkManager.ConnectedClients.ContainsKey(clientId))
                EndHistoryRpc(generation, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void BeginHistoryRpc(uint generation, uint sequence, RpcParams rpcParams)
        {
            // 시작 이전에 수신한 입력도 이미 복사본에 들어 있다.
            ResetLocal();
            _generation = generation;
            _sequence = sequence;
            _restoring = true;
            EnsureVisual();
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void HistoryRpc(PaintImpact[] impacts, RpcParams rpcParams)
        {
            if (!_restoring) return;
            foreach (var impact in impacts)
            {
                if (impact.Generation != _generation) continue;
                ApplyCells(impact);
                StampVisual(impact);
            }
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void EndHistoryRpc(uint generation, RpcParams rpcParams)
        {
            if (!_restoring || generation != _generation) return;
            _restoring = false;
            foreach (var impact in _pending) ApplyLive(impact, 0f);
            _pending.Clear();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ImpactRpc(PaintImpact impact, float delay)
        {
            if (!NetworkVisuals.Renders(this) || impact.Generation != _generation) return;
            if (_restoring) _pending.Add(impact);
            else ApplyLive(impact, delay);
        }

        private void ApplyLive(PaintImpact impact, float delay)
        {
            if (!IsServer)
            {
                if (impact.Sequence <= _sequence) return;
                _sequence = impact.Sequence;
                ApplyCells(impact);
            }
            EnsureVisual();
            // 먼저 쏜 공이 늦게 도착해도 최종 색은 서버 판정 순서와 같다.
            if (delay > 0.01f || _stamps.Count > 0) _stamps.Enqueue((impact, Time.time + delay));
            else StampVisual(impact);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ClearRpc(uint generation)
        {
            if (IsServer) return;
            _generation = generation;
            ResetLocal();
        }

        private void ResetLocal()
        {
            _restoring = false;
            _sequence = 0;
            _pending.Clear();
            _stamps.Clear();
            System.Array.Fill(_owners, NoColor);
            System.Array.Clear(_counts, 0, _counts.Length);
            if (!_visualReady) return;
            foreach (var surface in _surfaces)
                if (surface != null) surface.ClearPaint();
            PaintArena.Instance?.ClearWorldSplats();
            AvatarPaint.ClearAll();
        }

        private void StampVisual(PaintImpact impact)
        {
            var arena = PaintArena.Instance;
            if (!_visualReady || arena == null)
            {
                return;
            }

            var color = PaintPalette.Colors[impact.Color % PaintPalette.Colors.Length];
            var reach = new Bounds(impact.Point, Vector3.one * impact.Radius * 2.4f);
            foreach (var surface in _surfaces)
            {
                if (surface.WorldBounds.Intersects(reach))
                {
                    surface.Stamp(arena.AvatarStampMaterial, impact.Point, impact.Normal, color, impact.Radius, impact.Seed * 0.37f);
                }
            }
        }
    }
}
