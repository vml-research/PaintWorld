using UnityEngine;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 자식 Transform들을 스폰 위치로 사용한다. clientId 기준으로 순환 배정.
    /// </summary>
    public class SpawnPoints : MonoBehaviour
    {
        public Transform GetPoint(ulong clientId)
        {
            var count = transform.childCount;
            if (count == 0)
            {
                return null;
            }

            return transform.GetChild((int)(clientId % (ulong)count));
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            foreach (Transform child in transform)
            {
                Gizmos.DrawWireSphere(child.position + Vector3.up * 0.05f, 0.25f);
                Gizmos.DrawRay(child.position + Vector3.up * 0.05f, child.forward * 0.5f);
            }
        }
    }
}
