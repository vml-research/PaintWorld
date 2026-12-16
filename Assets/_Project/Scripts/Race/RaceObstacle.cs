using System.Collections;
using JobExperienceWorld.Player;
using UnityEngine;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 미로의 셔터·형광등·타일. 모든 기기에서 서버 시간과 지도 시드의 위상으로 움직인다.
    /// 셔터는 진입 쪽으로 복귀, 형광등은 데스크톱 밀기 / VR 잠깐 멈춤.
    /// </summary>
    public class RaceObstacle : MonoBehaviour
    {
        public enum Motion { Spin, Swing, Door, Tile, Roll, Patrol }

        private const float DoorEase = 0.3f, WarnSeconds = 0.6f, PushSpeed = 4f, PushTime = 0.35f, HitCooldown = 1f;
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

        public System.Action OnDoorHit { get; set; }
        private static float _nextHit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _nextHit = 0f;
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

        internal void Move(double time)
        {
            _previous = transform.localToWorldMatrix;
            _previousTime = Time.deltaTime;
            Apply((float)((time + _phase) % _period));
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

        internal void CheckHit()
        {
            if (!_hits || _hidden) return;
            var player = PlayerLocomotion.Local;
            if (player == null || player.DebugFly || Time.time < _nextHit ||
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
            if (_motion == Motion.Door && OnDoorHit != null)
            {
                OnDoorHit();
                return;
            }
            var push = new Vector3(velocity.x, 0f, velocity.z);
            if (push.sqrMagnitude < 0.25f) push = new Vector3(away.x, 0f, away.z); // 멈춘 문 등: 겹친 반대쪽으로
            push = push.sqrMagnitude > 0.0001f ? push.normalized : Vector3.zero;

            if (player.IsDesktopMode)
            {
                player.Push(push * PushSpeed * PushTime, PushTime);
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

    }
}
