using JobExperienceWorld.Player;
using UnityEngine;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 진흙 길 (지시서 052c, 이 기기만): 내 발이 이 상자 안이면 걷기 속도를 줄인다.
    /// 레이스 코스의 꺼지는 발판 옆 우회길 — 떨어질 걱정은 없지만 느리다 (빠르지만 위험한 발판과 고르는 재미).
    /// 카메라를 움직이지 않고 내 입력 속도만 줄이므로 VR 멀미 걱정이 없다.
    /// </summary>
    public class RaceMud : MonoBehaviour
    {
        [Tooltip("이 오브젝트 기준 감지 상자 크기 (중심, 발 높이 포함)")]
        [SerializeField] private Vector3 _size = new Vector3(14f, 2f, 3f);
        [SerializeField, Range(0.1f, 1f)] private float _speedScale = 0.5f;

        private PlayerLocomotion _slowed;

        public void Configure(Vector3 size, float speedScale)
        {
            _size = size;
            _speedScale = speedScale;
        }

        private void Update()
        {
            var player = PlayerLocomotion.Local;
            var inside = player != null && !player.DebugFly && Contains(player.transform.position);
            if (inside && _slowed != player)
            {
                Release();
                _slowed = player;
            }

            if (inside) player.SurfaceSpeedScale = _speedScale;
            else Release();
        }

        private bool Contains(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            return Mathf.Abs(local.x) <= _size.x / 2f && Mathf.Abs(local.y) <= _size.y / 2f && Mathf.Abs(local.z) <= _size.z / 2f;
        }

        private void Release()
        {
            if (_slowed != null) _slowed.SurfaceSpeedScale = 1f;
            _slowed = null;
        }

        private void OnDisable() => Release();

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.55f, 0.35f, 0.15f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, _size);
        }
    }
}
