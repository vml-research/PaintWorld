using System.Collections;
using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Player;
using UnityEngine;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 포털 (광장 입구 ↔ 물감총 경기장 방). 내 몸이 상자 안에 들어오면 화면을 잠깐 어둡게 하고 목적지로 순간이동한다.
    /// 이 기기에서만 계산한다 (이동은 소유자 권한이라 네트워크 추가 없음). 구역 렌더는 WorldZones가 위치로 따라 바꾼다.
    /// </summary>
    public class ZonePortal : MonoBehaviour
    {
        [Tooltip("이 오브젝트 기준 감지 상자 크기 (바닥 중심)")]
        [SerializeField] private Vector3 _size = new Vector3(1.6f, 3f, 3.4f);
        [Tooltip("도착 위치 (월드 좌표, 바닥 위)")]
        [SerializeField] private Vector3 _destination;
        [SerializeField] private float _destinationYaw;

        private const float FadeSeconds = 0.25f;
        private const float Cooldown = 1f;

        // 포털끼리 공유: 도착 직후 다시 들어가지 않게
        private static bool _traveling;
        private static float _blockedUntil;
        // 광장 → 다른 구역으로 갈 때의 광장 리스폰 지점. 광장으로 돌아오면 되돌린다 (포털 입구가 아니라 마지막 체크포인트로)
        private static Pose? _hubRespawn;
        private bool _mine; // 이 포털이 이동 중

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _traveling = false;
            _blockedUntil = 0f;
            _hubRespawn = null;
        }

        public Vector3 Destination => _destination;

        private void Update()
        {
            if (_traveling || Time.unscaledTime < _blockedUntil)
            {
                return;
            }

            var player = PlayerLocomotion.Local;
            if (player == null || !Contains(player.transform.position))
            {
                return;
            }

            var state = NetworkPlayer.Local != null ? NetworkPlayer.Local.GetComponent<PaintPlayerState>() : null;
            if (state != null && state.IsDown)
            {
                return;
            }

            StartCoroutine(Travel(player));
        }

        private IEnumerator Travel(PlayerLocomotion player)
        {
            _traveling = true;
            _mine = true;
            var zones = WorldZones.Instance;
            if (zones != null)
            {
                yield return zones.FadeTo(1f, FadeSeconds);
            }

            if (player != null)
            {
                var rotation = Quaternion.Euler(0f, _destinationYaw, 0f);
                var toHub = zones == null || zones.ZoneAt(_destination) == 0;
                if (!toHub && player.HasRespawnPose && (zones == null || zones.ZoneAt(player.transform.position) == 0))
                {
                    _hubRespawn = player.RespawnPose;
                }

                player.TeleportTo(_destination, rotation);
                if (toHub && _hubRespawn.HasValue)
                {
                    player.SetRespawnPoint(_hubRespawn.Value.position, _hubRespawn.Value.rotation);
                    _hubRespawn = null;
                }
                else
                {
                    player.SetRespawnPoint(_destination, rotation); // 떨어지면 이 구역으로 돌아온다
                }
                Debug.Log($"[ZonePortal] {name} → {_destination}");
            }

            if (zones != null)
            {
                zones.Refresh();
                yield return null;
                yield return zones.FadeTo(0f, FadeSeconds);
            }

            _blockedUntil = Time.unscaledTime + Cooldown;
            _traveling = false;
            _mine = false;
        }

        private void OnDisable()
        {
            // 이동 중에 꺼지면 다른 포털이 막히지 않게
            if (_mine)
            {
                _mine = false;
                _traveling = false;
                var zones = WorldZones.Instance;
                if (zones != null && zones.isActiveAndEnabled)
                {
                    zones.StartCoroutine(zones.FadeTo(0f, FadeSeconds));
                }
            }
        }

        private bool Contains(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            return Mathf.Abs(local.x) <= _size.x / 2f && local.y >= -0.5f && local.y <= _size.y && Mathf.Abs(local.z) <= _size.z / 2f;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.magenta;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, _size.y / 2f, 0f), _size);
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawLine(transform.position, _destination);
        }
    }
}
