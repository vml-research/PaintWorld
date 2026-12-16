using System.Collections.Generic;
using JobExperienceWorld.Network;
using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 귀신 지휘 (지시서 025, 054, 서버만). 0.2초마다 미로 안 사람 수로 나올 귀신을 정한다:
    /// 1~2명 = 그림자·경비, 3명부터 마네킹도 (종류마다 한 마리, 최대 3).
    /// - 그림자: BFS 6칸 안의 가장 가까운 사람을 쫓는다 (3초 안에 잡은 사람 제외, 없으면 배회).
    /// - 경비: 순찰 지점 4곳을 돈다. 손전등 원뿔(8 m, 반각 26°, 벽에 가리지 않음)에 든 사람을 쫓고, 3초 못 보거나 9칸 넘게 멀어지면 놓친다.
    /// - 마네킹: 누군가의 시야(머리 앞 40°, 14 m, 벽에 가리지 않음)에 들면 굳는다. 아무도 안 보면 1초 삐걱 → 가까운 사람에게 다가온다.
    /// 입구 근처 칸(입구에서 1걸음)과 휴게실은 쉼터라 귀신이 들어가지 않고 쫓지도 않는다. 잡히면 든 물감 병을 떨어뜨린다.
    /// 관제 앱: Enabled(끄면 모두 숨김), Slow(속도 ×0.6).
    /// </summary>
    public class MazeDirector : MonoBehaviour
    {
        public const float ChaseSpeed = 2.4f, WanderSpeed = 1.2f, SlowFactor = 0.6f;
        public const float GuardPatrolSpeed = 1.3f, GuardChaseSpeed = 2.5f, MannequinSpeed = 3.0f;
        public const float GuardSight = 8f, GuardAngle = 26f;
        public const float MannequinSight = 14f, MannequinViewAngle = 40f, MannequinWake = 1f;
        public const int MannequinPlayers = 3;
        private const float DecideInterval = 0.2f;
        private const int ChaseRange = 6, GuardKeepRange = 9, MannequinRange = 10;
        private const float CatchCooldown = 3f, GuardMemory = 3f;
        private const int SafeSteps = 1;
        private const int SightMask = 1; // Default 레이어 (미로 벽·책상)

        public static MazeDirector Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public bool Enabled { get; set; } = true;
        public bool Slow { get; set; }
        /// <summary>미로 안 사람 수 (관제 표시)</summary>
        public int PlayersInMaze => _players.Count;

        private struct Seen
        {
            public ulong Client;
            public Vector3 Feet, Head, Forward;
            public int Cell;
        }

        private readonly List<Seen> _players = new List<Seen>();
        private readonly Dictionary<(MazeGhost, ulong), float> _caughtAt = new Dictionary<(MazeGhost, ulong), float>();
        private readonly int[] _distances = new int[MazeGrid.Size * MazeGrid.Size];
        private readonly int[] _scratch = new int[MazeGrid.Size * MazeGrid.Size];
        private readonly bool[] _safe = new bool[MazeGrid.Size * MazeGrid.Size];
        private readonly int[] _patrol = new int[4];
        private readonly bool[] _reach = new bool[MazeGrid.Size * MazeGrid.Size];
        private readonly System.Random _random = new System.Random(25);
        private System.Func<int, bool> _blocked;
        private float _nextDecide;
        private MazeGuide _guide;
        private readonly int[] _counts = new int[MazeGrid.RefugeCount];

        private void Awake()
        {
            Instance = this;
            _guide = GetComponentInChildren<MazeGuide>();
            _blocked = cell => _safe[cell];
            ComputeMap();
            MazeMap.Rebuilt += OnMapRebuilt;
        }

        private void OnDestroy()
        {
            MazeMap.Rebuilt -= OnMapRebuilt;
            if (Instance == this) Instance = null;
        }

        // 쉼터 = 입구에서 1걸음 이내 + 휴게실 3×3, 경비 순찰 지점 = 네 사분면 가운데에 가장 가까운 쉼터 아닌 칸 (지도마다 다시 계산)
        private void ComputeMap()
        {
            var grid = MazeGrid.Current;
            ComputePatrol(grid, _safe, _reach, _patrol, _distances);
        }

        public static void ComputePatrol(MazeGrid grid, bool[] safe, bool[] reach, int[] patrol, int[] distances)
        {
            grid.Distances(MazeGrid.Entrance, distances);
            for (var i = 0; i < safe.Length; i++) safe[i] = distances[i] <= SafeSteps || grid.IsRefuge(i) || grid.IsTrap(i);
            // 휴게실이 길을 끊으면 귀신이 못 가는 구역이 생긴다. 순찰 지점·마네킹 등장은 출구(그림자 등장)에서 닿는 칸만 쓴다.
            grid.Distances(MazeGrid.Exit, distances, c => safe[c]);
            for (var i = 0; i < reach.Length; i++) reach[i] = !safe[i] && distances[i] != int.MaxValue;
            const int lo = MazeGrid.Size / 4, hi = MazeGrid.Size - 1 - lo;
            var anchors = new[] { (lo, lo), (hi, lo), (hi, hi), (lo, hi) };
            for (var p = 0; p < anchors.Length; p++)
            {
                var best = MazeGrid.Exit;
                var bestScore = int.MaxValue;
                for (var c = 0; c < safe.Length; c++)
                {
                    if (!reach[c]) continue;
                    var score = Mathf.Abs(MazeGrid.X(c) - anchors[p].Item1) + Mathf.Abs(MazeGrid.Z(c) - anchors[p].Item2);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = c;
                    }
                }

                patrol[p] = best;
            }
        }

        private void OnMapRebuilt()
        {
            ComputeMap();
            _caughtAt.Clear();
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer) return;
            foreach (var ghost in MazeGhost.All)
            {
                if (ghost.Active) ghost.ServerHide(); // 새 지도에서 다시 나타난다
            }
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return;
            }

            if (Time.time >= _nextDecide)
            {
                _nextDecide = Time.time + DecideInterval;
                Decide(network);
            }

            var factor = Slow ? SlowFactor : 1f;
            foreach (var ghost in MazeGhost.All)
            {
                if (!ghost.Active) continue;
                switch (ghost.GhostKind)
                {
                    case MazeGhost.Kind.Guard:
                        if (ghost.TargetClient.HasValue)
                        {
                            ghost.ServerMove(GuardChaseSpeed * factor, Time.deltaTime, _blocked, _random);
                        }
                        else
                        {
                            var goal = _patrol[ghost.PatrolIndex % _patrol.Length];
                            if (ghost.AtCell(goal)) ghost.PatrolIndex = (ghost.PatrolIndex + 1) % _patrol.Length;
                            ghost.ServerMove(GuardPatrolSpeed * factor, Time.deltaTime, _blocked, _random, _patrol[ghost.PatrolIndex % _patrol.Length]);
                        }

                        break;
                    case MazeGhost.Kind.Mannequin:
                        UpdateMannequin(ghost, factor);
                        break;
                    default:
                        ghost.ServerMove((ghost.TargetClient.HasValue ? ChaseSpeed : WanderSpeed) * factor, Time.deltaTime, _blocked, _random);
                        break;
                }

                TryCatch(ghost);
            }
        }

        private void Decide(NetworkManager network)
        {
            _players.Clear();
            System.Array.Clear(_counts, 0, _counts.Length);
            var grid = MazeGrid.Current;
            foreach (var client in network.ConnectedClientsList)
            {
                if (client.PlayerObject == null || !client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) || player.Feet == null || player.Head == null)
                {
                    continue;
                }

                var feet = player.Feet.position;
                if (MazeGrid.TryCell(feet, out var cell))
                {
                    _players.Add(new Seen { Client = client.ClientId, Feet = feet, Head = player.Head.position, Forward = player.Head.forward, Cell = cell });
                    var refuge = grid.RefugeOf(cell);
                    if (refuge >= 0) _counts[refuge]++;
                }
            }

            if (_guide != null) _guide.ServerUpdate(_counts, network.ServerTime.Time);
            var any = Enabled && _players.Count > 0;
            foreach (var ghost in MazeGhost.All)
            {
                if (!ghost.IsSpawned) continue;
                var wanted = any && (ghost.GhostKind != MazeGhost.Kind.Mannequin || _players.Count >= MannequinPlayers);
                if (!wanted)
                {
                    if (ghost.Active) ghost.ServerHide();
                    continue;
                }

                if (!ghost.Active)
                {
                    ghost.ServerAppear(SpawnCell(ghost.GhostKind));
                    Debug.Log($"[MazeDirector] {ghost.GhostKind} 나타남 (미로 {_players.Count}명)");
                }

                switch (ghost.GhostKind)
                {
                    case MazeGhost.Kind.Guard: DecideGuard(ghost); break;
                    case MazeGhost.Kind.Mannequin: break; // 매 프레임 (UpdateMannequin)
                    default: ChooseNearest(ghost, ChaseRange); break;
                }
            }
        }

        private int SpawnCell(MazeGhost.Kind kind)
        {
            switch (kind)
            {
                case MazeGhost.Kind.Guard:
                    return _patrol[2];
                case MazeGhost.Kind.Mannequin:
                    // 사람들에게서 가장 먼 칸 (쉼터 제외)
                    for (var i = 0; i < _scratch.Length; i++) _scratch[i] = int.MaxValue;
                    foreach (var p in _players)
                    {
                        MazeGrid.Current.Distances(p.Cell, _distances);
                        for (var i = 0; i < _scratch.Length; i++) _scratch[i] = Mathf.Min(_scratch[i], _distances[i]);
                    }

                    var best = MazeGrid.Exit;
                    for (var i = 0; i < _scratch.Length; i++)
                    {
                        if (_reach[i] && _scratch[i] != int.MaxValue && (_scratch[best] == int.MaxValue || _scratch[i] > _scratch[best])) best = i;
                    }

                    return best;
                default:
                    return MazeGrid.Exit;
            }
        }

        // 그림자·마네킹: BFS range칸 안에서 가장 가까운 사람 (다른 귀신이 쫓는 사람도 됨, 방금 잡은 사람은 제외)
        private void ChooseNearest(MazeGhost ghost, int range)
        {
            MazeGrid.Current.Distances(ghost.Cell, _distances, _blocked);
            var best = -1;
            var bestDistance = range + 1;
            for (var i = 0; i < _players.Count; i++)
            {
                var p = _players[i];
                if (_safe[p.Cell] || RecentlyCaught(ghost, p.Client)) continue;
                // 지금 쫓는 사람은 1칸 더 봐 준다 (경계에서 쫓기·놓기가 번갈아 바뀌지 않게)
                var distance = _distances[p.Cell] - (ghost.TargetClient == p.Client ? 1 : 0);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            if (best < 0)
            {
                ghost.TargetClient = null;
                return;
            }

            ghost.TargetClient = _players[best].Client;
            ghost.TargetFeet = _players[best].Feet;
        }

        private void DecideGuard(MazeGhost guard)
        {
            var eye = guard.EyePosition;
            var forward = guard.transform.forward;
            var cos = Mathf.Cos(GuardAngle * Mathf.Deg2Rad);
            if (guard.TargetClient.HasValue)
            {
                var keep = false;
                foreach (var p in _players)
                {
                    if (p.Client != guard.TargetClient.Value) continue;
                    if (_safe[p.Cell]) break;
                    MazeGrid.Current.Distances(guard.Cell, _distances, _blocked);
                    if (_distances[p.Cell] > GuardKeepRange) break;
                    if (Visible(p.Head, eye, GuardSight + 2f)) guard.LastSeenTarget = Time.time;
                    keep = Time.time - guard.LastSeenTarget < GuardMemory;
                    break;
                }

                if (!keep) guard.TargetClient = null;
                return;
            }

            foreach (var p in _players)
            {
                if (_safe[p.Cell] || RecentlyCaught(guard, p.Client)) continue;
                var toPlayer = p.Head - eye;
                var distance = toPlayer.magnitude;
                if (distance > GuardSight || distance < 1e-3f) continue;
                // 원뿔 판정은 수평 방향으로 (키 차이로 놓치지 않게)
                var flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
                if (flat.sqrMagnitude > 0.04f && Vector3.Dot(forward, flat.normalized) < cos) continue;
                if (!Visible(p.Head, eye, GuardSight)) continue;
                guard.TargetClient = p.Client;
                guard.TargetFeet = p.Feet;
                guard.LastSeenTarget = Time.time;
                Debug.Log($"[MazeDirector] 경비가 클라이언트 {p.Client}를 봄");
                return;
            }
        }

        private void UpdateMannequin(MazeGhost mannequin, float factor)
        {
            // 매 프레임 머리 방향을 새로 읽는다 (0.2초 묵은 값이면 돌아보는 순간에도 움직인다)
            var network = NetworkManager.Singleton;
            var target = mannequin.EyePosition - Vector3.up * 0.3f;
            var cos = Mathf.Cos(MannequinViewAngle * Mathf.Deg2Rad);
            var seen = false;
            foreach (var p in _players)
            {
                if (!network.ConnectedClients.TryGetValue(p.Client, out var client) || client.PlayerObject == null ||
                    !client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) || player.Head == null) continue;
                var head = player.Head.position;
                var to = target - head;
                var distance = to.magnitude;
                if (distance > MannequinSight || distance < 1e-3f) continue;
                if (Vector3.Dot(player.Head.forward, to / distance) < cos) continue;
                if (!Visible(head, target, MannequinSight)) continue;
                seen = true;
                break;
            }

            if (seen)
            {
                mannequin.UnseenSince = -1f;
                mannequin.TargetClient = null;
                mannequin.ServerSetPhase(MazeGhost.Phase.Still, _random);
                return;
            }

            if (mannequin.UnseenSince < 0f)
            {
                mannequin.UnseenSince = Time.time;
                mannequin.ServerSetPhase(MazeGhost.Phase.Waking, _random); // 1초 삐걱 소리가 먼저 (깜짝 등장은 소리 1초 뒤에만)
                return;
            }

            if (Time.time - mannequin.UnseenSince < MannequinWake) return;
            mannequin.ServerSetPhase(MazeGhost.Phase.Moving, _random);
            ChooseNearest(mannequin, MannequinRange);
            mannequin.ServerMove((mannequin.TargetClient.HasValue ? MannequinSpeed : WanderSpeed) * factor, Time.deltaTime, _blocked, _random);
        }

        // 사람 머리 → 점 사이에 벽·책상이 없는가 (사람 쪽에서 쏘아 내 몸 충돌체에 걸리지 않게)
        private static bool Visible(Vector3 head, Vector3 point, float range) =>
            (point - head).sqrMagnitude <= range * range &&
            !Physics.Linecast(head, point, SightMask, QueryTriggerInteraction.Ignore);

        private bool RecentlyCaught(MazeGhost ghost, ulong client) =>
            _caughtAt.TryGetValue((ghost, client), out var at) && Time.time - at < CatchCooldown;

        private void TryCatch(MazeGhost ghost)
        {
            if (!ghost.TargetClient.HasValue) return;
            if (ghost.GhostKind == MazeGhost.Kind.Mannequin && ghost.CurrentPhase != MazeGhost.Phase.Moving) return;
            var client = ghost.TargetClient.Value;
            // 목표의 발 위치는 매 프레임 새로 (0.2초 묵은 값이면 걸어가는 사람을 놓친다)
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(client, out var info) || info.PlayerObject == null ||
                !info.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) || player.Feet == null)
            {
                ghost.TargetClient = null;
                return;
            }

            var feet = player.Feet.position;
            ghost.TargetFeet = feet;
            var offset = feet - ghost.transform.position;
            if (Mathf.Abs(offset.y) > 2f) return;
            offset.y = 0f;
            if (offset.sqrMagnitude > MazeGhost.CatchDistance * MazeGhost.CatchDistance) return;
            if (!MazeGrid.TryCell(feet, out var cell) || _safe[cell]) return;

            _caughtAt[(ghost, client)] = Time.time;
            ghost.TargetClient = null;
            if (MazeRun.Instance != null) MazeRun.Instance.ServerDrop(client, feet);
            ghost.ServerCatch(client);
            Debug.Log($"[MazeDirector] 클라이언트 {client} 잡힘 ({ghost.GhostKind})");
        }
    }
}
