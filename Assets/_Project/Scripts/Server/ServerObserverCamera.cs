using JobExperienceWorld.DebugTools;
using JobExperienceWorld.Network;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 서버 관제 화면의 관찰 카메라 (MainCamera 태그 → WorldZones·CharacterGallery가 이 위치로 구역·거리를 정한다).
    /// 자유 비행: 마우스 오른쪽 드래그 시선, WASD 이동, Q/E 아래/위, Shift ×3, 휠 속도. 패널 위 마우스는 무시.
    /// 따라가기: Follow(player). 바로가기: 1~8 = DebugTeleports.All 자리, 0 = 광장 위.
    /// 자동 관전(지시서 018, SpectatorDirector가 부름): Broadcast(player) = 그 사람 등 뒤에서 벽을 피해 따라가기, Orbit(center) = 전경 돌기.
    /// 사람이 직접 움직이면(드래그·WASD·Q/E·숫자 키) 자동을 끝내고 ManualInput을 알린다.
    /// </summary>
    public class ServerObserverCamera : MonoBehaviour
    {
        private const float LookSpeed = 0.15f, FastMultiplier = 3f, MinSpeed = 2f, MaxSpeed = 60f;
        private const float FollowBack = 4f, FollowUp = 2.5f, FollowSmooth = 0.25f;
        // 바로가기 = 그 자리 눈높이 조금 위 (디버그 순간이동과 같은 곳이라 벽에 묻히지 않음)
        private const float PresetBack = 0f, PresetUp = 2.2f;
        // 자동 관전 방송 카메라: 등 뒤 4 m·위 2.5 m에서 가슴(발 + 1.2 m)을 본다
        private const float BroadcastBack = 4f, BroadcastUp = 2.5f, ChestHeight = 1.2f, BroadcastYawSmooth = 1f, WallRadius = 0.3f;
        // 전경 돌기: 반지름 25 m, 높이 14 m, 한 바퀴 90초
        private const float OrbitRadius = 25f, OrbitHeight = 14f, OrbitSeconds = 90f;

        private float _speed = 10f;
        private float _yaw, _pitch;
        private Vector3 _followVelocity;
        private bool _broadcast, _orbiting, _snap;
        private float _broadcastYaw, _broadcastYawVelocity, _orbitAngle;
        private Vector3 _orbitCenter;
        private int _wallMask;

        /// <summary>마우스가 이 영역(화면 좌표, 위가 0) 안이면 카메라를 움직이지 않는다 (ServerConsole이 패널 Rect를 넣음).</summary>
        public Rect BlockedArea { get; set; }
        /// <summary>패널에서 글자를 입력 중이면 키 이동을 막는다.</summary>
        public bool KeyboardBlocked { get; set; }
        public NetworkPlayer Target { get; private set; }
        /// <summary>사람이 카메라를 직접 움직였다 (자동 관전을 끈다).</summary>
        public event System.Action ManualInput;

        public static ServerObserverCamera Create()
        {
            var go = new GameObject("ServerObserverCamera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.stereoTargetEye = StereoTargetEyeMask.None; // XR이 켜져 있어도 일반 Game 뷰에 그린다
            camera.depth = 10f;
            camera.farClipPlane = 1500f;
            go.AddComponent<AudioListener>(); // 서버 화면에서도 효과음 (없으면 경고 스팸)
            var observer = go.AddComponent<ServerObserverCamera>();
            observer.GoToOverview();
            return observer;
        }

        public void Follow(NetworkPlayer player)
        {
            StopAuto();
            Target = player;
        }

        /// <summary>자동 관전: 사람이 바뀌면 끊어서 바로 옮기고, 같은 사람은 부드럽게 따라간다.</summary>
        public void Broadcast(NetworkPlayer player)
        {
            _orbiting = false;
            if (Target != player || !_broadcast)
            {
                _snap = true;
                _broadcastYaw = HeadYaw(player);
                _broadcastYawVelocity = 0f;
            }

            _broadcast = true;
            Target = player;
        }

        /// <summary>자동 관전 대상이 없을 때: center 둘레를 천천히 돈다.</summary>
        public void Orbit(Vector3 center)
        {
            _broadcast = false;
            Target = null;
            if (!_orbiting || (_orbitCenter - center).sqrMagnitude > 1f)
            {
                _orbitCenter = center;
                _orbitAngle = 0f;
            }

            _orbiting = true;
        }

        /// <summary>광장 스폰 지점들의 가운데.</summary>
        public static Vector3 PlazaCenter()
        {
            var spawnPoints = FindAnyObjectByType<SpawnPoints>();
            var center = Vector3.zero;
            if (spawnPoints != null && spawnPoints.transform.childCount > 0)
            {
                foreach (Transform point in spawnPoints.transform)
                {
                    center += point.position;
                }

                center /= spawnPoints.transform.childCount;
            }

            return center;
        }

        private void StopAuto()
        {
            _broadcast = false;
            _orbiting = false;
        }

        // 사람 손으로 움직였다: 자동을 끝내고 알린다
        private void OnManual()
        {
            var wasAuto = _broadcast || _orbiting;
            StopAuto();
            if (wasAuto)
            {
                ManualInput?.Invoke();
            }
        }

        private static float HeadYaw(NetworkPlayer player)
        {
            var head = player != null ? player.Head : null;
            if (head == null)
            {
                return 0f;
            }

            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            return forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward).eulerAngles.y : 0f;
        }

        /// <summary>광장 남쪽 위에서 내려다보기.</summary>
        public void GoToOverview()
        {
            StopAuto();
            Target = null;
            var center = PlazaCenter();
            SetPose(center + new Vector3(0f, 18f, -22f), 0f, 35f);
        }

        public void GoToPreset(int index)
        {
            if (index < 0 || index >= DebugTeleports.All.Length)
            {
                return;
            }

            StopAuto();
            Target = null;
            var destination = DebugTeleports.All[index];
            var rotation = Quaternion.Euler(0f, destination.Yaw, 0f);
            SetPose(destination.Position + Vector3.up * PresetUp - rotation * Vector3.forward * PresetBack, destination.Yaw, 10f);
        }

        private void SetPose(Vector3 position, float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = pitch;
            transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            _followVelocity = Vector3.zero;
        }

        private void LateUpdate()
        {
            var mouse = Mouse.current;
            var overPanel = false;
            if (mouse != null)
            {
                var position = mouse.position.ReadValue();
                overPanel = BlockedArea.Contains(new Vector2(position.x, Screen.height - position.y));
                if (mouse.rightButton.isPressed && !overPanel)
                {
                    if (_broadcast || _orbiting)
                    {
                        // 방송 카메라가 보던 방향에서 이어서 돌린다
                        var euler = transform.rotation.eulerAngles;
                        _yaw = euler.y;
                        _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                        OnManual();
                    }

                    var delta = mouse.delta.ReadValue();
                    _yaw += delta.x * LookSpeed;
                    _pitch = Mathf.Clamp(_pitch - delta.y * LookSpeed, -89f, 89f);
                }

                var scroll = mouse.scroll.ReadValue().y;
                if (!overPanel && Mathf.Abs(scroll) > 0.01f)
                {
                    _speed = Mathf.Clamp(_speed * (scroll > 0f ? 1.15f : 1f / 1.15f), MinSpeed, MaxSpeed);
                }
            }

            HandleKeys(Keyboard.current);
            if (_wallMask == 0)
            {
                // 몸 판정(PaintHitbox)은 레이에 걸리므로 뺀다
                _wallMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("PaintHitbox", "Ignore Raycast");
            }

            if (_orbiting)
            {
                UpdateOrbit();
                return;
            }

            if (_broadcast)
            {
                if (Target != null && Target.IsSpawned && Target.Feet != null)
                {
                    UpdateBroadcast();
                    return;
                }

                _broadcast = false; // 대상이 사라졌다: 감독이 다음 사람을 고를 때까지 그 자리
                Target = null;
                return;
            }

            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            if (Target != null && (!Target.IsSpawned || Target.Feet == null))
            {
                Target = null;
            }

            if (Target != null)
            {
                var feet = Target.Feet.position;
                var back = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * FollowBack;
                var goal = feet + Vector3.up * FollowUp - back;
                // 포털로 560 m 순간이동하면 보간 없이 바로 따라간다
                transform.position = (goal - transform.position).sqrMagnitude > 50f * 50f
                    ? goal
                    : Vector3.SmoothDamp(transform.position, goal, ref _followVelocity, FollowSmooth, Mathf.Infinity, Time.unscaledDeltaTime);
            }
        }

        private void UpdateBroadcast()
        {
            var dt = Time.unscaledDeltaTime;
            var chest = Target.Feet.position + Vector3.up * ChestHeight;
            _broadcastYaw = _snap ? HeadYaw(Target) : Mathf.SmoothDampAngle(_broadcastYaw, HeadYaw(Target), ref _broadcastYawVelocity, BroadcastYawSmooth, Mathf.Infinity, dt);
            var back = Quaternion.Euler(0f, _broadcastYaw, 0f) * Vector3.forward;
            var goal = Target.Feet.position + Vector3.up * BroadcastUp - back * BroadcastBack;

            // 벽에 막히면 그 앞까지 당긴다
            var toGoal = goal - chest;
            var distance = toGoal.magnitude;
            if (distance > 0.01f && Physics.SphereCast(chest, WallRadius, toGoal / distance, out var hit, distance, _wallMask, QueryTriggerInteraction.Ignore))
            {
                goal = chest + toGoal / distance * Mathf.Max(0.5f, hit.distance);
            }

            transform.position = _snap ? goal : Vector3.SmoothDamp(transform.position, goal, ref _followVelocity, FollowSmooth, Mathf.Infinity, dt);
            if (_snap)
            {
                _followVelocity = Vector3.zero;
                _snap = false;
            }

            var look = chest - transform.position;
            if (look.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(look);
            }
        }

        private void UpdateOrbit()
        {
            _orbitAngle += 360f / OrbitSeconds * Time.unscaledDeltaTime;
            var offset = Quaternion.Euler(0f, _orbitAngle, 0f) * new Vector3(0f, OrbitHeight, -OrbitRadius);
            transform.position = _orbitCenter + offset;
            transform.rotation = Quaternion.LookRotation(_orbitCenter - transform.position);
        }

        private void HandleKeys(Keyboard keyboard)
        {
            if (KeyboardBlocked || keyboard == null)
            {
                return;
            }

            for (var i = 0; i < DebugTeleports.All.Length && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    OnManual();
                    GoToPreset(i);
                }
            }

            if (keyboard.digit0Key.wasPressedThisFrame)
            {
                OnManual();
                GoToOverview();
            }

            var move = new Vector3(Axis(keyboard.dKey, keyboard.aKey), Axis(keyboard.eKey, keyboard.qKey), Axis(keyboard.wKey, keyboard.sKey));
            if (move == Vector3.zero)
            {
                return;
            }

            if (_broadcast || _orbiting)
            {
                var euler = transform.rotation.eulerAngles;
                _yaw = euler.y;
                _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                OnManual();
            }

            Target = null; // 움직이면 따라가기 끝
            var speed = _speed * (keyboard.shiftKey.isPressed ? FastMultiplier : 1f);
            transform.position += Quaternion.Euler(_pitch, _yaw, 0f) * new Vector3(move.x, 0f, move.z) * (speed * Time.unscaledDeltaTime)
                                  + Vector3.up * (move.y * speed * Time.unscaledDeltaTime);
        }

        private static float Axis(UnityEngine.InputSystem.Controls.KeyControl positive, UnityEngine.InputSystem.Controls.KeyControl negative) =>
            (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);
    }
}
