using JobExperienceWorld.Character;
using JobExperienceWorld.Player;
using JobExperienceWorld.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace JobExperienceWorld.Network
{
    /// <summary>
    /// 플레이어 1명. 소유자(Owner)는 로컬 OVRCameraRig의 머리/손 위치를 자식 Transform에 복사하고,
    /// 자식의 NetworkTransform(Owner 권한)이 이를 다른 기기로 동기화한다.
    /// 캐릭터는 ID(int)만 동기화하고, 각 클라이언트가 HTTP로 받아 CharacterAppearance에 적용한다.
    /// </summary>
    public class NetworkPlayer : NetworkBehaviour
    {
        public const int NoCharacter = CharacterBinding.NoCharacter;

        /// <summary>데스크톱 모드 손 위치 (눈 기준, m). 오른손은 PlayerPaintGun의 데스크톱 총 위치와 같다.</summary>
        public static readonly Vector3 DesktopRightHand = new Vector3(0.18f, -0.2f, 0.35f);
        private static readonly Vector3 DesktopLeftHand = new Vector3(-0.22f, -0.55f, 0.1f);

        [SerializeField] private Transform _head;
        [SerializeField] private Transform _leftHand;
        [SerializeField] private Transform _rightHand;
        [Tooltip("발(이동 리그 루트) 위치. 아바타를 실제 발 높이에 세운다")]
        [SerializeField] private Transform _feet;
        [SerializeField] private CharacterAppearance _appearance;

        private readonly NetworkVariable<int> _characterId = new NetworkVariable<int>(
            NoCharacter, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private OVRCameraRig _cameraRig;
        private CharacterBinding _characterBinding;
        private bool _teleportPending;

        public static NetworkPlayer Local { get; private set; }

        // 이 프로젝트는 Play 진입 시 도메인 리로드가 꺼져 있어(Enter Play Mode Options) 정적 값이 이전 Play에서 남는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Local = null;
        }

        public int CharacterId => _characterId.Value;
        public Transform Head => _head;
        public Transform LeftHand => _leftHand;
        public Transform RightHand => _rightHand;
        public Transform Feet => _feet;

        /// <summary>점수판 등에 쓰는 이름: 캐릭터 별명, 없으면 번호.</summary>
        public string DisplayName => !string.IsNullOrEmpty(_characterName) ? _characterName
            : CharacterId > 0 ? $"{CharacterId}번" : $"플레이어 {OwnerClientId}";

        private string _characterName;

        public override void OnNetworkSpawn()
        {
            name = $"NetworkPlayer_{OwnerClientId}{(IsOwner ? " (Local)" : "")}";

            // 헤드리스 서버는 화면이 없으므로 캐릭터를 다운로드하지 않는다 (화면 있는 관제 서버는 받아 입힌다).
            if (IsClient || SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _characterBinding = new CharacterBinding(_appearance, () => this != null && IsSpawned);
                _characterBinding.Applied += character => _characterName = character?.Data?.name;
                _characterId.OnValueChanged += HandleCharacterIdChanged;
                _characterBinding.Load(_characterId.Value);
            }

            if (!IsOwner)
            {
                return;
            }

            Local = this;

            _cameraRig = FindAnyObjectByType<OVRCameraRig>();
            if (_cameraRig == null)
            {
                Debug.LogWarning("[NetworkPlayer] 씬에서 OVRCameraRig를 찾지 못했습니다.");
            }

            // 스틱 이동(헤드셋 없으면 키보드·마우스). 월드 씬에는 미리 붙어 있고, 없는 씬(TestScene 등)에서는 여기서 붙인다.
            if (_cameraRig != null && !_cameraRig.TryGetComponent<PlayerLocomotion>(out _))
            {
                _cameraRig.gameObject.AddComponent<PlayerLocomotion>();
            }

            // 내 아바타는 내 눈에 보이지 않게 한다 (다른 기기와 거울에서는 보임).
            if (_appearance != null)
            {
                _appearance.SetVisualsHidden(true);
            }
            else
            {
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    r.enabled = false;
                }
            }

            MoveRigToSpawnPoint();

            // 타이틀에서 고른 캐릭터(또는 재접속 전 마지막 선택)를 바로 입는다.
            if (LocalPlayerChoice.CharacterId > 0)
            {
                RequestCharacterRpc(LocalPlayerChoice.CharacterId);
            }
        }

        public override void OnNetworkDespawn()
        {
            _characterId.OnValueChanged -= HandleCharacterIdChanged;
            _characterBinding?.Dispose();
            _characterBinding = null;

            if (Local == this)
            {
                CancelOperatorTravel();
                Local = null;
            }
        }

        /// <summary>
        /// 리그가 순간이동했다 (PlayerLocomotion.TeleportTo가 부른다). 이번 LateUpdate에서 머리·손·발을 옮긴 뒤
        /// NetworkTransform.Teleport로 보내 다른 기기가 보간 없이 바로 옮긴다 (포털 560 m를 날아가 보이지 않게).
        /// </summary>
        public void MarkTeleported() => _teleportPending = true;

        /// <summary>로컬 플레이어가 캐릭터를 고른다. 서버가 검증 후 NetworkVariable을 바꾼다.</summary>
        public void SelectCharacter(int characterId)
        {
            LocalPlayerChoice.CharacterId = characterId;
            RequestCharacterRpc(characterId);
        }

        [Rpc(SendTo.Server)]
        private void RequestCharacterRpc(int characterId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
            {
                Debug.LogWarning($"[NetworkPlayer] 클라이언트 {rpcParams.Receive.SenderClientId}가 남의 캐릭터를 바꾸려 함, 무시");
                return;
            }

            if (characterId < 0)
            {
                Debug.LogWarning($"[NetworkPlayer] 잘못된 캐릭터 ID {characterId}, 무시");
                return;
            }

            _characterId.Value = characterId;
            Debug.Log($"[NetworkPlayer] 클라이언트 {OwnerClientId} → 캐릭터 {characterId}");
        }

        private void HandleCharacterIdChanged(int previous, int current)
        {
            _characterBinding?.Load(current);
        }

        private Coroutine _operatorTravel;
        private WorldZones _travelZones;
        private uint _travelFade;
        private const float TravelFadeSeconds = 0.25f;

        private bool CanTravel => Local == this && IsSpawned && _cameraRig != null &&
            TryGetComponent<JobExperienceWorld.Paint.PaintPlayerState>(out var paint) && paint.IsSpawned && !paint.IsDown;

        private bool OwnsFade => _travelZones != null && _travelZones.FadeVersion == _travelFade;

        private void CancelOperatorTravel()
        {
            if (_operatorTravel == null) return;
            StopCoroutine(_operatorTravel);
            _operatorTravel = null;
            if (OwnsFade && _travelZones.isActiveAndEnabled)
                _travelZones.StartCoroutine(_travelZones.FadeTo(0f, TravelFadeSeconds));
            _travelZones = null;
        }

        internal void MoveRigToZone(ZoneKind kind, System.Action moved)
        {
            if (!CanTravel) return;
            var zones = WorldZones.Instance;
            if (zones == null || (zones.FadeVisible && !OwnsFade)) return;
            if (kind == ZoneKind.Plaza)
            {
                if (MoveRigToSpawnPoint()) moved();
                return;
            }

            if (!WorldLayout.HallOf(kind, out var hall, out var yaw) ||
                !_cameraRig.TryGetComponent<PlayerLocomotion>(out var locomotion)) return;
            CancelOperatorTravel();
            _travelZones = zones;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            // 여러 명을 한꺼번에 옮기면 한 점에 겹치므로 번호대로 0.9 m 간격(옆 7칸 × 뒤 3줄)으로 벌린다.
            // 로비는 z ±5, 동쪽 끝(x −16)에 광장 포털이 있어 뒤로는 1.8 m까지만 (원래 좌표 x −18.45)
            var slot = (int)(OwnerClientId % 21);
            var point = hall + rotation * new Vector3((slot % 7 - 3) * 0.9f, 0f, -(slot / 7) * 0.9f);
            _operatorTravel = StartCoroutine(TravelToHall(locomotion, new Pose(point, rotation), new Pose(point, rotation), moved));
        }

        /// <summary>
        /// 페이드 → 정한 자리로 옮기고 부활 지점을 respawn으로 (지시서 052b 버티기 발판·구경 둘레 길). 조건은 MoveRigToZone과 같다.
        /// </summary>
        internal void MoveRigTo(Pose target, Pose respawn, System.Action moved)
        {
            if (!CanTravel) return;
            var zones = WorldZones.Instance;
            if (zones == null || (zones.FadeVisible && !OwnsFade) ||
                !_cameraRig.TryGetComponent<PlayerLocomotion>(out var locomotion)) return;
            CancelOperatorTravel();
            _travelZones = zones;
            _operatorTravel = StartCoroutine(TravelToHall(locomotion, target, respawn, moved));
        }

        private System.Collections.IEnumerator TravelToHall(PlayerLocomotion locomotion, Pose target, Pose respawn, System.Action moved)
        {
            var zones = _travelZones;
            var fade = zones.FadeTo(1f, TravelFadeSeconds);
            _travelFade = zones.FadeVersion;
            yield return fade;

            if (OwnsFade && CanTravel && locomotion != null)
            {
                locomotion.TeleportTo(target.position, target.rotation);
                locomotion.SetRespawnPoint(respawn.position, respawn.rotation);
                zones.Refresh();
                moved();
                yield return null;
            }

            if (OwnsFade)
            {
                fade = zones.FadeTo(0f, TravelFadeSeconds);
                _travelFade = zones.FadeVersion;
                yield return fade;
            }
            _operatorTravel = null;
            _travelZones = null;
        }

        /// <summary>내가 "광장으로 돌아가기"를 눌렀다 (설정 창·데스크톱 Esc 메뉴, 모든 구역). 다운 중이면 하지 않는다.</summary>
        public static bool TryReturnToPlaza()
        {
            var local = Local;
            var state = local != null ? local.GetComponent<JobExperienceWorld.Paint.PaintPlayerState>() : null;
            if (local == null || (state != null && state.IsDown))
            {
                return false;
            }

            return local.MoveRigToSpawnPoint();
        }

        /// <summary>리그를 내 스폰 지점으로 옮기고 부활 위치로 정한다 (입장 때, 운영자 "광장으로").</summary>
        internal bool MoveRigToSpawnPoint()
        {
            CancelOperatorTravel();
            var spawnPoints = FindAnyObjectByType<SpawnPoints>();
            if (_cameraRig == null || spawnPoints == null)
            {
                return false;
            }

            var point = spawnPoints.GetPoint(OwnerClientId);
            if (point == null)
            {
                return false;
            }

            if (_cameraRig.TryGetComponent<PlayerLocomotion>(out var locomotion))
            {
                locomotion.TeleportTo(point.position, point.rotation);
                locomotion.SetRespawnPoint(point.position, point.rotation);
            }
            else
            {
                _cameraRig.transform.SetPositionAndRotation(point.position, point.rotation);
            }
            return true;
        }

        private void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || _cameraRig == null)
            {
                return;
            }

            var eye = _cameraRig.centerEyeAnchor;
            CopyPose(eye, _head);
            var locomotion = PlayerLocomotion.Local;
            if (locomotion != null && locomotion.IsDesktopMode)
            {
                // 헤드셋·컨트롤러가 없으면 손 추적 위치가 원점에 머문다.
                // 총을 들었으면 눈 기준으로 총 든 오른손·내린 왼손을, 아니면 손을 머리에 둬 "추적 안 됨" → 다른 기기에서 팔을 내린 아이들 자세.
                if (TryGetComponent<JobExperienceWorld.Paint.PlayerPaintGun>(out var gun) && gun.IsHoldingGun)
                {
                    SetPose(_rightHand, eye.TransformPoint(DesktopRightHand), eye.rotation);
                    SetPose(_leftHand, eye.TransformPoint(DesktopLeftHand), eye.rotation);
                }
                else
                {
                    SetPose(_rightHand, eye.position, eye.rotation);
                    SetPose(_leftHand, eye.position, eye.rotation);
                }
            }
            else
            {
                CopyPose(_cameraRig.leftHandAnchor, _leftHand);
                CopyPose(_cameraRig.rightHandAnchor, _rightHand);
            }
            if (_feet != null)
            {
                _feet.position = _cameraRig.transform.position; // CharacterController 바닥 = 리그 루트
            }

            if (_teleportPending)
            {
                _teleportPending = false;
                foreach (var nt in GetComponentsInChildren<NetworkTransform>())
                {
                    if (nt.IsSpawned && nt.CanCommitToTransform)
                    {
                        var t = nt.transform; // 프리팹의 NetworkTransform은 모두 월드 좌표(InLocalSpace 꺼짐)
                        nt.Teleport(t.position, t.rotation, t.localScale);
                    }
                }
            }
        }

        private static void SetPose(Transform target, Vector3 position, Quaternion rotation)
        {
            if (target != null)
            {
                target.SetPositionAndRotation(position, rotation);
            }
        }

        private static void CopyPose(Transform source, Transform target)
        {
            if (source != null && target != null)
            {
                target.SetPositionAndRotation(source.position, source.rotation);
            }
        }
    }
}
