using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 귀신 한 마리 (지시서 025, 미로 방의 씬 NetworkObject). 서버 권한:
    /// MazeDirector가 목표를 정하면 칸 중심을 따라 움직이고(NetworkTransform으로 동기화), 발 1 m 안에 들어오면 그 사람에게 CaughtRpc.
    /// 각 기기는 _active로 모습(검은 반투명 캐릭터 + 빛나는 눈)을 켜고 끈다. 소리는 MazeAudio가 붙인다.
    /// </summary>
    public class MazeGhost : NetworkBehaviour
    {
        public const float CatchDistance = 1f;
        private const float ArriveDistance = 0.05f;
        private const float TurnSharpness = 8f;

        private static readonly List<MazeGhost> AllGhosts = new List<MazeGhost>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AllGhosts.Clear();

        public static IReadOnlyList<MazeGhost> All => AllGhosts;

        private readonly NetworkVariable<bool> _active = new NetworkVariable<bool>(false);

        private Renderer[] _renderers;
        private NetworkTransform _networkTransform;

        // 서버만
        private int _cell, _next, _wanderGoal = -1;
        private readonly int[] _distances = new int[MazeGrid.Size * MazeGrid.Size];

        public bool Active => IsSpawned && _active.Value;
        /// <summary>서버: 쫓는 사람 (없으면 null). MazeDirector가 0.2초마다 정한다.</summary>
        public ulong? TargetClient { get; set; }
        /// <summary>서버: 쫓는 사람의 발 위치 (MazeDirector가 갱신)</summary>
        public Vector3 TargetFeet { get; set; }
        /// <summary>서버: 지금 있는 칸</summary>
        public int Cell => _cell;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _networkTransform = GetComponent<NetworkTransform>();
            SetVisible(false);
        }

        private void OnEnable() => AllGhosts.Add(this);
        private void OnDisable() => AllGhosts.Remove(this);

        public override void OnNetworkSpawn()
        {
            _active.OnValueChanged += OnActiveChanged;
            SetVisible(_active.Value);
        }

        public override void OnNetworkDespawn()
        {
            _active.OnValueChanged -= OnActiveChanged;
            SetVisible(false);
        }

        private void OnActiveChanged(bool previous, bool current) => SetVisible(current);

        private void SetVisible(bool visible)
        {
            foreach (var r in _renderers)
            {
                if (r != null) r.enabled = visible;
            }
        }

        // ───────── 서버 ─────────

        /// <summary>서버: cell에서 나타난다 (보간 없이 바로 옮김).</summary>
        public void ServerAppear(int cell)
        {
            if (!IsServer) return;
            _cell = _next = cell;
            _wanderGoal = -1;
            TargetClient = null;
            var position = MazeGrid.Center(cell);
            transform.position = position;
            if (_networkTransform != null) _networkTransform.Teleport(position, transform.rotation, transform.localScale);
            _active.Value = true;
        }

        public void ServerHide()
        {
            if (!IsServer) return;
            TargetClient = null;
            _active.Value = false;
        }

        /// <summary>서버: 한 프레임 움직인다. blocked = 들어가지 않는 칸 (입구 근처). 목표와 같은 칸이면 사람에게 곧장 가고, 그 칸을 벗어나면 칸 중심으로 돌아간 뒤 다시 길을 찾는다.</summary>
        public void ServerMove(float speed, float deltaTime, System.Func<int, bool> blocked, System.Random random)
        {
            if (!Active) return;
            var grid = MazeGrid.Shared;
            var targetCell = -1;
            var chasing = TargetClient.HasValue && MazeGrid.TryCell(TargetFeet, out targetCell) && !blocked(targetCell);
            Vector3 goal;
            if (chasing && _cell == targetCell && _next == _cell)
            {
                goal = TargetFeet;
                goal.y = transform.position.y;
            }
            else
            {
                goal = MazeGrid.Center(_next);
                if ((transform.position - goal).sqrMagnitude <= ArriveDistance * ArriveDistance)
                {
                    _cell = _next;
                    _next = NextCell(grid, chasing ? targetCell : -1, blocked, random);
                    goal = MazeGrid.Center(_next);
                }
            }

            var position = transform.position;
            var step = goal - position;
            step.y = 0f;
            var distance = step.magnitude;
            if (distance < 1e-4f) return;
            var move = Mathf.Min(distance, speed * deltaTime);
            transform.position = position + step / distance * move;
            var t = 1f - Mathf.Exp(-TurnSharpness * deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(step / distance), t);
        }

        private int NextCell(MazeGrid grid, int targetCell, System.Func<int, bool> blocked, System.Random random)
        {
            if (targetCell < 0)
            {
                if (_wanderGoal < 0 || _wanderGoal == _cell)
                {
                    _wanderGoal = RandomCell(random, blocked);
                }

                targetCell = _wanderGoal;
            }
            else
            {
                _wanderGoal = -1;
            }

            if (targetCell == _cell) return _cell;
            grid.Distances(targetCell, _distances, blocked);
            var best = _cell;
            foreach (var n in grid.Neighbors(_cell))
            {
                if (!blocked(n) && _distances[n] < _distances[best]) best = n;
            }

            if (best == _cell) _wanderGoal = -1; // 갈 수 없는 목표면 다음에 새로 고른다
            return best;
        }

        private static int RandomCell(System.Random random, System.Func<int, bool> blocked)
        {
            for (var i = 0; i < 20; i++)
            {
                var cell = random.Next(MazeGrid.Size * MazeGrid.Size);
                if (!blocked(cell)) return cell;
            }

            return MazeGrid.Exit;
        }

        /// <summary>서버 → 잡힌 사람 기기 하나.</summary>
        public void ServerCatch(ulong clientId) => CaughtRpc(RpcTarget.Single(clientId, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams)]
        private void CaughtRpc(RpcParams rpcParams = default)
        {
            MazeExit.OnCaught();
        }
    }
}
