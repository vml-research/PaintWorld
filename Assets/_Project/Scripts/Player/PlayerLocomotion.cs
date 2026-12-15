using System.Collections;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace JobExperienceWorld.Player
{
    /// <summary>
    /// 앉아서 하는 VR 이동 (OVRCameraRig 루트에 붙는다). 컨트롤러:
    ///   왼쪽 스틱 = 이동(머리가 보는 방향 기준), 왼손 트리거 = 점프, B = 시점 다시 맞추기.
    ///   스틱 회전은 없다 (멀미가 심해서 뺐다). 방향은 몸·회전 의자를 돌려 바꾼다.
    ///   왼손잡이 설정(ControlSettings)이면 양손이 바뀐다 (오른쪽 스틱 이동, 오른손 트리거 점프, Y 시점 맞추기).
    /// 헤드셋이 없으면(Windows 데스크톱 클라이언트·시뮬레이터 없는 에디터) 키보드·마우스로 같은 동작을 한다:
    ///   WASD 이동, Space 점프, Q/E 회전, 마우스 오른쪽 드래그 둘러보기, 화면 클릭 = 마우스 잠금 시선 + Esc 메뉴(DesktopMenu, 지시서 022).
    /// 앉은 키와 상관없이 눈높이를 서 있는 높이(_standingEyeHeight)로 맞춘다 (추적 원점 = 눈높이).
    /// CharacterController로 중력·계단·경사·점프를 처리하고, 떨어지면 마지막 체크포인트로 돌아간다.
    /// </summary>
    [RequireComponent(typeof(OVRCameraRig))]
    public class PlayerLocomotion : MonoBehaviour
    {
        [Header("높이")]
        [Tooltip("앉아 있어도 이 높이(m)에서 세상을 본다")]
        [SerializeField] private float _standingEyeHeight = 1.3f;

        [Header("이동")]
        [Tooltip("앞으로 걷는 속도 (m/s). 멀미 때문에 4 → 3으로 낮춤")]
        [SerializeField] private float _moveSpeed = 3f;
        [SerializeField] private float _jumpHeight = 0.7f;
        [SerializeField] private float _gravity = -15f;
        [Tooltip("이 높이보다 떨어지면 마지막 체크포인트로 돌아간다")]
        [SerializeField] private float _fallRespawnY = -10f;

        [Header("멀미 방지")]
        [Tooltip("움직이는 동안 시야 가장자리를 어둡게 하는 머티리얼 (ComfortVignette 셰이더)")]
        [SerializeField] private Material _vignetteMaterial;

        private const float StickDeadZone = 0.15f;
        // 뒤로·옆으로 걷기는 앞으로보다 멀미가 심해서 절반 속도 (VR만)
        private const float BackSideSpeedScale = 0.5f;
        // 공중 비네트: 최대 세기의 이 비율, 조건이 끊겨도(꼭대기에서 수직 속도 ≈ 0) 이만큼 유지해 깜빡이지 않게
        private const float AirborneVignetteRatio = 0.8f;
        private const float AirborneVignetteHold = 0.3f;
        private const float CoyoteTime = 0.12f;
        private const float DesktopLookSensitivity = 0.15f;
        private const float DesktopTurnSpeed = 120f;
        // 앉아서 몸을 기울이는 범위를 넘으면(추적 리셋, 일어섬, 시뮬레이터에서 헤드셋을 직접 움직임) 머리를 몸 위로 다시 맞춘다.
        private const float MaxHeadHorizontalOffset = 0.6f;
        private const float MaxHeadHeightError = 0.35f;
        private const float RealignDelay = 0.5f;
        // 점프대로 날아가는 동안 스틱 조작 비율 (착지 지점에서 너무 벗어나지 않게)
        private const float LaunchAirControl = 0.5f;
        // 움직이는 발판 찾기: 발보다 이만큼 위에서 시작해 발 아래 이만큼까지 구를 쏜다
        private const float PlatformProbeStart = 0.1f;
        private const float PlatformProbeDepth = 0.2f;

        private OVRCameraRig _rig;
        private CharacterController _controller;
        private ComfortVignette _vignette;
        private Vector3 _velocity;
        private float _lastGroundedTime;
        private bool _desktop;
        private float _desktopPitch;
        private Pose _respawnPose;
        private bool _hasRespawnPose;
        private bool _calibrated;
        private float _offCenterSince = -1f;
        private Vector3 _launchHorizontal;
        private float _launchTime = -10f;
        private bool _ridingMovingPlatform;
        private float _airborneVignetteUntil = -10f;

        /// <summary>이 기기의 플레이어 이동 (체크포인트·낙하 구역이 찾는다).</summary>
        public static PlayerLocomotion Local { get; private set; }

        // 이 프로젝트는 Play 진입 시 도메인 리로드가 꺼져 있어(Enter Play Mode Options) 정적 값이 이전 Play에서 남는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Local = null;
        }

        public bool IsDesktopMode => _desktop;
        public bool DebugFly { get; set; }
        public float DebugSpeedMultiplier { get; set; } = 1f;
        public float MoveSpeedScale { get; set; } = 1f;
        /// <summary>바닥이 정하는 속도 배율 (진흙 1 미만, 지시서 052c RaceMud). 무기가 쓰는 MoveSpeedScale과 따로 곱한다.</summary>
        public float SurfaceSpeedScale { get; set; } = 1f;
        private Vector3 _pushVelocity;
        private float _pushRemaining;
        private float _desktopRecoilStart = -10f;

        // 반동 밀림. VR은 내가 움직이지 않았는데 시점이 밀리면 멀미가 심해서 무시한다 (총 튐·진동만).
        public void Push(Vector3 displacement, float duration)
        {
            if (!_desktop) return;
            _pushRemaining = Mathf.Max(0.001f, duration);
            _pushVelocity = displacement / _pushRemaining;
            if (_desktop) _desktopRecoilStart = Time.time;
        }
        public bool IsGrounded => _controller.isGrounded;
        public float Gravity => _gravity;

        // 잠깐 멈춤 (지시서 052a, 레이스 장애물에 맞음): hold초 동안 걷기·점프를 막고 recover초에 걸쳐 원래 속도로.
        // 시점은 움직이지 않는다 (VR 멀미). 비네트를 한 번 깜빡여 맞은 것을 알린다.
        private float _stunStart = -10f, _stunHold, _stunRecover;

        public void Stun(float hold, float recover)
        {
            _stunStart = Time.time;
            _stunHold = hold;
            _stunRecover = Mathf.Max(0.01f, recover);
            if (_vignette != null) _vignette.Flash(0.8f);
        }

        private float StunScale
        {
            get
            {
                var t = Time.time - _stunStart - _stunHold;
                return t < 0f ? 0f : Mathf.Clamp01(t / _stunRecover);
            }
        }

        private void Awake()
        {
            _rig = GetComponent<OVRCameraRig>();
            _controller = GetComponent<CharacterController>();
            if (_controller == null)
            {
                _controller = gameObject.AddComponent<CharacterController>();
                _controller.height = 1.7f;
                _controller.radius = 0.25f;
                _controller.center = new Vector3(0f, 0.85f, 0f);
                _controller.stepOffset = 0.35f;
                _controller.slopeLimit = 45f;
                _controller.skinWidth = 0.03f;
            }
        }

        private void OnEnable()
        {
            Local = this;
        }

        private void OnDisable()
        {
            MoveSpeedScale = 1f;
            SurfaceSpeedScale = 1f;
            _pushRemaining = 0f;
            if (Local == this)
            {
                Local = null;
            }
        }

        private void Start()
        {
            _desktop = !XRSettings.isDeviceActive;

            if (!_desktop && OVRManager.instance != null)
            {
                OVRManager.instance.trackingOriginType = OVRManager.TrackingOrigin.EyeLevel;
            }

            // 앉은 키·추적 원점 방식과 상관없이 눈높이를 _standingEyeHeight로 맞춘다 (실제 머리 높이를 재서 보정).
            StartCoroutine(RecenterAfterTracking());

            if (!_desktop && _vignetteMaterial != null)
            {
                _vignette = ComfortVignette.Create(_rig.centerEyeAnchor, _vignetteMaterial);
            }

            if (!_hasRespawnPose)
            {
                SetRespawnPoint(transform.position, transform.rotation);
            }

            if (_desktop && !Network.NetworkBootstrap.IsServerLaunch())
            {
                DesktopMenu.Create(transform);
            }

            Debug.Log(_desktop
                ? "[PlayerLocomotion] 데스크톱 조작: WASD 이동, Space 점프, Q/E 회전, 화면 클릭 후 마우스 둘러보기, Esc 메뉴"
                : "[PlayerLocomotion] 컨트롤러 조작: 왼쪽 스틱 이동, 왼손 트리거 점프, B 시점 맞추기 (회전은 몸으로)");
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            var move = ReadMove();
            if (!_desktop)
            {
                move = new Vector2(move.x * BackSideSpeedScale, move.y < 0f ? move.y * BackSideSpeedScale : move.y);
            }

            var turned = HandleTurn(dt);
            if (_desktop)
            {
                var recoil = 5f * Mathf.Pow(1f - Mathf.Clamp01((Time.time - _desktopRecoilStart) / 0.35f), 2f);
                _rig.trackingSpace.localRotation = Quaternion.Euler(_desktopPitch - recoil, 0f, 0f);
            }
            var push = _pushVelocity * Mathf.Min(dt, _pushRemaining);
            _pushRemaining = Mathf.Max(0f, _pushRemaining - dt);

            if (ReadRecenter())
            {
                StartCoroutine(RecenterAfterTracking());
            }

            // 이동 방향 = 머리가 보는 방향 (데스크톱은 몸 방향)
            var forward = _desktop ? transform.forward : _rig.centerEyeAnchor.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var launched = !DebugFly && _launchHorizontal != Vector3.zero;
            var horizontal = (forward * move.y + right * move.x) * (_moveSpeed * DebugSpeedMultiplier * MoveSpeedScale * SurfaceSpeedScale * StunScale * (launched ? LaunchAirControl : 1f)) + (DebugFly ? Vector3.zero : _launchHorizontal);

            if (DebugFly)
            {
                _launchHorizontal = Vector3.zero;
                _ridingMovingPlatform = false;
                var vertical = 0f;
                if (_desktop)
                {
                    var keyboard = Keyboard.current;
                    if (keyboard != null)
                    {
                        if (DesktopMenu.Pressed(keyboard.spaceKey)) vertical += 1f;
                        if (DesktopMenu.Pressed(keyboard.leftCtrlKey)) vertical -= 1f;
                    }
                }
                else
                {
                    vertical = OVRInput.Get(ControlSettings.MainStick).y;
                    if (Mathf.Abs(vertical) < 0.5f) vertical = 0f;
                }

                _velocity.y = 0f;
                _controller.Move((horizontal + Vector3.up * (vertical * _moveSpeed * DebugSpeedMultiplier)) * dt + push);
                UpdateVignette(turned);
                KeepHeadOverBody();
                return;
            }

            RideGroundPlatform();

            var grounded = _controller.isGrounded;
            if (grounded)
            {
                _lastGroundedTime = Time.time;
                if (launched && Time.time - _launchTime > 0.1f)
                {
                    _launchHorizontal = Vector3.zero; // 착지
                }

                if (_velocity.y < 0f)
                {
                    _velocity.y = -2f; // 경사·계단에서 바닥에 붙어 있게
                }
            }

            if (ReadJump() && StunScale > 0f && Time.time - _lastGroundedTime <= CoyoteTime)
            {
                _velocity.y = Mathf.Sqrt(2f * _jumpHeight * -_gravity);
                _lastGroundedTime = -1f;
            }

            _velocity.y += _gravity * dt;
            _controller.Move((horizontal + Vector3.up * _velocity.y) * dt + push);

            if (transform.position.y < _fallRespawnY)
            {
                Respawn();
            }

            UpdateVignette(turned);
            KeepHeadOverBody();
        }

        /// <summary>순간이동 (스폰, 체크포인트로 돌아가기 등). CharacterController와 겹치지 않게 처리한다.</summary>
        public void TeleportTo(Vector3 position, Quaternion rotation)
        {
            _pushRemaining = 0f;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            _controller.enabled = true;
            _velocity = Vector3.zero;
            _launchHorizontal = Vector3.zero;
            JobExperienceWorld.Network.NetworkPlayer.Local?.MarkTeleported(); // 다른 기기에서 보간 없이 옮겨지게
        }

        /// <summary>점프대 등에서 날려 보낸다. 수평 속도는 착지할 때까지 유지된다.</summary>
        public void Launch(Vector3 velocity)
        {
            if (DebugFly) return;
            _velocity.y = velocity.y;
            _launchHorizontal = new Vector3(velocity.x, 0f, velocity.z);
            _launchTime = Time.time;
            _lastGroundedTime = -1f;
        }

        // 발 바로 아래 움직이는 발판(엘리베이터)이 있으면, 이번 프레임에 움직인 만큼 함께 옮긴다.
        // 발판은 DefaultExecutionOrder로 플레이어보다 먼저 움직이므로, 올라가는 중이면 발이 살짝 파묻힌 상태다.
        // 그래서 OnControllerColliderHit(접촉 중에는 잘 안 불림)·Move(파묻힌 콜라이더는 무시) 대신 아래로 구를 쏴서 찾고 위치를 직접 옮긴다.
        private void RideGroundPlatform()
        {
            _ridingMovingPlatform = false;
            if (_launchHorizontal != Vector3.zero || _velocity.y > 0.1f)
            {
                return; // 점프대·점프로 떠오르는 중
            }

            var radius = _controller.radius * 0.9f;
            var origin = transform.position + Vector3.up * (radius + PlatformProbeStart);
            // 아바타 물감 판정(PaintHitbox) 콜라이더는 발밑에 있어도 발판이 아니다
            var mask = ~LayerMask.GetMask("PaintHitbox");
            if (!Physics.SphereCast(origin, radius, Vector3.down, out var hit, PlatformProbeStart + PlatformProbeDepth, mask, QueryTriggerInteraction.Ignore) ||
                !(hit.collider.GetComponentInParent<MovingPlatform>() is { } platform))
            {
                return;
            }

            _ridingMovingPlatform = platform.IsMoving;
            var delta = platform.FrameDelta;
            // 접속 직후 서버 시간에 맞춰 발판이 순간이동한 경우는 따라가지 않는다.
            if (delta != Vector3.zero && delta.sqrMagnitude < 1f)
            {
                transform.position += delta;
                Physics.SyncTransforms();
            }
        }

        /// <summary>떨어졌을 때 돌아올 곳 (HasRespawnPose가 false면 아직 정해지지 않음)</summary>
        public Pose RespawnPose => _respawnPose;
        public bool HasRespawnPose => _hasRespawnPose;

        public void SetRespawnPoint(Vector3 position, Quaternion rotation)
        {
            _respawnPose = new Pose(position, rotation);
            _hasRespawnPose = true;
        }

        public void Respawn()
        {
            TeleportTo(_respawnPose.position, _respawnPose.rotation);
        }

        // 시점 다시 맞추기: 정면 재정렬 후 머리를 몸(리그 루트) 바로 위, 눈높이 _standingEyeHeight로 맞춘다.
        // 고정값을 더하지 않고 실제 머리 위치를 재는 이유: 런타임마다 추적 원점이 다르다
        // (Quest 눈높이 원점이면 머리 ≈ 0 m, XR 시뮬레이터·바닥 원점이면 머리 ≈ 1.2~1.7 m).
        private IEnumerator RecenterAfterTracking()
        {
            if (!_desktop && OVRManager.display != null)
            {
                OVRManager.display.RecenterPose();
            }

            // 추적이 시작·재정렬된 뒤의 머리 위치를 쓰도록 몇 프레임 기다린다.
            for (var i = 0; i < 5; i++)
            {
                yield return null;
            }

            AlignHeadOverBody("시점 맞추기");
            _calibrated = true;
        }

        // trackingSpace를 옮겨 머리가 리그 루트(=CharacterController) 바로 위, 눈높이에 오게 한다. 자연스러운 머리 움직임은 그 뒤로 그대로 따라간다.
        private void AlignHeadOverBody(string reason)
        {
            var head = transform.InverseTransformPoint(_rig.centerEyeAnchor.position); // 리그 루트 기준 머리 위치
            var correction = new Vector3(-head.x, _standingEyeHeight - head.y, -head.z);
            _rig.trackingSpace.position += transform.TransformVector(correction);
            _offCenterSince = -1f;
            Debug.Log($"[PlayerLocomotion] {reason}: 머리 {head.ToString("F2")} → 몸 위 눈높이 {_standingEyeHeight:F2} m");
        }

        private void KeepHeadOverBody()
        {
            if (!_calibrated || _desktop)
            {
                return;
            }

            var head = transform.InverseTransformPoint(_rig.centerEyeAnchor.position);
            var offCenter = new Vector2(head.x, head.z).magnitude > MaxHeadHorizontalOffset ||
                            Mathf.Abs(head.y - _standingEyeHeight) > MaxHeadHeightError;
            if (!offCenter)
            {
                _offCenterSince = -1f;
                return;
            }

            if (_offCenterSince < 0f)
            {
                _offCenterSince = Time.time;
            }
            else if (Time.time - _offCenterSince > RealignDelay)
            {
                AlignHeadOverBody("머리가 몸에서 벗어나 자동 보정");
            }
        }

        // ───────────── 입력 ─────────────

        private Vector2 ReadMove()
        {
            Vector2 value;
            if (_desktop)
            {
                var keyboard = Keyboard.current;
                value = Vector2.zero;
                if (keyboard != null && !DesktopMenu.BlocksInput)
                {
                    if (DesktopMenu.Pressed(keyboard.wKey)) value.y += 1f;
                    if (DesktopMenu.Pressed(keyboard.sKey)) value.y -= 1f;
                    if (DesktopMenu.Pressed(keyboard.dKey)) value.x += 1f;
                    if (DesktopMenu.Pressed(keyboard.aKey)) value.x -= 1f;
                }
            }
            else
            {
                value = OVRInput.Get(ControlSettings.MoveStick);
            }

            if (value.magnitude < StickDeadZone)
            {
                return Vector2.zero;
            }

            return Vector2.ClampMagnitude(value, 1f);
        }

        private bool ReadJump()
        {
            if (_desktop)
            {
                return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !DesktopMenu.BlocksInput;
            }

            // 다른 손(기본 왼손) 검지 트리거. 주로 쓰는 손 트리거는 물감총, 그립은 잡기 (ControlSettings)
            return OVRInput.GetDown(ControlSettings.JumpButton);
        }

        private bool ReadRecenter()
        {
            return !_desktop && OVRInput.GetDown(ControlSettings.RecenterButton);
        }

        // 회전했으면 true (비네트용). VR은 스틱 회전이 없다 (멀미가 심해서): 몸·회전 의자를 돌려 방향을 바꾼다.
        private bool HandleTurn(float dt) => _desktop && HandleDesktopLook(dt);

        private bool HandleDesktopLook(float dt)
        {
            var turned = false;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            var turn = 0f;
            if (keyboard != null)
            {
                if (DesktopMenu.Pressed(keyboard.qKey)) turn -= 1f;
                if (DesktopMenu.Pressed(keyboard.eKey)) turn += 1f;
            }

            if (turn != 0f)
            {
                transform.Rotate(0f, turn * DesktopTurnSpeed * dt, 0f);
                turned = true;
            }

            // 마우스 잠금(화면 클릭) 중이면 버튼 없이, 아니면 오른쪽 드래그로 (테스트용). 메뉴가 열려 있으면 안 돈다.
            if (mouse != null && !DesktopMenu.BlocksInput && (Cursor.lockState == CursorLockMode.Locked || DesktopMenu.Pressed(mouse.rightButton)))
            {
                var delta = mouse.delta.ReadValue() * DesktopLookSensitivity;
                transform.Rotate(0f, delta.x, 0f);
                _desktopPitch = Mathf.Clamp(_desktopPitch - delta.y, -80f, 80f);
                _rig.trackingSpace.localRotation = Quaternion.Euler(_desktopPitch, 0f, 0f);
                turned |= delta.x != 0f;
            }

            return turned;
        }

        // 실제로 움직인 속도로 판단한다 (스틱 입력값·접지 판정이 흔들려도 가만히 있으면 꺼지도록).
        private void UpdateVignette(bool turned)
        {
            if (_vignette == null)
            {
                return;
            }

            var velocity = _controller.velocity;
            var horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            var strength = ControlSettings.VignetteStrength;
            var target = Mathf.Clamp01(horizontalSpeed / _moveSpeed) * strength;

            // 공중: 접지 판정이 잠깐 끊기는 것은 무시하고, 실제로 떨어지거나 0.25초 넘게 떠 있을 때만.
            // 조건이 끊겨도 잠깐 유지한다 (트램폴린 꼭대기에서 수직 속도가 0 근처라 깜빡이던 것 방지).
            // 유지 시간이 짧아서 모서리에 걸려 isGrounded가 계속 false여도 멈춰 있으면 곧 꺼진다.
            if (Time.time - _lastGroundedTime > 0.25f && Mathf.Abs(velocity.y) > 1f)
            {
                _airborneVignetteUntil = Time.time + AirborneVignetteHold;
            }

            var airborne = Time.time < _airborneVignetteUntil;
            if (airborne || _ridingMovingPlatform)
            {
                target = Mathf.Max(target, strength * AirborneVignetteRatio);
            }

            if (turned)
            {
                _vignette.Flash(strength);
            }

            _vignette.Target = target;
            if (!airborne)
            {
                LogIfStuck(target, horizontalSpeed, velocity.y); // 트램폴린에서 튀는 중은 정상이라 경고하지 않는다
            }
        }

        // 진단: 입력이 없는데 비네트가 1초 넘게 켜져 있으면 원인을 한 번 로그로 남긴다.
        private float _stuckSince = -1f;
        private bool _stuckLogged;

        private void LogIfStuck(float target, float horizontalSpeed, float verticalSpeed)
        {
            var idle = ReadMove() == Vector2.zero;
            if (!idle || target <= 0.01f)
            {
                _stuckSince = -1f;
                return;
            }

            if (_stuckSince < 0f)
            {
                _stuckSince = Time.time;
            }

            if (!_stuckLogged && Time.time - _stuckSince > 1f)
            {
                _stuckLogged = true;
                Debug.LogWarning($"[PlayerLocomotion] 입력 없이 비네트가 켜져 있음: 수평 속도 {horizontalSpeed:F2} m/s, " +
                                 $"수직 속도 {verticalSpeed:F2} m/s, 접지 {_controller.isGrounded}, 위치 {transform.position}");
            }
        }

    }
}
