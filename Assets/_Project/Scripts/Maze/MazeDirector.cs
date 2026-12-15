using System.Collections.Generic;
using JobExperienceWorld.Network;
using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 귀신 지휘 (지시서 025, 서버만). 0.2초마다 미로 안 사람 수로 귀신 수를 정하고(0명 0 · 5명까지 1 · 그 이상 2),
    /// 귀신마다 BFS 6칸 안의 가장 가까운 사람을 고른다 (다른 귀신이 쫓는 사람·3초 안에 잡은 사람 제외, 없으면 배회).
    /// 매 프레임 귀신을 움직이고 잡기를 판정한다. 입구 근처 칸(입구에서 1걸음)은 귀신이 들어가지 않는 쉼터.
    /// 관제 앱: Enabled(끄면 모두 숨김), Slow(속도 ×0.6).
    /// </summary>
    public class MazeDirector : MonoBehaviour
    {
        public const float ChaseSpeed = 2.4f, WanderSpeed = 1.2f, SlowFactor = 0.6f;
        private const float DecideInterval = 0.2f;
        private const int ChaseRange = 6;
        private const float CatchCooldown = 3f;
        private const int SafeSteps = 1;
        private static readonly int[] SpawnCells = { MazeGrid.Exit, MazeGrid.Index(MazeGrid.Size - 5, MazeGrid.Size - 1) };

        public static MazeDirector Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public bool Enabled { get; set; } = true;
        public bool Slow { get; set; }
        /// <summary>미로 안 사람 수 (관제 표시)</summary>
        public int PlayersInMaze => _players.Count;

        private readonly List<(ulong client, Vector3 feet, int cell)> _players = new List<(ulong, Vector3, int)>();
        private readonly Dictionary<(MazeGhost, ulong), float> _caughtAt = new Dictionary<(MazeGhost, ulong), float>();
        private readonly HashSet<ulong> _taken = new HashSet<ulong>();
        private readonly int[] _distances = new int[MazeGrid.Size * MazeGrid.Size];
        private readonly bool[] _safe = new bool[MazeGrid.Size * MazeGrid.Size];
        private readonly System.Random _random = new System.Random(25);
        private System.Func<int, bool> _blocked;
        private float _nextDecide;
        private MazeGuide _guide;

        private void Awake()
        {
            Instance = this;
            MazeGrid.Shared.Distances(MazeGrid.Entrance, _distances);
            _guide = GetComponentInChildren<MazeGuide>();
            for (var i = 0; i < _safe.Length; i++) _safe[i] = _distances[i] <= SafeSteps || MazeGrid.IsRefuge(i);
            _blocked = cell => _safe[cell];
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
                ghost.ServerMove((ghost.TargetClient.HasValue ? ChaseSpeed : WanderSpeed) * factor, Time.deltaTime, _blocked, _random);
                TryCatch(ghost);
            }
        }

        private void Decide(NetworkManager network)
        {
            _players.Clear();
            int lantern = 0, bell = 0;
            foreach (var client in network.ConnectedClientsList)
            {
                if (client.PlayerObject == null || !client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) || player.Feet == null)
                {
                    continue;
                }

                var feet = player.Feet.position;
                if (MazeGrid.TryCell(feet, out var cell))
                {
                    _players.Add((client.ClientId, feet, cell));
                    if (MazeGrid.InHall(cell, MazeGrid.LanternHall)) lantern++;
                    if (MazeGrid.InHall(cell, MazeGrid.BellHall)) bell++;
                }
            }

            if (_guide != null) _guide.ServerUpdate(lantern, bell, network.ServerTime.Time);
            var wanted = !Enabled || _players.Count == 0 ? 0 : _players.Count <= 5 ? 1 : 2;
            _taken.Clear();
            var index = 0;
            foreach (var ghost in MazeGhost.All)
            {
                if (!ghost.IsSpawned) continue;
                if (index >= wanted)
                {
                    if (ghost.Active) ghost.ServerHide();
                    index++;
                    continue;
                }

                if (!ghost.Active)
                {
                    ghost.ServerAppear(SpawnCells[index % SpawnCells.Length]);
                    Debug.Log($"[MazeDirector] 귀신 {index} 나타남 (미로 {_players.Count}명)");
                }

                ChooseTarget(ghost);
                index++;
            }
        }

        private void ChooseTarget(MazeGhost ghost)
        {
            MazeGrid.Shared.Distances(ghost.Cell, _distances, _blocked);
            var best = -1;
            var bestDistance = ChaseRange + 1;
            for (var i = 0; i < _players.Count; i++)
            {
                var (client, _, cell) = _players[i];
                if (_safe[cell] || _taken.Contains(client) ||
                    (_caughtAt.TryGetValue((ghost, client), out var at) && Time.time - at < CatchCooldown))
                {
                    continue;
                }

                // 지금 쫓는 사람은 1칸 더 봐 준다 (경계에서 쫓기·놓기가 번갈아 바뀌지 않게)
                var distance = _distances[cell] - (ghost.TargetClient == client ? 1 : 0);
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

            ghost.TargetClient = _players[best].client;
            ghost.TargetFeet = _players[best].feet;
            _taken.Add(_players[best].client);
        }

        private void TryCatch(MazeGhost ghost)
        {
            if (!ghost.TargetClient.HasValue) return;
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
            ghost.ServerCatch(client);
            Debug.Log($"[MazeDirector] 클라이언트 {client} 잡힘");
        }
    }
}
