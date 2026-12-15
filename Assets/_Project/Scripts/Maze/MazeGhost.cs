using System.Collections.Generic;
using JobExperienceWorld.Character;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 귀신 한 마리 (지시서 025, 054: 종류 3가지, 미로 방의 씬 NetworkObject). 서버 권한:
    /// MazeDirector가 종류마다 목표를 정하면 칸 중심을 따라 움직이고(NetworkTransform으로 동기화), 발 1 m 안이면 그 사람에게 CaughtRpc.
    /// - 그림자: 배회하다 가까운 사람을 쫓는다.
    /// - 경비: 순찰 지점 4곳을 돌고, 회색 손전등 원뿔 안에 들어온 사람을 쫓는다.
    /// - 마네킹: 누가 보고 있으면 굳는다. 아무도 안 보면 1초 삐걱거린 뒤 다가온다(볼 때마다 자세가 바뀌어 있다).
    /// 각 기기는 _active로 모습을 켜고, 마네킹은 _phase로 애니메이션을 멈추고 자세를 바꾼다. 소리는 MazeAudio.
    /// </summary>
    public class MazeGhost : NetworkBehaviour
    {
        public enum Kind : byte { Shadow, Guard, Mannequin }
        /// <summary>마네킹 상태: 굳음 → 삐걱(1초, 곧 움직임) → 움직임</summary>
        public enum Phase : byte { Still, Waking, Moving }

        public const float CatchDistance = 1f;
        private const float ArriveDistance = 0.05f;
        private const float TurnSharpness = 8f;

        // 마네킹 자세 (머리 높이 1.43 기준 손 위치, 루트 기준): 내린 팔 / 앞으로 뻗음 / 한 팔 들기 / 옆으로 벌림 / 얼굴 가림
        private static readonly Vector3[][] Poses =
        {
            new[] { new Vector3(-0.25f, 0.75f, 0f), new Vector3(0.25f, 0.75f, 0f) },
            new[] { new Vector3(-0.2f, 1.3f, 0.6f), new Vector3(0.2f, 1.3f, 0.6f) },
            new[] { new Vector3(-0.25f, 0.75f, 0.05f), new Vector3(0.2f, 1.9f, 0.15f) },
            new[] { new Vector3(-0.65f, 1.2f, 0f), new Vector3(0.65f, 1.2f, 0f) },
            new[] { new Vector3(-0.08f, 1.45f, 0.25f), new Vector3(0.08f, 1.45f, 0.25f) },
        };

        private static readonly List<MazeGhost> AllGhosts = new List<MazeGhost>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AllGhosts.Clear();

        public static IReadOnlyList<MazeGhost> All => AllGhosts;

        [SerializeField] private Kind _kind;
        [Tooltip("경비 손전등 원뿔 재질 (MazeGlow 더하기)")]
        [SerializeField] private Material _beamMaterial;
        [SerializeField] private Transform _leftHand, _rightHand;

        private readonly NetworkVariable<bool> _active = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>((byte)Phase.Moving);
        private readonly NetworkVariable<byte> _pose = new NetworkVariable<byte>(0);

        private Renderer[] _renderers;
        private NetworkTransform _networkTransform;
        private AvatarAnimator _animator;
        private Mesh _beamMesh;

        // 서버만
        private int _cell, _next, _wanderGoal = -1;
        private readonly int[] _distances = new int[MazeGrid.Size * MazeGrid.Size];

        public Kind GhostKind => _kind;
        public bool Active => IsSpawned && _active.Value;
        public Phase CurrentPhase => (Phase)_phase.Value;
        /// <summary>서버: 쫓는 사람 (없으면 null). MazeDirector가 0.2초마다 정한다.</summary>
        public ulong? TargetClient { get; set; }
        /// <summary>서버: 쫓는 사람의 발 위치 (MazeDirector가 갱신)</summary>
        public Vector3 TargetFeet { get; set; }
        /// <summary>서버: 지금 있는 칸</summary>
        public int Cell => _cell;
        /// <summary>서버: 경비 순찰 지점 번호 / 마지막으로 본 시각 등 지휘가 쓰는 값</summary>
        public int PatrolIndex { get; set; }
        public float LastSeenTarget { get; set; }
        public float UnseenSince { get; set; } = -1f;
        /// <summary>눈·손전등 높이 (월드)</summary>
        public Vector3 EyePosition => transform.position + Vector3.up * (_kind == Kind.Guard ? 1.75f : 1.4f);

        private void Awake()
        {
            _networkTransform = GetComponent<NetworkTransform>();
            _animator = GetComponentInChildren<AvatarAnimator>(true);
            if (_kind == Kind.Guard && _beamMaterial != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _beamMesh = MazeBeams.BuildCone(MazeDirector.GuardSight, MazeDirector.GuardAngle);
                var beam = new GameObject("GuardBeam", typeof(MeshFilter), typeof(MeshRenderer));
                beam.transform.SetParent(transform, false);
                // 손전등은 오른손 높이에서 (얼굴에서 나오면 원뿔 꼭짓점이 입처럼 보인다)
                beam.transform.SetLocalPositionAndRotation(new Vector3(0.28f, 1.15f, 0.3f), Quaternion.Euler(12f, 0f, 0f));
                beam.GetComponent<MeshFilter>().sharedMesh = _beamMesh;
                var r = beam.GetComponent<MeshRenderer>();
                r.sharedMaterial = _beamMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _renderers = GetComponentsInChildren<Renderer>(true);
            SetVisible(false);
        }

        public override void OnDestroy()
        {
            if (_beamMesh != null) Destroy(_beamMesh);
            base.OnDestroy();
        }

        private void OnEnable() => AllGhosts.Add(this);
        private void OnDisable() => AllGhosts.Remove(this);

        public override void OnNetworkSpawn()
        {
            _active.OnValueChanged += OnActiveChanged;
            _phase.OnValueChanged += OnPhaseChanged;
            _pose.OnValueChanged += OnPoseChanged;
            SetVisible(_active.Value);
            ApplyPhase();
            ApplyPose();
        }

        public override void OnNetworkDespawn()
        {
            _active.OnValueChanged -= OnActiveChanged;
            _phase.OnValueChanged -= OnPhaseChanged;
            _pose.OnValueChanged -= OnPoseChanged;
            SetVisible(false);
        }

        private void OnActiveChanged(bool previous, bool current) => SetVisible(current);
        private void OnPhaseChanged(byte previous, byte current) => ApplyPhase();
        private void OnPoseChanged(byte previous, byte current) => ApplyPose();

        // 마네킹은 움직일 때만 애니메이션 (굳으면 뼈가 그 자세 그대로 멈춘다)
        private void ApplyPhase()
        {
            if (_animator != null && _kind == Kind.Mannequin) _animator.enabled = CurrentPhase == Phase.Moving;
        }

        private void ApplyPose()
        {
            if (_kind != Kind.Mannequin || _leftHand == null || _rightHand == null) return;
            var pose = Poses[_pose.Value % Poses.Length];
            _leftHand.localPosition = pose[0];
            _rightHand.localPosition = pose[1];
        }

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
            PatrolIndex = 0;
            UnseenSince = -1f;
            var position = MazeGrid.Center(cell);
            transform.position = position;
            if (_networkTransform != null) _networkTransform.Teleport(position, transform.rotation, transform.localScale);
            _phase.Value = (byte)(_kind == Kind.Mannequin ? Phase.Still : Phase.Moving);
            _active.Value = true;
        }

        public void ServerHide()
        {
            if (!IsServer) return;
            TargetClient = null;
            _active.Value = false;
        }

        /// <summary>서버: 마네킹 상태. 굳음 → 삐걱이 될 때 자세를 새로 고른다.</summary>
        public void ServerSetPhase(Phase phase, System.Random random)
        {
            if (!IsServer || _phase.Value == (byte)phase) return;
            if (phase == Phase.Waking) _pose.Value = (byte)((_pose.Value + 1 + random.Next(Poses.Length - 1)) % Poses.Length);
            _phase.Value = (byte)phase;
        }

        /// <summary>
        /// 서버: 한 프레임 움직인다. goalCell ≥ 0이면 그 칸으로 (순찰), 쫓는 중이면 사람에게, 아니면 배회.
        /// blocked = 들어가지 않는 칸. 목표와 같은 칸이면 사람에게 곧장 가고, 그 칸을 벗어나면 칸 중심으로 돌아간 뒤 다시 길을 찾는다.
        /// </summary>
        public void ServerMove(float speed, float deltaTime, System.Func<int, bool> blocked, System.Random random, int goalCell = -1)
        {
            if (!Active) return;
            var grid = MazeGrid.Current;
            var targetCell = -1;
            var chasing = TargetClient.HasValue && MazeGrid.TryCell(TargetFeet, out targetCell) && !blocked(targetCell);
            if (!chasing) targetCell = goalCell;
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
                    _next = NextCell(grid, targetCell, blocked, random);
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

        /// <summary>서버: 칸 중심에 도착해 있는가 (순찰 지점 도착 판정)</summary>
        public bool AtCell(int cell) => _cell == cell && _next == cell;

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
