using JobExperienceWorld.Player;
using UnityEngine;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 점프대: 이 기기의 플레이어가 패드 위에 서면 _target(착지 지점)까지 포물선으로 날려 보낸다.
    /// _target이 없으면 트램폴린: 선 자리에서 곧게 튀어 오르고, 공중에서 스틱으로 움직여 패드 밖에 내려서면 멈춘다.
    /// 스틱을 놓고 있으면 정확히 _target에 떨어지도록 속도를 계산한다 (플레이어 중력 기준).
    /// 플레이어 이동은 각 기기가 맡으므로 네트워크를 거치지 않는다 (다른 사람에게는 머리 동기화로 날아가는 모습이 보인다).
    /// </summary>
    public class JumpPad : MonoBehaviour
    {
        [Tooltip("이 오브젝트 기준 감지 영역 (x, z 크기)")]
        [SerializeField] private Vector2 _size = new Vector2(2f, 2f);
        [SerializeField] private Transform _target;
        [Tooltip("출발·도착 중 높은 쪽보다 이만큼 더 올라간다 (m)")]
        [SerializeField] private float _arcHeight = 3f;
        [Tooltip("튕길 때 눌렸다 펴지는 표시 (선택)")]
        [SerializeField] private Transform _visual;

        private const float Cooldown = 0.6f;
        private const float PulseDuration = 0.35f;

        private float _lastLaunchTime = -10f;
        private Vector3 _visualScale;

        private void Awake()
        {
            if (_visual != null)
            {
                _visualScale = _visual.localScale;
            }
        }

        private void Update()
        {
            AnimatePulse();

            var player = PlayerLocomotion.Local;
            if (player == null || Time.time - _lastLaunchTime < Cooldown || !player.IsGrounded)
            {
                return;
            }

            var local = transform.InverseTransformPoint(player.transform.position);
            if (Mathf.Abs(local.x) > _size.x / 2f || Mathf.Abs(local.z) > _size.y / 2f || local.y < -0.3f || local.y > 0.5f)
            {
                return;
            }

            _lastLaunchTime = Time.time;
            var from = player.transform.position;
            player.Launch(LaunchVelocity(from, _target != null ? _target.position : from, -player.Gravity));
        }

        private Vector3 LaunchVelocity(Vector3 from, Vector3 to, float gravity)
        {
            var apex = Mathf.Max(from.y, to.y) + _arcHeight;
            var up = Mathf.Sqrt(2f * gravity * (apex - from.y));
            var flightTime = up / gravity + Mathf.Sqrt(2f * (apex - to.y) / gravity);
            var horizontal = new Vector3(to.x - from.x, 0f, to.z - from.z) / flightTime;
            return horizontal + Vector3.up * up;
        }

        private void AnimatePulse()
        {
            if (_visual == null)
            {
                return;
            }

            var t = (Time.time - _lastLaunchTime) / PulseDuration;
            var squash = t < 1f ? 1f + Mathf.Sin(t * Mathf.PI) * 0.6f : 1f;
            _visual.localScale = new Vector3(_visualScale.x, _visualScale.y * squash, _visualScale.z);
        }

        private void OnDrawGizmos()
        {
            // 스틱을 놓았을 때의 비행 경로 (중력은 PlayerLocomotion 기본값)
            const float gravity = 15f;
            var from = transform.position;
            var target = _target != null ? _target.position : from;
            var velocity = LaunchVelocity(from, target, gravity);
            var flightTime = velocity.y / gravity + Mathf.Sqrt(2f * (Mathf.Max(from.y, target.y) + _arcHeight - target.y) / gravity);
            Gizmos.color = Color.magenta;
            var previous = from;
            for (var i = 1; i <= 20; i++)
            {
                var t = flightTime * i / 20f;
                var point = from + velocity * t + 0.5f * gravity * t * t * Vector3.down;
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
        }
    }
}
