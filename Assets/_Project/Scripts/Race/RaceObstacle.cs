using System.Collections;
using JobExperienceWorld.Player;
using JobExperienceWorld.World;
using UnityEngine;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 장애물 레이스의 움직이는 장애물 (지시서 024). NetworkObject 없이 서버 시간 + 고정 위상으로 모양을 계산해 모든 기기가 같다.
    ///   Spin  = 축으로 계속 돈다 (도는 막대)
    ///   Swing = 축으로 ±Amount°를 오간다 (망치)
    ///   Door  = 주기 안 [OpenFrom, OpenTo) 동안 Amount m 내려가 열린다
    ///   Tile  = [OpenFrom, OpenTo) 동안 사라진다 (그 전 WarnSeconds 동안 떨림)
    ///   Roll  = 주기 앞 OpenTo초 동안 Axis 방향으로 −Amount → +Amount m 굴러간다 (반지름 OpenFrom m), 나머지는 숨음 (술통, 지시서 052c)
    ///   Patrol = Axis 방향 ±Amount m를 부드럽게 오가며 가는 쪽을 보고 콩콩 뛴다 (닭, 지시서 052c)
    /// Hits면 이 기기의 내 몸(CharacterController)과 겹칠 때 맞은 것으로 본다:
    /// 데스크톱은 장애물이 움직이는 쪽으로 밀린다. VR은 시점을 밀지 않는다(멀미): 막대·망치는 잠깐 멈춤 + 비네트 깜빡임 + 진동·소리
    /// (지시서 052a), 문은 몸 안으로 올라올 수 있어 예전처럼 페이드 → 마지막 체크포인트.
    /// 맞으면 RaceParty에 알려 다른 기기에서 내 아바타가 날아갔다 돌아온다.
    /// </summary>
    [DefaultExecutionOrder(-100)] // 플레이어 이동보다 먼저 움직여 이번 프레임 충돌에 반영한다
    public class RaceObstacle : MonoBehaviour
    {
        public enum Motion { Spin, Swing, Door, Tile, Roll, Patrol }

        private const float DoorEase = 0.3f, WarnSeconds = 0.6f, PushSpeed = 4f, PushTime = 0.35f, HitCooldown = 1f, FadeSeconds = 0.25f;
        private const float StunHold = 0.6f, StunRecover = 0.6f, BuzzSeconds = 0.25f;
        private const float HopHeight = 0.06f, HopsPerSecond = 3f;

        [SerializeField] private Motion _motion;
        [SerializeField] private Vector3 _axis = Vector3.up;
        [SerializeField] private float _period = 6f;
        [Tooltip("주기 안 시작 위치 (초)")]
        [SerializeField] private float _phase;
        [Tooltip("Swing: 최대 각도(°), Door: 내려가는 높이(m), Roll·Patrol: 반 거리(m)")]
        [SerializeField] private float _amount = 60f;
        [Tooltip("Door·Tile: 주기 안 열림(사라짐) 구간 (초). Roll: OpenFrom = 반지름(m), OpenTo = 굴러가는 시간(초)")]
        [SerializeField] private float _openFrom, _openTo = 2f;
        [SerializeField] private bool _hits = true;

        private static float _nextHit;
        private static bool _returning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _nextHit = 0f;
            _returning = false;
        }

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Matrix4x4 _previous;
        private float _previousTime;
        private Collider[] _colliders;
        private Renderer[] _renderers;
        private bool _hidden;

        public void Configure(Motion motion, Vector3 axis, float period, float phase, float amount, float openFrom, float openTo, bool hits)
        {
            _motion = motion;
            _axis = axis;
            _period = period;
            _phase = phase;
            _amount = amount;
            _openFrom = openFrom;
            _openTo = openTo;
            _hits = hits;
        }

        private void Awake()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
            _colliders = GetComponentsInChildren<Collider>();
            _renderers = GetComponentsInChildren<Renderer>();
            _previous = transform.localToWorldMatrix;
        }

        private void Update()
        {
            _previous = transform.localToWorldMatrix;
            _previousTime = Time.deltaTime;
            Apply((float)((MovingPlatform.SharedTime() + _phase) % _period));
            Physics.SyncTransforms();

            if (_hits && !_hidden)
            {
                CheckHit();
            }
        }

        private void Apply(float t)
        {
            switch (_motion)
            {
                case Motion.Spin:
                    transform.localRotation = _baseRotation * Quaternion.AngleAxis(360f * t / _period, _axis);
                    break;
                case Motion.Swing:
                    transform.localRotation = _baseRotation * Quaternion.AngleAxis(_amount * Mathf.Sin(2f * Mathf.PI * t / _period), _axis);
                    break;
                case Motion.Door:
                    var open = t >= _openFrom && t < _openTo ? Mathf.Clamp01(Mathf.Min(t - _openFrom, _openTo - t) / DoorEase) : 0f;
                    transform.localPosition = _basePosition + Vector3.down * (_amount * Mathf.SmoothStep(0f, 1f, open));
                    break;
                case Motion.Tile:
                    SetHidden(t >= _openFrom && t < _openTo);
                    var untilHidden = Mathf.Repeat(_openFrom - t, _period);
                    var warn = !_hidden && untilHidden > 0f && untilHidden <= WarnSeconds;
                    transform.localPosition = _basePosition + (warn ? new Vector3(0f, -0.05f, 0.04f * Mathf.Sin(t * 60f)) : Vector3.zero);
                    break;
                case Motion.Roll:
                {
                    var rolling = t < _openTo;
                    SetHidden(!rolling);
                    var distance = (rolling ? t / _openTo : 1f) * 2f * _amount;
                    var direction = _axis.normalized;
                    transform.localPosition = _basePosition + direction * (distance - _amount);
                    // 구르는 축 = 위 × 가는 방향, 굴러간 거리 / 반지름만큼 돈다
                    var spinAxis = Vector3.Cross(Vector3.up, direction);
                    transform.localRotation = Quaternion.AngleAxis(distance / Mathf.Max(0.05f, _openFrom) * Mathf.Rad2Deg, spinAxis) * _baseRotation;
                    break;
                }
                case Motion.Patrol:
                {
                    var direction = _axis.normalized;
                    var angle = 2f * Mathf.PI * t / _period;
                    transform.localPosition = _basePosition + direction * (_amount * Mathf.Sin(angle)) +
                                              Vector3.up * (HopHeight * Mathf.Abs(Mathf.Sin(t * HopsPerSecond * Mathf.PI)));
                    var heading = Mathf.Cos(angle) >= 0f ? direction : -direction; // sin의 미분 부호 = 가는 쪽
                    transform.localRotation = Quaternion.LookRotation(heading, Vector3.up) * _baseRotation;
                    break;
                }
            }
        }

        private void SetHidden(bool hidden)
        {
            if (hidden == _hidden)
            {
                return;
            }

            _hidden = hidden;
            foreach (var c in _colliders) c.enabled = !hidden;
            foreach (var r in _renderers) r.enabled = !hidden;
        }

        // 이 장애물 표면 한 점이 이번 프레임에 움직인 속도
        private Vector3 PointVelocity(Vector3 point)
        {
            if (_previousTime <= 0f)
            {
                return Vector3.zero;
            }

            var before = _previous.MultiplyPoint3x4(transform.worldToLocalMatrix.MultiplyPoint3x4(point));
            return (point - before) / _previousTime;
        }

        private void CheckHit()
        {
            var player = PlayerLocomotion.Local;
            if (player == null || player.DebugFly || _returning || Time.time < _nextHit ||
                !player.TryGetComponent<CharacterController>(out var body) || !body.enabled)
            {
                return;
            }

            var bounds = body.bounds;
            bounds.Expand(0.1f);
            foreach (var c in _colliders)
            {
                if (!c.enabled || !c.bounds.Intersects(bounds) ||
                    !Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                        c, c.transform.position, c.transform.rotation, out var direction, out _))
                {
                    continue;
                }

                Hit(player, PointVelocity(c.ClosestPoint(bounds.center)), direction);
                return;
            }
        }

        private void Hit(PlayerLocomotion player, Vector3 velocity, Vector3 away)
        {
            _nextHit = Time.time + HitCooldown;
            var push = new Vector3(velocity.x, 0f, velocity.z);
            if (push.sqrMagnitude < 0.25f) push = new Vector3(away.x, 0f, away.z); // 멈춘 문 등: 겹친 반대쪽으로
            push = push.sqrMagnitude > 0.0001f ? push.normalized : Vector3.zero;
            RaceParty.Instance?.ReportHit(push);

            if (player.IsDesktopMode)
            {
                player.Push(push * PushSpeed * PushTime, PushTime);
                return;
            }

            if (_motion == Motion.Door)
            {
                StartCoroutine(ReturnToCheckpoint(player));
                return;
            }

            player.Stun(StunHold, StunRecover);
            JobExperienceWorld.Paint.PaintSfx.Instance?.Play2D(JobExperienceWorld.Paint.PaintSfx.Clip.Hurt, 0.7f);
            StartCoroutine(Buzz());
        }

        private static IEnumerator Buzz()
        {
            OVRInput.SetControllerVibration(0.5f, 0.8f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0.5f, 0.8f, OVRInput.Controller.RTouch);
            yield return new WaitForSeconds(BuzzSeconds);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        }

        private static IEnumerator ReturnToCheckpoint(PlayerLocomotion player)
        {
            _returning = true;
            var zones = WorldZones.Instance;
            if (zones != null) yield return zones.FadeTo(1f, FadeSeconds);
            if (player != null) player.Respawn();
            if (zones != null) yield return zones.FadeTo(0f, FadeSeconds);
            _returning = false;
        }

        private void OnDisable()
        {
            if (_returning)
            {
                _returning = false;
                var zones = WorldZones.Instance;
                if (zones != null && zones.isActiveAndEnabled) zones.StartCoroutine(zones.FadeTo(0f, FadeSeconds));
            }
        }
    }
}
