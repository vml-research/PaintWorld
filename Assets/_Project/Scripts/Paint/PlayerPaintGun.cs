using JobExperienceWorld.UI;
using System.Collections;
using System.Collections.Generic;
using JobExperienceWorld.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using Locomotion = JobExperienceWorld.Player.PlayerLocomotion;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 플레이어의 물감 무기 (플레이어 프리팹에 붙는다). 아레나(PaintArena) 안에 있으면 오른손에 고른 무기(PaintPlayerState.Weapon)가 나온다.
    ///   VR: 오른쪽 트리거. 데스크톱: 마우스 왼쪽 버튼, 화면 가운데 조준, 숫자 1~6으로 무기 바꾸기.
    /// 쏜 사람 기기에서 바로 공을 날리고(반응성), 서버에 쏜 위치·방향만 보낸다(FireRpc). 공 여러 개·퍼짐은 샷 번호로 정해 모든 기기가 같다.
    /// 서버는 검증 후 경로를 계산해 누가 맞았는지 정하고(서버 권한), 다른 기기에 공 표시와 맞은 위치를 알린다.
    /// 대걸레는 휘두른 구간(SwingRpc)과 닦은 바닥 위치(WipeRpc)를 보내고 서버가 판정한다.
    /// </summary>
    public partial class PlayerPaintGun : NetworkBehaviour
    {
        private const float MaxMuzzleDistanceFromHead = 1.8f;
        private const float TriggerPress = 0.6f;
        private const float DesktopAimDistance = 30f;
        private const float MeleeTargetCooldown = 0.5f;
        private const byte NoPellet = 255;
        private const byte HeadPart = 0; // AvatarHitboxes가 Head를 첫 번째로 만든다

        private readonly NetworkVariable<int> _hits = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkPlayer _player;
        private PaintPlayerState _state;
        private AvatarHitboxes _hitboxes;
        private static int _physicsSyncedFrame = -1;
        private OVRCameraRig _rig;

        // 손에 든 모양
        private GameObject _gun;
        private PaintWeaponType _gunType;
        private Transform _muzzle;
        private Transform _extra;      // 개틀링 총열 / 레일건 충전 구슬

        private Transform _aimLine;
        private float _lastShotVisual = -10f;

        // 소유자 입력 상태
        private bool _wasPressed;
        private float _pressStart;
        private float _spin;
        private float _charge;
        private Vector3 _lastWipePoint;
        private bool _wiping;
        private bool _swinging;
        private bool _swungThisPress;
        private byte _swingId, _serverSwingId;
        private bool _hasServerSwing, _serverSwingFlung;
        private float _serverSwingStart = -10f;
        private bool _hasMopPoint;
        private Vector3 _lastMopPoint, _segmentStart, _swingDirection;
        private float _swingStart, _swingTravel, _slowSince, _nextSegment, _nextSwing;
        private int _swingSegments;
        private readonly Collider[] _meleeBuffer = new Collider[32];
        private readonly List<RaycastHit> _pierceBodies = new List<RaycastHit>(32);
        private readonly HashSet<ulong> _swingTargets = new HashSet<ulong>();
        private float _lastServerSwingTime = -10f;
        private float _serverSwingTravel;
        private int _serverSwingSegments;
        private Transform[] _coils;
        private Renderer[][] _coilRenderers;
        private Transform[] _sparks;
        private Material _gunColor, _gunDark;
        private AudioSource _chargeAudio;
        private LineRenderer _stream;
        private readonly List<Vector3> _streamPoints = new List<Vector3>(17);
        private readonly List<Vector3> _smoothStreamPoints = new List<Vector3>(48);
        private float _streamDroplets;
        private ushort _lastStreamShot;
        private Transform[] _previewDots;
        private Renderer[] _previewRenderers;
        private MaterialPropertyBlock _dotProperties;
        private readonly List<Vector3> _previewPath = new List<Vector3>(64);
        private float _recoilStart = -10f;
        private float _offHapticUntil;
        private int _litCoils;
        private readonly NetworkVariable<byte> _railCharge = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private float _nextFireTime;
        private ushort _shotCounter;
        private float _hapticUntil;
        private float _hapticAmplitude;
        private int _lastHitFeedbackFrame = -1;

        // 서버
        private float _lastServerShotTime = -10f;
        private float _lastServerWipeTime = -10f;
        private readonly Dictionary<ulong, float> _meleeHitTimes = new Dictionary<ulong, float>();

        /// <summary>접속한 모든 플레이어의 총 (점수판·서버 판정용).</summary>
        public static readonly List<PlayerPaintGun> All = new List<PlayerPaintGun>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            _physicsSyncedFrame = -1;
        }

        public int Hits => _hits.Value;

        /// <summary>아레나 안이라 손에 무기가 나와 있는지 (데스크톱 손 자세·애니메이션용)</summary>
        public bool IsHoldingGun => _gun != null && _gun.activeSelf;
        public int ColorIndex => _state != null ? _state.ColorIndex : 0;
        public PaintWeaponType Weapon => _state != null ? _state.Weapon : PaintWeaponType.Shooter;
        private bool SpecialActive => _state != null && _state.SpecialActive;
        public PaintWeaponSpec Spec => PaintWeapons.Get(Weapon, SpecialActive);
        public NetworkPlayer NetPlayer => _player;
        public PaintPlayerState State => _state;
        public Transform GunHandAnchor => _gun != null ? _gun.transform : null;
        public Transform Muzzle => _muzzle;
        public Vector3 MopTipPosition => _muzzle != null ? _muzzle.position : transform.position;
        /// <summary>레일건 충전 정도 0~1 (소유자, HUD용)</summary>
        public float Charge => _charge;
        public bool IsCooling => Weapon == PaintWeaponType.Railgun && Time.time < _nextFireTime;

        public override void OnNetworkSpawn()
        {
            _dotProperties = new MaterialPropertyBlock();
            _player = GetComponent<NetworkPlayer>();
            _state = GetComponent<PaintPlayerState>();
            _hitboxes = GetComponentInChildren<AvatarHitboxes>(true);
            if (_state != null)
            {
                _state.ColorChanged += DestroyGun; // 다음 프레임에 새 색·무기로 다시 만든다
                _state.WeaponChanged += DestroyGun;
            }

            All.Add(this);
            if (IsOwner)
            {
                _rig = FindAnyObjectByType<OVRCameraRig>();
            }
        }

        public override void OnNetworkDespawn()
        {
            StopAllCoroutines();
            if (_specialPrompt != null) Destroy(_specialPrompt.gameObject);
            _specialPrompt = null;
            _specialFlashUntil = 0f;
            StopHaptics();
            All.Remove(this);
            if (_state != null)
            {
                _state.ColorChanged -= DestroyGun;
                _state.WeaponChanged -= DestroyGun;
            }

            DestroyGun();
        }

        private void DestroyGun()
        {
            CancelInput();
            if (_gun != null)
            {
                Destroy(_gun);
                _gun = null;
                _muzzle = null;
                _extra = null;
                _aimLine = null;
            }

            _stream = null;
            _coils = null;
            _coilRenderers = null;
            _sparks = null;
            _chargeAudio = null;
            _previewDots = null;
            _previewRenderers = null;
            _hasMopPoint = false;
        }

        private void CancelInput()
        {
            _charge = 0f;
            _spin = 0f;
            _wiping = false;
            _swinging = false;
            _swungThisPress = false;
            _hasMopPoint = false;
            _wasPressed = false;
            _litCoils = 0;
            if (IsOwner)
            {
                if (IsSpawned && _railCharge.Value != 0) _railCharge.Value = 0;
                if (Locomotion.Local != null) Locomotion.Local.MoveSpeedScale = 1f;
            }
            if (_chargeAudio != null) _chargeAudio.Stop();
            HidePreview();
            if (_stream != null) _stream.enabled = false;
            if (_aimLine != null) _aimLine.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_specialPrompt != null) _specialPrompt.Hide();
            CancelInput();
            StopHaptics();
            if (_gun != null) _gun.SetActive(false);
        }

        private void StopHaptics()
        {
            if (!IsOwner || Locomotion.Local == null || Locomotion.Local.IsDesktopMode) return;
            _hapticUntil = _offHapticUntil = 0f;
            OVRInput.SetControllerVibration(0f, 0f, JobExperienceWorld.Player.ControlSettings.MainController);
            OVRInput.SetControllerVibration(0f, 0f, JobExperienceWorld.Player.ControlSettings.OffController);
        }

        private void Update()
        {
            if (!IsSpawned || !NetworkVisuals.Renders(this) || _player == null)
            {
                return;
            }

            var arena = PaintArena.Instance;
            var inArena = arena != null && _player.Feet != null && arena.Contains(_player.Feet.position);
            UpdateGunVisual(arena, inArena);

            if (IsOwner)
            {
                if (Locomotion.Local != null && Locomotion.Local.IsDesktopMode && JobExperienceWorld.Player.DesktopMenu.BlocksInput)
                {
                    CancelInput();
                }
                else
                {
                    UpdateSpecialInput(inArena);
                    UpdateOwnerInput(arena, inArena);
                }
                if (_hapticUntil > 0f && Time.time > _hapticUntil)
                {
                    _hapticUntil = 0f;
                    OVRInput.SetControllerVibration(0f, 0f, JobExperienceWorld.Player.ControlSettings.MainController);
                }
            }

            if (IsOwner && _offHapticUntil > 0f && Time.time >= _offHapticUntil)
            {
                _offHapticUntil = 0f;
                OVRInput.SetControllerVibration(0f, 0f, JobExperienceWorld.Player.ControlSettings.OffController);
            }
            UpdateWeaponAnimation();
            UpdateStream(arena, inArena);
        }

        // ───────────── 쏘기 (소유자) ─────────────

        private bool ReadFire()
        {
            var locomotion = Locomotion.Local;
            if (locomotion != null && locomotion.IsDesktopMode)
            {
                return Mouse.current != null && JobExperienceWorld.Player.DesktopMenu.Pressed(Mouse.current.leftButton);
            }

            return OVRInput.Get(JobExperienceWorld.Player.ControlSettings.FireTrigger) > TriggerPress;
        }

        private void UpdateOwnerInput(PaintArena arena, bool inArena)
        {
            var canAct = inArena && _gun != null && (_state == null || !_state.IsDown) && ArenaMatch.CanFire;
            if (!canAct)
            {
                CancelInput();
                return;
            }
            if (Weapon == PaintWeaponType.Mop && SpecialActive)
            {
                CancelInput();
                return;
            }
            var pressed = ReadFire();
            var pressedNow = pressed && !_wasPressed;
            var released = canAct && !pressed && _wasPressed;
            _wasPressed = pressed;
            if (pressedNow)
            {
                _pressStart = Time.time;
            }

            var spec = Spec;
            var ink = _state != null ? _state.Ink : PaintPlayerState.MaxInk;
            var ready = Time.time >= _nextFireTime && ink >= spec.Ink;
            switch (Weapon)
            {
                case PaintWeaponType.Gatling:
                    _spin = pressed ? _spin + Time.deltaTime : 0f;
                    if (pressed && (SpecialActive || _spin >= PaintWeapons.GatlingSpinUp) && ready)
                    {
                        FireLocal(arena, spec, 0f);
                    }

                    break;
                case PaintWeaponType.Railgun:
                    if (pressed && ready)
                    {
                        _charge = Mathf.Min(1f, _charge + Time.deltaTime / PaintWeapons.RailChargeTimeFor(SpecialActive));
                    }
                    else if (released)
                    {
                        if (_charge >= PaintWeapons.RailMinCharge && ready)
                        {
                            FireLocal(arena, spec, _charge);
                        }

                        _charge = 0f;
                    }
                    else
                    {
                        _charge = 0f;
                    }

                    break;
                case PaintWeaponType.Mop:
                    UpdateMop(arena, spec, pressed, pressedNow);
                    break;
                case PaintWeaponType.Bomb:
                    UpdateBombPreview(arena, pressed);
                    if (released && ready)
                    {
                        FireLocal(arena, spec, 0f);
                    }

                    break;
                default: // 슈터·호스: 누르고 있으면 연사
                    if (pressed && ready)
                    {
                        FireLocal(arena, spec, 0f);
                    }

                    break;
            }
            var quantized = (byte)Mathf.RoundToInt(_charge * 20f);
            if (_railCharge.Value != quantized) _railCharge.Value = quantized;
            if (Locomotion.Local != null)
                Locomotion.Local.MoveSpeedScale = Weapon == PaintWeaponType.Railgun && _charge > 0f && !SpecialActive ? PaintWeapons.RailChargingMoveScale : 1f;
        }

        private void UpdateMop(PaintArena arena, PaintWeaponSpec spec, bool pressed, bool pressedNow)
        {
            if (_muzzle == null) return;
            var desktop = Locomotion.Local != null && Locomotion.Local.IsDesktopMode;
            if (pressedNow)
            {
                _wiping = false;
                _swungThisPress = false;
            }
            if (desktop && pressedNow && !_swinging && Time.time >= _nextSwing)
                StartSwing();
            if (desktop && _swinging)
            {
                var eye = _rig.centerEyeAnchor;
                var yaw = Mathf.Lerp(60f, -60f, Mathf.Clamp01((Time.time - _swingStart) / PaintWeapons.MopDesktopSwingTime));
                var facing = Quaternion.Euler(0f, eye.eulerAngles.y + yaw, 0f);
                _gun.transform.SetPositionAndRotation(eye.position - Vector3.up * 0.35f + facing * Vector3.forward * 0.5f, facing);
            }
            else if (desktop && pressed && Time.time - _pressStart >= PaintWeapons.MopTapTime)
            {
                var point = DesktopWipePoint();
                // 머리를 바닥에 대되 모델 길이를 유지한다.
                var direction = (point - _gun.transform.position).normalized;
                _gun.transform.SetPositionAndRotation(point - direction * PaintWeapons.MopLength, Quaternion.LookRotation(direction));
            }

            var head = _muzzle.position;
            var delta = _hasMopPoint ? head - _lastMopPoint : Vector3.zero;
            var speed = delta.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            if (!desktop && pressed && !_swungThisPress && !_swinging && speed >= PaintWeapons.MopSwingSpeed && Time.time >= _nextSwing)
                StartSwing();
            if (_swinging)
            {
                _swingTravel += delta.magnitude;
                if (delta.sqrMagnitude > 0.00001f) _swingDirection = delta;
                if (Time.time >= _nextSegment && _swingSegments < PaintWeapons.MopMaxSegments)
                {
                    if (Vector3.Distance(_segmentStart, head) <= 1.5f)
                    {
                        SwingRpc(_segmentStart, head, _swingId);
                        arena.ShowSwipe(_segmentStart, head, ColorIndex);
                        Vibrate(0.35f, 0.05f);
                        _swingSegments++;
                    }
                    _segmentStart = head;
                    _nextSegment = Time.time + PaintWeapons.MopSegmentInterval;
                }
                if (speed >= PaintWeapons.MopSwingEndSpeed) _slowSince = Time.time;
                var ended = desktop ? Time.time - _swingStart >= PaintWeapons.MopDesktopSwingTime :
                    !pressed || Time.time - _slowSince >= 0.1f || Time.time - _swingStart >= PaintWeapons.MopSwingMaxTime;
                if (ended || _swingSegments >= PaintWeapons.MopMaxSegments)
                {
                    _swinging = false;
                    _nextSwing = Time.time + PaintWeapons.MopSwingCooldown;
                    if (_swingSegments > 0 && _swingTravel >= PaintWeapons.MopFlingMinTravel)
                    {
                        var direction = Vector3.ProjectOnPlane(_swingDirection, Vector3.up).normalized;
                        if (direction.sqrMagnitude > 0f)
                            FireLocal(arena, spec, 0f, head, (direction + Vector3.up * 0.25f).normalized);
                    }
                }
            }
            else if (pressed && (desktop ? Time.time - _pressStart >= PaintWeapons.MopTapTime : speed < PaintWeapons.MopSwingSpeed))
            {
                if (Physics.Raycast(head + Vector3.up * 0.02f, Vector3.down, out var hit, PaintWeapons.MopWipeHeight + 0.02f,
                    PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore) && hit.collider.TryGetComponent<PaintableSurface>(out _))
                {
                    if (!_wiping || Vector3.Distance(hit.point, _lastWipePoint) >= PaintWeapons.MopWipeStep)
                    {
                        WipeRpc(hit.point);
                        Vibrate(0.25f, 0.04f);
                        _lastWipePoint = hit.point;
                    }
                    _wiping = true;
                }
                else _wiping = false;
            }
            else _wiping = false;
            _lastMopPoint = head;
            _hasMopPoint = true;
        }

        private void StartSwing()
        {
            _swinging = true;
            _swungThisPress = true;
            _swingId = unchecked((byte)(_swingId + 1));
            _wiping = false;
            _swingStart = _slowSince = Time.time;
            _nextSegment = Time.time + PaintWeapons.MopSegmentInterval;
            _segmentStart = _muzzle.position;
            _swingTravel = 0f;
            _swingSegments = 0;
        }

        private void FireLocal(PaintArena arena, PaintWeaponSpec spec, float charge)
        {
            if (_muzzle == null)
            {
                return;
            }

            ThrowDirection(out var origin, out var direction);
            FireLocal(arena, spec, charge, origin, direction);
        }

        private void FireLocal(PaintArena arena, PaintWeaponSpec spec, float charge, Vector3 origin, Vector3 direction)
        {
            _nextFireTime = Time.time + spec.Interval;
            _lastShotVisual = Time.time;
            var shotId = ++_shotCounter;
            SpawnPellets(arena, spec, origin, direction, shotId, charge);
            _lastStreamShot = shotId;
            FireRpc(origin, direction, shotId, charge, _swingId, SpecialActive);
            if (Weapon == PaintWeaponType.Railgun)
            {
                _recoilStart = Time.time;
                PaintSfx.Instance?.Play(PaintSfx.Clip.RailFire, origin, 0.8f);
                Vibrate(1f, 0.3f);
                if (Locomotion.Local != null)
                {
                    Locomotion.Local.Push(-Vector3.ProjectOnPlane(direction, Vector3.up).normalized * PaintWeapons.RailRecoilPush, 0.15f);
                    if (!Locomotion.Local.IsDesktopMode)
                    {
                        OVRInput.SetControllerVibration(0.5f, 0.5f, JobExperienceWorld.Player.ControlSettings.OffController);
                        _offHapticUntil = Time.time + 0.2f;
                    }
                }
            }
            else
            {
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.Fire, 0.35f);
                Vibrate(Weapon == PaintWeaponType.Hose ? 0.15f : 0.5f, Weapon == PaintWeaponType.Hose ? 0.1f : 0.05f);
            }
        }

        private void ThrowDirection(out Vector3 origin, out Vector3 direction)
        {
            origin = _muzzle.position;
            direction = _muzzle.forward;
            if (Locomotion.Local != null && Locomotion.Local.IsDesktopMode && _rig != null)
                direction = Weapon == PaintWeaponType.Bomb
                    ? (_rig.centerEyeAnchor.forward + Vector3.up * 0.3f).normalized
                    : DesktopAimDirection(origin);
        }

        private void HidePreview()
        {
            if (_previewDots == null) return;
            foreach (var dot in _previewDots) if (dot != null) dot.gameObject.SetActive(false);
        }

        private void UpdateBombPreview(PaintArena arena, bool pressed)
        {
            HidePreview();
            if (!pressed || arena.TrajectoryDotMaterial == null || _rig == null) return;
            if (_previewDots == null)
            {
                _previewDots = new Transform[PaintWeapons.BombPreviewDots];
                _previewRenderers = new Renderer[_previewDots.Length];
                for (var i = 0; i < _previewDots.Length; i++)
                {
                    var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(dot.GetComponent<Collider>());
                    dot.transform.SetParent(_gun.transform, false);
                    _previewDots[i] = dot.transform;
                    var renderer = dot.GetComponent<Renderer>();
                    renderer.sharedMaterial = arena.TrajectoryDotMaterial;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    _previewRenderers[i] = renderer;
                    dot.SetActive(false);
                }
            }
            ThrowDirection(out var origin, out var direction);
            var velocity = direction * Spec.Speed;
            _previewPath.Clear();
            _previewPath.Add(origin);
            var pathLength = 0f;
            var previous = origin;
            for (var time = PaintWeapons.BombPreviewStep; time <= Spec.MaxFlight + 0.0001f; time += PaintWeapons.BombPreviewStep)
            {
                var point = PaintBallistics.PositionAt(origin, velocity, Spec.Gravity, Mathf.Min(time, Spec.MaxFlight));
                var hitSomething = PaintBallistics.RaycastWorldOrBody(previous, point, _hitboxes, out var hit);
                if (hitSomething) point = hit.point;
                pathLength += Vector3.Distance(previous, point);
                _previewPath.Add(point);
                previous = point;
                if (hitSomething) break;
            }
            var shownLength = pathLength * PaintWeapons.BombPreviewShown;
            if (shownLength < 0.01f) return;
            var shownCount = Mathf.Min(_previewDots.Length, Mathf.Max(2, Mathf.CeilToInt(shownLength / (Spec.Speed * PaintWeapons.BombPreviewStep))));
            var segment = 1;
            var covered = 0f;
            for (var i = 0; i < shownCount; i++)
            {
                var distance = shownLength * i / shownCount;
                while (segment < _previewPath.Count - 1 && covered + Vector3.Distance(_previewPath[segment - 1], _previewPath[segment]) < distance)
                {
                    covered += Vector3.Distance(_previewPath[segment - 1], _previewPath[segment]);
                    segment++;
                }
                var from = _previewPath[segment - 1];
                var to = _previewPath[segment];
                var point = Vector3.Lerp(from, to, (distance - covered) / Mathf.Max(0.0001f, Vector3.Distance(from, to)));
                var fraction = i / (float)shownCount;
                _previewDots[i].SetPositionAndRotation(point, _rig.centerEyeAnchor.rotation);
                _previewDots[i].localScale = Vector3.one * Mathf.Lerp(0.05f, 0.025f, fraction);
                var color = PaintPalette.Colors[ColorIndex];
                color.a = Mathf.Lerp(0.9f, 0f, fraction);
                _dotProperties.SetColor("_BaseColor", color);
                _previewRenderers[i].SetPropertyBlock(_dotProperties);
                _previewDots[i].gameObject.SetActive(true);
            }
        }

        private void UpdateStream(PaintArena arena, bool inArena)
        {
            if (_stream == null) return;
            _stream.enabled = false;
            if (!inArena || arena == null || _muzzle == null)
            {
                _streamDroplets = 0f;
                return;
            }
            arena.CollectStream(OwnerClientId, _lastStreamShot, _streamPoints);
            if (Time.time - _lastShotVisual <= 0.12f) _streamPoints.Insert(0, _muzzle.position);
            if (_streamPoints.Count < 2)
            {
                _streamDroplets = 0f;
                return;
            }
            _smoothStreamPoints.Clear();
            _smoothStreamPoints.Add(_streamPoints[0]);
            for (var i = 0; i < _streamPoints.Count - 1; i++)
            {
                var p0 = _streamPoints[Mathf.Max(0, i - 1)];
                var p1 = _streamPoints[i];
                var p2 = _streamPoints[i + 1];
                var p3 = _streamPoints[Mathf.Min(_streamPoints.Count - 1, i + 2)];
                var divisions = Mathf.Min(3, 48 - _smoothStreamPoints.Count);
                for (var j = 1; j <= divisions; j++)
                {
                    var t = j / (float)divisions;
                    _smoothStreamPoints.Add(0.5f * (2f * p1 + (p2 - p0) * t +
                        (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
                        (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            _stream.positionCount = _smoothStreamPoints.Count;
            for (var i = 0; i < _smoothStreamPoints.Count; i++) _stream.SetPosition(i, _smoothStreamPoints[i]);
            _stream.enabled = true;
            _stream.widthMultiplier = SpecialActive ? 2f : 1f;
            if (Time.time - _lastShotVisual > 0.12f)
            {
                _streamDroplets = 0f;
                return;
            }
            _streamDroplets += Time.deltaTime * 18f;
            while (_streamDroplets >= 1f)
            {
                _streamDroplets -= 1f;
                var along = Mathf.Sqrt(Random.value) * (_smoothStreamPoints.Count - 1);
                var index = Mathf.Min(Mathf.FloorToInt(along), _smoothStreamPoints.Count - 2);
                var point = Vector3.Lerp(_smoothStreamPoints[index], _smoothStreamPoints[index + 1], along - index);
                var velocity = (_smoothStreamPoints[index + 1] - _smoothStreamPoints[index]) /
                    (PaintWeapons.Get(PaintWeaponType.Hose).Interval / 3f);
                arena.EmitDroplets(point, velocity * 0.6f, 0.6f, 1, ColorIndex, Random.Range(0.015f, 0.03f), 0.4f);
            }
        }

        private Vector3 DesktopAimDirection(Vector3 origin)
        {
            var eye = _rig.centerEyeAnchor;
            var far = eye.position + eye.forward * DesktopAimDistance;
            var aimPoint = PaintBallistics.RaycastWorldOrBody(eye.position, far, _hitboxes, out var aimHit) ? aimHit.point : far;
            return (aimPoint - origin).normalized;
        }

        private void SpawnPellets(PaintArena arena, PaintWeaponSpec spec, Vector3 origin, Vector3 direction, ushort shotId, float charge)
        {
            for (var i = 0; i < spec.Pellets; i++)
            {
                var velocity = PaintWeapons.PelletDirection(spec, direction, shotId, i) * spec.Speed;
                arena.SpawnProjectile(OwnerClientId, shotId, (byte)i, origin, velocity, spec, ColorIndex, _hitboxes, spec.Pierce ? PaintWeapons.RailRange(charge) / spec.Speed : -1f, spec.Pierce);
            }
        }

        public void Vibrate(float amplitude, float duration)
        {
            var locomotion = Locomotion.Local;
            if (locomotion != null && !locomotion.IsDesktopMode)
            {
                // 같은 발의 맞힘 알림이 다운시킴 진동을 약하게 만들거나 일찍 끊지 않게 한다.
                _hapticAmplitude = Time.time < _hapticUntil ? Mathf.Max(_hapticAmplitude, amplitude) : amplitude;
                _hapticUntil = Mathf.Max(_hapticUntil, Time.time + duration);
                OVRInput.SetControllerVibration(0.5f, _hapticAmplitude, JobExperienceWorld.Player.ControlSettings.MainController);
            }
        }

        // 대걸레 머리가 닿는 바닥 (발 앞, 바닥 높이)
        private Vector3 DesktopWipePoint()
        {
            var feet = _player.Feet != null ? _player.Feet.position : transform.position;
            var forward = Vector3.ProjectOnPlane(_player.Head.forward, Vector3.up).normalized;
            var point = feet + forward * 0.9f;
            if (Physics.Raycast(point + Vector3.up * 0.8f, Vector3.down, out var hit, 1.6f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore))
            {
                point.y = hit.point.y;
            }

            return point;
        }

        // ───────────── 서버 판정 ─────────────

        private bool ServerCanAct(PaintArena arena)
        {
            return arena != null && _player != null && _player.Feet != null && arena.Contains(_player.Feet.position) &&
                   (_state == null || !_state.IsDown) && ArenaMatch.CanFire; // 라운드 카운트다운·결과 중에는 막는다
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void FireRpc(Vector3 origin, Vector3 direction, ushort shotId, float charge, byte swingId, bool special)
        {
            var arena = PaintArena.Instance;
            if (!ServerCanAct(arena) || !IsFinite(origin) || !IsFinite(direction) || float.IsNaN(charge) || float.IsInfinity(charge))
            {
                return; // 아레나 밖·다운 중에는 쏠 수 없다
            }

            var weapon = Weapon;
            special = special && _state != null && _state.ServerAcceptSpecialShot;
            var spec = PaintWeapons.Get(weapon, special);
            if (weapon == PaintWeaponType.Mop && SpecialActive) return;
            charge = Mathf.Clamp01(charge);
            if (Time.time - _lastServerShotTime < spec.Interval * 0.6f || direction.sqrMagnitude < 0.5f ||
                (origin - _player.Head.position).sqrMagnitude > (weapon == PaintWeaponType.Mop ? 2.4f * 2.4f : MaxMuzzleDistanceFromHead * MaxMuzzleDistanceFromHead) ||
                (weapon == PaintWeaponType.Railgun && charge < PaintWeapons.RailMinCharge))
            {
                return; // 너무 빠른 연사, 잘못된 방향, 머리에서 너무 먼 총구, 덜 모은 레일건은 무시
            }

            if (weapon == PaintWeaponType.Mop)
            {
                if (!_hasServerSwing || swingId != _serverSwingId || _serverSwingFlung ||
                    _serverSwingTravel < PaintWeapons.MopFlingMinTravel) return;
            }

            if (spec.Ink > 0f && _state != null && !_state.ServerTrySpendInk(spec.Ink))
            {
                return; // 잉크가 없다
            }

            _lastServerShotTime = Time.time;
            if (weapon == PaintWeaponType.Mop) _serverSwingFlung = true;
            direction.Normalize();
            ShotRpc(TurfManager.Generation, origin, direction, shotId, charge, special);

            if (weapon == PaintWeaponType.Railgun)
            {
                Physics.SyncTransforms();
                var distance = PaintBallistics.TracePierce(origin, direction, PaintWeapons.RailRange(charge), _hitboxes,
                    _pierceBodies, out var worldHit, out var hasWorld);
                foreach (var body in _pierceBodies)
                    ServerHitBody(arena, body.collider, body.point, body.normal, PaintWeapons.RailDamage(charge), body.distance / spec.Speed, shotId, NoPellet);
                var endTime = distance / spec.Speed;
                if (hasWorld && worldHit.collider.TryGetComponent<PaintableSurface>(out _))
                    ServerPaintSurface(worldHit.point, worldHit.normal, PaintWeapons.RailEndRadius(charge), endTime);
                ServerPaintPath(origin, direction * spec.Speed, endTime, PaintWeapons.RailPathRadius(charge));
                BeamRpc(TurfManager.Generation, origin, origin + direction * distance, hasWorld ? worldHit.normal : -direction, charge, hasWorld, special);
                return;
            }

            for (var pellet = 0; pellet < spec.Pellets; pellet++)
            {
                var velocity = PaintWeapons.PelletDirection(spec, direction, shotId, pellet) * spec.Speed;
                var hasHit = Trace(origin, velocity, spec, out var hit, out var flightTime, weapon == PaintWeaponType.Bomb);
                if (!hasHit)
                {
                    continue;
                }

                if (weapon == PaintWeaponType.Bomb)
                {
                    ServerExplode(arena, hit.point, hit.normal, flightTime, shotId);
                    continue;
                }

                if (PaintBallistics.IsBody(hit.collider))
                {
                    var damage = spec.Damage;
                    ServerHitBody(arena, hit.collider, hit.point, hit.normal, damage, flightTime, shotId, (byte)pellet);
                }
                else if (hit.collider.TryGetComponent<PaintableSurface>(out _) && TurfManager.Instance != null)
                {
                    // 바닥·벽·엄폐물: 영역 칠하기 (서버가 칸을 세고 모두에게 알린다)
                    ServerPaintSurface(hit.point, hit.normal, spec.PaintRadius, flightTime);
                }
            }
        }

        // 사람: 아레나 안의 다른 플레이어만 맞는다 (아레나 밖 사람 몸은 가림막처럼 막기만 한다)
        private void ServerHitBody(PaintArena arena, Collider collider, Vector3 point, Vector3 normal, int damage, float flightTime, ushort shotId, byte pellet)
        {
            var target = collider.GetComponentInParent<PlayerPaintGun>();
            if (!IsValidTarget(arena, target))
            {
                return;
            }

            var part = target._hitboxes.IndexOf(collider);
            if (part >= 0)
            {
                ServerApplyHit(target, part, point, normal, damage, flightTime, shotId, pellet);
            }
        }

        private bool IsValidTarget(PaintArena arena, PlayerPaintGun target)
        {
            return target != null && target != this && target._hitboxes != null && target._player != null && target._player.Feet != null &&
                   arena.Contains(target._player.Feet.position);
        }

        // 맞은 위치는 그 판정 콜라이더 기준 좌표로 보낸다 (기기마다 자세가 조금 달라도 같은 몸 부위)
        private void ServerApplyHit(PlayerPaintGun target, int part, Vector3 point, Vector3 normal, int damage, float flightTime, ushort shotId, byte pellet, int paintColor = -1)
        {
            var partTransform = target._hitboxes.PartTransform(part);
            var downed = false;
            if (flightTime > 0.01f)
            {
                // 공이 실제로 도착할 때 데미지 (HitRpc는 바로 보내 기기마다 공을 몸에서 멈추고 효과를 같은 도착 시간에 낸다)
                if (target._state != null) downed = target._state.ServerReserveDamage(damage);
                target.StartCoroutine(ServerDamageLater(target, damage, flightTime));
            }
            else
            {
                _hits.Value++;
                if (target._state != null)
                {
                    downed = target._state.ServerDamage(damage, this);
                }
            }

            HitRpc(TurfManager.Generation, target.NetworkObjectId, (byte)part, partTransform.InverseTransformPoint(point),
                partTransform.InverseTransformDirection(normal), flightTime, shotId, pellet, (byte)Mathf.Clamp(damage, 0, 255), downed,
                (byte)(paintColor < 0 ? ColorIndex : paintColor));
        }

        // 타깃 쪽 코루틴 (쏜 사람이 나가도 예약이 풀리게). 쏜 사람이 없어졌거나 타깃이 아레나를 나갔으면 데미지 없음
        private IEnumerator ServerDamageLater(PlayerPaintGun target, int damage, float delay)
        {
            var match = ArenaMatch.Instance;
            var decision = match != null ? match.DecisionId : 0;
            yield return new WaitForSeconds(delay);
            if (target._state != null) target._state.ServerReleaseDamage(damage);
            if (!ArenaMatch.CanFire || (match != null && decision != match.DecisionId)) yield break;
            if (this == null || !IsSpawned || PaintArena.Instance == null || !IsValidTarget(PaintArena.Instance, target)) yield break;
            _hits.Value++;
            if (target._state != null) target._state.ServerDamage(damage, this);
        }

        // 물감 폭탄: 닿은 곳에서 반지름 2 m를 칠하고, 그 안의 사람은 가까울수록 크게 다친다
        private void ServerExplode(PaintArena arena, Vector3 point, Vector3 normal, float flightTime, ushort shotId, int paintColor = -1, bool credit = true)
        {
            var color = paintColor < 0 ? ColorIndex : paintColor;
            var spec = PaintWeapons.Get(PaintWeaponType.Bomb);
            if (TurfManager.Instance != null)
            {
                ServerPaintSurface(point + normal * 0.05f, normal, PaintWeapons.BombRadius, flightTime, color, credit);
            }

            BurstRpc(TurfManager.Generation, point, normal, flightTime, (byte)color);
            foreach (var target in All)
            {
                if (!IsValidTarget(arena, target))
                {
                    continue;
                }

                var part = target._hitboxes.NearestPart(point, out var closest, out var distance);
                if (part < 0 || distance > PaintWeapons.BombRadius)
                {
                    continue;
                }

                var damage = Mathf.RoundToInt(Mathf.Lerp(spec.Damage, spec.Damage * 0.35f, distance / PaintWeapons.BombRadius));
                var away = closest - point;
                ServerApplyHit(target, part, closest, away.sqrMagnitude > 1e-4f ? -away.normalized : normal, damage, flightTime, shotId, NoPellet, color);
            }
        }

        // 레일건: 공이 지나간 아래 바닥도 칠한다 (0.8 m마다, 바닥이 2.5 m 안에 있을 때만)
        private void ServerPaintPath(Vector3 origin, Vector3 velocity, float endTime, float radius)
        {
            var turf = TurfManager.Instance;
            if (turf == null)
            {
                return;
            }

            var speed = velocity.magnitude;
            var step = PaintWeapons.RailPathStep / Mathf.Max(1f, speed);
            for (var t = step; t < endTime; t += step)
            {
                var point = origin + velocity * t;
                if (Physics.Raycast(point, Vector3.down, out var hit, 2.5f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore) &&
                    hit.normal.y > 0.7f && hit.collider.TryGetComponent<PaintableSurface>(out _))
                {
                    ServerPaintSurface(hit.point, hit.normal, radius, t);
                }
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SwingRpc(Vector3 from, Vector3 to, byte swingId)
        {
            var arena = PaintArena.Instance;
            if (!ServerCanAct(arena) || SpecialActive || Weapon != PaintWeaponType.Mop || Time.time - _lastServerSwingTime < 0.03f ||
                !IsFinite(from) || !IsFinite(to) || Vector3.Distance(from, _player.Head.position) > 2.4f ||
                Vector3.Distance(to, _player.Head.position) > 2.4f || Vector3.Distance(from, to) > 1.5f) return;
            if (!_hasServerSwing || swingId != _serverSwingId)
            {
                if (Time.time - _serverSwingStart < PaintWeapons.MopSwingCooldown * 0.6f) return;
                _hasServerSwing = true;
                _serverSwingId = swingId;
                _serverSwingStart = Time.time;
                _serverSwingFlung = false;
                _serverSwingTravel = 0f;
                _serverSwingSegments = 0;
                _swingTargets.Clear();
            }
            if (_serverSwingSegments >= PaintWeapons.MopMaxSegments) return;
            if (_state != null && !_state.ServerTrySpendInk(PaintWeapons.MopSegmentInk)) return;
            _serverSwingTravel += Vector3.Distance(from, to);
            _serverSwingSegments++;
            _lastServerSwingTime = Time.time;
            Physics.SyncTransforms();
            var count = Physics.OverlapCapsuleNonAlloc(from, to, PaintWeapons.MopHitRadius, _meleeBuffer,
                AvatarHitboxes.Mask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var collider = _meleeBuffer[i];
                var target = collider.GetComponentInParent<PlayerPaintGun>();
                if (!IsValidTarget(arena, target) || _swingTargets.Contains(target.OwnerClientId)) continue;
                var part = target._hitboxes.IndexOf(collider);
                if (part < 0) continue;
                _swingTargets.Add(target.OwnerClientId);
                var point = collider.ClosestPoint(to);
                var normal = to - point;
                ServerApplyHit(target, part, point, normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up,
                    PaintWeapons.MopDamage, 0f, 0, NoPellet);
            }
            if (Physics.Raycast(to, Vector3.down, out var hit, 2.5f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore) &&
                hit.collider.TryGetComponent<PaintableSurface>(out _))
                ServerPaintSurface(hit.point, hit.normal, PaintWeapons.MopPaintRadius, 0f);
            SwipeRpc(from, to);
        }

        [Rpc(SendTo.NotOwner)]
        private void SwipeRpc(Vector3 from, Vector3 to)
        {
            if (NetworkVisuals.Renders(this)) PaintArena.Instance?.ShowSwipe(from, to, ColorIndex);
        }

        private static bool IsFinite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void WipeRpc(Vector3 point)
        {
            var arena = PaintArena.Instance;
            if (!ServerCanAct(arena) || SpecialActive || !IsFinite(point) || Weapon != PaintWeaponType.Mop || Time.time - _lastServerWipeTime < 0.05f)
            {
                return;
            }

            var feet = _player.Feet.position;
            var offset = point - feet;
            if (Mathf.Abs(offset.y) > 1.2f || Vector3.Distance(point, _player.Head.position) > 2.4f || !arena.Contains(point))
            {
                return; // 대걸레가 손 닿는 거리 밖
            }

            if (_state != null && !_state.ServerTrySpendInk(PaintWeapons.MopWipeInk))
            {
                return;
            }

            _lastServerWipeTime = Time.time;
            if (TurfManager.Instance != null &&
                Physics.Raycast(point + Vector3.up * 0.8f, Vector3.down, out var hit, 1.6f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore) &&
                hit.collider.TryGetComponent<PaintableSurface>(out _))
            {
                ServerPaintSurface(hit.point, hit.normal, PaintWeapons.MopWipeRadius, 0f);
            }

            // 대걸레에 닿은 사람 (발이 가까우면), 같은 사람은 0.5초에 한 번
            foreach (var target in All)
            {
                if (!IsValidTarget(arena, target))
                {
                    continue;
                }

                var delta = target._player.Feet.position - point;
                if (Mathf.Abs(delta.y) > 1f || new Vector2(delta.x, delta.z).magnitude > PaintWeapons.MopWipeHitRange ||
                    (_meleeHitTimes.TryGetValue(target.OwnerClientId, out var last) && Time.time - last < MeleeTargetCooldown))
                {
                    continue;
                }

                var part = target._hitboxes.NearestPart(point + Vector3.up * 0.15f, out var closest, out _);
                if (part >= 0)
                {
                    _meleeHitTimes[target.OwnerClientId] = Time.time;
                    ServerApplyHit(target, part, closest, (point - closest).normalized, PaintWeapons.MopWipeDamage, 0f, 0, NoPellet);
                }
            }
        }

        // 경로를 따라 월드나 몸 판정(AvatarHitboxes)에 처음 닿는 곳. 쏜 사람 자기 몸은 건너뛴다.
        private bool Trace(Vector3 origin, Vector3 velocity, PaintWeaponSpec spec, out RaycastHit hit, out float flightTime, bool bounce = false)
        {
            flightTime = 0f;

            // 애니메이션이 옮긴 몸 판정을 물리 엔진에 반영 (한 프레임에 한 번)
            if (_physicsSyncedFrame != Time.frameCount)
            {
                _physicsSyncedFrame = Time.frameCount;
                Physics.SyncTransforms();
            }

            var elapsed = 0f;
            var remaining = spec.MaxFlight;
            for (var time = 0f; time < remaining;)
            {
                var step = Mathf.Min(PaintBallistics.StepTime, remaining - time);
                var from = PaintBallistics.PositionAt(origin, velocity, spec.Gravity, time);
                var to = PaintBallistics.PositionAt(origin, velocity, spec.Gravity, time + step);
                if (PaintBallistics.RaycastWorldOrBody(from, to, _hitboxes, out hit))
                {
                    var hitTime = time + step * Mathf.Clamp01(hit.distance / Mathf.Max(1e-5f, Vector3.Distance(from, to)));
                    if (bounce && !PaintBallistics.IsBody(hit.collider) && hit.normal.y < PaintWeapons.BombBounceWallMaxNormalY)
                    {
                        origin = hit.point + hit.normal * 0.05f;
                        velocity = Vector3.Reflect(PaintBallistics.VelocityAt(velocity, spec.Gravity, hitTime), hit.normal) * PaintWeapons.BombBounceDamping;
                        elapsed += hitTime;
                        remaining -= hitTime;
                        time = 0f;
                        bounce = false;
                        continue;
                    }
                    flightTime = elapsed + hitTime;
                    return true;
                }
                time += step;
            }

            hit = default;
            return false;
        }

        // ───────────── 표시 (클라이언트) ─────────────

        // 쏜 사람을 뺀 모든 기기: 공을 날린다 (쏜 사람은 이미 자기 기기에서 날렸다)
        [Rpc(SendTo.NotOwner)]
        private void ShotRpc(uint generation, Vector3 origin, Vector3 direction, ushort shotId, float charge, bool special)
        {
            if (generation != TurfManager.Generation) return;
            if (NetworkVisuals.Renders(this) && PaintArena.Instance != null)
            {
                _lastShotVisual = Time.time;
                _lastStreamShot = shotId;
                SpawnPellets(PaintArena.Instance, PaintWeapons.Get(Weapon, special), origin, direction, shotId, charge);
                if (Weapon == PaintWeaponType.Railgun) _recoilStart = Time.time;
                PaintSfx.Instance?.Play(Weapon == PaintWeaponType.Railgun ? PaintSfx.Clip.RailFire : PaintSfx.Clip.Fire, origin, 0.5f);
            }
        }

        // 모든 기기: 폭탄이 터지는 모습 (공이 도착하는 시간에)
        [Rpc(SendTo.Everyone)]
        private void BeamRpc(uint generation, Vector3 origin, Vector3 end, Vector3 normal, float charge, bool hitWorld, bool special)
        {
            if (generation != TurfManager.Generation) return;
            if (!NetworkVisuals.Renders(this) || PaintArena.Instance == null) return;
            PaintArena.Instance.ShowRailBeam(origin, end, ColorIndex, charge, special);
            var delay = Vector3.Distance(origin, end) / PaintWeapons.Get(PaintWeaponType.Railgun).Speed;
            if (hitWorld)
                PaintArena.Instance.ShowBurst(end, normal, ColorIndex, PaintWeapons.RailEndRadius(charge), delay);
            else
                PaintArena.Instance.ShowFizzle(end, ColorIndex, delay);
        }

        [Rpc(SendTo.Everyone)]
        private void BurstRpc(uint generation, Vector3 point, Vector3 normal, float delay, byte color)
        {
            if (generation != TurfManager.Generation) return;
            if (NetworkVisuals.Renders(this) && PaintArena.Instance != null)
            {
                PaintArena.Instance.ShowBurst(point, normal, color, PaintWeapons.BombRadius, delay);
            }
        }

        // 모든 기기: 맞은 플레이어 몸에 물감을 묻힌다 (공이 도착하는 시간에 맞춰)
        [Rpc(SendTo.Everyone)]
        private void HitRpc(uint generation, ulong targetObjectId, byte part, Vector3 localPoint, Vector3 localNormal, float flightTime, ushort shotId, byte pellet, byte damage, bool downed, byte color)
        {
            if (generation != TurfManager.Generation) return;
            var arena = PaintArena.Instance;
            if (!NetworkVisuals.Renders(this) || arena == null || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetObject))
            {
                return;
            }

            if (pellet != NoPellet)
            {
                arena.CutProjectile(OwnerClientId, shotId, pellet, flightTime);
            }

            var target = targetObject.GetComponent<PlayerPaintGun>();
            if (target == null || target._hitboxes == null)
            {
                return;
            }

            if (IsOwner || target.IsOwner)
            {
                StartCoroutine(HitFeedbackLater(target, color, part == HeadPart, flightTime));
            }

            // 내 아바타는 내 눈에 숨겨져 있고 카메라와 겹치므로, 나는 몸 대신 화면 물감으로 맞은 걸 안다.
            var partTransform = target._hitboxes.PartTransform(part);
            if (IsOwner && partTransform != null)
                arena.GetComponent<PaintDamageNumbers>()?.Show(targetObjectId, partTransform, localPoint, damage, downed, flightTime);
            if (partTransform != null && !target.IsOwner)
            {
                arena.AddAvatarSplat(target._hitboxes.transform, partTransform, localPoint, localNormal, color, flightTime);
            }

        }

        // 맞힘 소리·진동(쏜 사람), 화면 물감·아픔 소리·진동(맞은 사람)은 공이 도착할 때
        private IEnumerator HitFeedbackLater(PlayerPaintGun target, byte color, bool head, float delay)
        {
            var generation = TurfManager.Generation;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (generation != TurfManager.Generation) yield break;
            var arena = PaintArena.Instance;
            if (arena == null || target == null) yield break;

            if (IsOwner && _lastHitFeedbackFrame != Time.frameCount)
            {
                _lastHitFeedbackFrame = Time.frameCount;
                Vibrate(0.25f, 0.05f);
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.HitConfirm, 0.6f);
            }

            if (target.IsOwner)
            {
                var rig = FindAnyObjectByType<OVRCameraRig>();
                arena.ShowHitOverlay(rig != null ? rig.centerEyeAnchor : null, color, head);
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.Hurt, 0.7f);
                if (Locomotion.Local != null && !Locomotion.Local.IsDesktopMode)
                {
                    OVRInput.SetControllerVibration(0.3f, 0.6f, JobExperienceWorld.Player.ControlSettings.OffController);
                }
            }
        }

        // 무기 모양: 소유자는 이 기기의 오른손(데스크톱은 눈 오른쪽 아래), 다른 사람은 동기화된 오른손에 붙인다.
        private void UpdateGunVisual(PaintArena arena, bool inArena)
        {
            if (!inArena)
            {
                if (_gun != null && _gun.activeSelf)
                {
                    _gun.SetActive(false);
                }
                return;
            }

            if (_gun != null && _gunType != Weapon)
            {
                DestroyGun();
            }

            if (_gun == null)
            {
                BuildGun(arena);
            }

            if (!_gun.activeSelf)
            {
                _gun.SetActive(true);
            }
            if (Weapon == PaintWeaponType.Mop && SpecialActive)
            {
                var angle = (float)(NetworkManager.ServerTime.Time - (_state.SpecialEndTime - PaintWeapons.SpecialMopDuration)) * Mathf.PI * 3f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _gun.transform.SetPositionAndRotation(_player.Feet.position + Vector3.up * 0.6f,
                    Quaternion.LookRotation(radial));
                return;
            }

            Transform anchor;
            var localPosition = Vector3.zero;
            if (IsOwner && _rig != null)
            {
                var locomotion = Locomotion.Local;
                var desktop = locomotion != null && locomotion.IsDesktopMode;
                anchor = desktop ? _rig.centerEyeAnchor : JobExperienceWorld.Player.ControlSettings.MainHandAnchor(_rig);
                if (desktop)
                {
                    localPosition = NetworkPlayer.DesktopRightHand;
                }
            }
            else
            {
                anchor = _state != null && _state.LeftHanded ? _player.LeftHand : _player.RightHand;
            }

            if (anchor != null)
            {
                _gun.transform.SetPositionAndRotation(anchor.TransformPoint(localPosition), anchor.rotation);
            }

            if (_gunType == PaintWeaponType.Railgun)
            {
                var recoil = Mathf.Pow(1f - Mathf.Clamp01((Time.time - _recoilStart) / 0.4f), 2f);
                _gun.transform.position -= _gun.transform.forward * (0.15f * recoil);
                _gun.transform.Rotate(-30f * recoil, 0f, 0f, Space.Self);
            }
        }

        private void BuildGun(PaintArena arena)
        {
            var color = arena.BallMaterial(ColorIndex);
            var dark = arena.BallMaterial((ColorIndex + 4) % PaintPalette.Colors.Length);
            _gunType = Weapon;
            _gunColor = color;
            _gunDark = dark;
            _gun = _gunType == PaintWeaponType.Railgun
                ? PaintWeapons.BuildRailgun(color, dark, out _muzzle, out _extra, out _coils)
                : PaintWeapons.BuildModel(_gunType, color, dark, out _muzzle, out _extra);
            _gun.name = $"PaintWeapon_{OwnerClientId}_{_gunType}";
            if (_gunType == PaintWeaponType.Hose)
            {
                var go = new GameObject("Stream");
                go.transform.SetParent(_gun.transform, false);
                _stream = go.AddComponent<LineRenderer>();
                _stream.sharedMaterial = arena.StreamMaterial != null ? arena.StreamMaterial : color;
                _stream.useWorldSpace = true;
                _stream.alignment = LineAlignment.View;
                _stream.widthCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(0.3f, 0.055f), new Keyframe(1f, 0.075f));
                _stream.textureMode = LineTextureMode.Tile;
                _stream.textureScale = new Vector2(4f, 1f);
                var streamColor = PaintPalette.Colors[ColorIndex];
                _stream.startColor = streamColor;
                streamColor.a = 0.35f;
                _stream.endColor = streamColor;
                _stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _stream.receiveShadows = false;
                _stream.enabled = false;
            }
            if (_gunType == PaintWeaponType.Railgun)
            {
                _coilRenderers = new Renderer[_coils.Length][];
                for (var i = 0; i < _coils.Length; i++) _coilRenderers[i] = _coils[i].GetComponentsInChildren<Renderer>();
                _sparks = new Transform[6];
                for (var i = 0; i < _sparks.Length; i++)
                {
                    var spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(spark.GetComponent<Collider>());
                    spark.transform.SetParent(_extra, false);
                    spark.GetComponent<Renderer>().sharedMaterial = color;
                    spark.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _sparks[i] = spark.transform;
                    spark.SetActive(false);
                }
                var audioObject = new GameObject("RailChargeAudio");
                audioObject.transform.SetParent(_gun.transform, false);
                _chargeAudio = audioObject.AddComponent<AudioSource>();
                _chargeAudio.playOnAwake = false;
                _chargeAudio.spatialBlend = 1f;
                _chargeAudio.minDistance = 1f;
                _chargeAudio.maxDistance = 20f;
                _chargeAudio.rolloffMode = AudioRolloffMode.Linear;
                _chargeAudio.dopplerLevel = 0f;
            }

            if (_gunType == PaintWeaponType.Railgun)
            {
                // 조준선: 모으는 동안만 보인다
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(line.GetComponent<Collider>());
                line.GetComponent<Renderer>().sharedMaterial = color;
                line.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _aimLine = line.transform;
                _aimLine.SetParent(_gun.transform, false);
                line.SetActive(false);
            }
        }

        // 개틀링 총열 돌리기, 레일건 충전 구슬·조준선
        private void UpdateWeaponAnimation()
        {
            if (_gun == null || !_gun.activeSelf || _extra == null)
            {
                return;
            }

            if (_gunType == PaintWeaponType.Gatling)
            {
                var spinning = (IsOwner && _spin > 0f) || Time.time - _lastShotVisual < 0.2f;
                if (spinning)
                {
                    _extra.Rotate(0f, 0f, 900f * Time.deltaTime, Space.Self);
                }
            }
            else if (_gunType == PaintWeaponType.Railgun)
            {
                var charge = IsOwner ? _charge : _railCharge.Value / 20f;
                var pulse = charge >= 1f ? 1f + 0.15f * Mathf.Sin(Time.time * Mathf.PI * 24f) : 1f;
                var orbSize = charge > 0f ? (0.02f + 0.06f * charge) * pulse : 0.001f;
                _extra.localScale = Vector3.one * orbSize;
                var lit = SpecialActive ? 3 : Mathf.FloorToInt(charge * 3f + 0.0001f);
                if (IsOwner && lit > _litCoils) Vibrate(0.3f, 0.05f);
                _litCoils = lit;
                for (var i = 0; i < _coils.Length; i++)
                {
                    _coils[i].Rotate(0f, 0f, Mathf.Lerp(90f, 1080f, charge) * Time.deltaTime, Space.Self);
                    foreach (var renderer in _coilRenderers[i]) renderer.sharedMaterial = i < lit ? _gunColor : _gunDark;
                }
                foreach (var spark in _sparks)
                {
                    spark.gameObject.SetActive(charge >= 1f);
                    if (charge < 1f) continue;
                    spark.localPosition = Random.onUnitSphere * Random.Range(0.04f, 0.08f) / orbSize;
                    spark.localScale = Vector3.one * (0.03f / orbSize);
                }
                if (charge > 0f && PaintSfx.Instance != null)
                    PaintSfx.Instance.UpdateRailCharge(_chargeAudio, _muzzle.position, charge);
                else if (_chargeAudio != null) _chargeAudio.Stop();
                if (_aimLine != null)
                {
                    var show = IsOwner ? charge > 0f : charge >= 0.6f;
                    if (_aimLine.gameObject.activeSelf != show)
                    {
                        _aimLine.gameObject.SetActive(show);
                    }

                    if (show)
                    {
                        UpdateAimLine();
                    }
                }
            }
        }

        private void UpdateAimLine()
        {
            var origin = _muzzle.position;
            var direction = _muzzle.forward;
            var locomotion = Locomotion.Local;
            if (IsOwner && locomotion != null && locomotion.IsDesktopMode && _rig != null)
            {
                direction = DesktopAimDirection(origin);
            }

            var length = PaintWeapons.RailRange(IsOwner ? _charge : _railCharge.Value / 20f);
            if (PaintBallistics.RaycastWorldOrBody(origin, origin + direction * length, _hitboxes, out var hit))
            {
                length = hit.distance;
            }

            var thickness = 0.004f + 0.006f * _charge;
            _aimLine.SetPositionAndRotation(origin + direction * (length / 2f), Quaternion.LookRotation(direction));
            _aimLine.localScale = new Vector3(thickness, thickness, length);
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        // 데스크톱 조준 십자선 + 무기 안내
        private void OnGUI()
        {
            var locomotion = Locomotion.Local;
            if (!IsOwner || _gun == null || !_gun.activeSelf || locomotion == null || !locomotion.IsDesktopMode)
            {
                return;
            }

            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            UiOverlay.Label(new Rect(center.x - 10, center.y - 12, 20, 24), "+");
            if (Weapon == PaintWeaponType.Railgun && _charge > 0f)
            {
                UiOverlay.Label(new Rect(center.x - 30, center.y + 14, 120, 24), $"충전 {_charge * 100f:0}%");
            }

            if (IsCooling) UiOverlay.Label(new Rect(center.x - 30, center.y + 14, 120, 24), "식는 중");
            UiOverlay.Panel(new Rect(10, Screen.height - 114, 580, 32));
            UiOverlay.Label(new Rect(20, Screen.height - 110, 560, 24), $"무기: {Spec.Name} (숫자 1~6으로 바꾸기, C: 색) | {Spec.Controls}");
        }
#endif
    }
}
