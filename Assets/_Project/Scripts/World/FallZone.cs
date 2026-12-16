using JobExperienceWorld.Player;
using UnityEngine;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 안전망: 이 상자 영역(구덩이, 다리 아래 바닥 등)에 이 기기의 플레이어가 들어오면 마지막 체크포인트로 돌려보낸다.
    /// </summary>
    public class FallZone : MonoBehaviour
    {
        [Tooltip("이 오브젝트 기준 감지 상자 크기 (중심)")]
        [SerializeField] private Vector3 _size = new Vector3(10f, 2f, 10f);

        public System.Action OnFall { get; set; }

        public Vector3 Size
        {
            get => _size;
            set => _size = value;
        }

        private void Update()
        {
            var player = PlayerLocomotion.Local;
            if (player == null || player.DebugFly)
            {
                return;
            }

            var local = transform.InverseTransformPoint(player.transform.position);
            if (Mathf.Abs(local.x) <= _size.x / 2f && Mathf.Abs(local.y) <= _size.y / 2f && Mathf.Abs(local.z) <= _size.z / 2f)
            {
                if (OnFall != null) OnFall();
                else player.Respawn();
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, _size);
        }
    }
}
