using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 자동으로 오가는 발판 (엘리베이터). 시작 위치에서 기다림 → 끝 위치로 이동 → 기다림 → 돌아옴을 반복한다.
    /// 위치는 서버 시간(NetworkManager.ServerTime)으로 계산하므로 NetworkObject 없이도 모든 기기에서 같은 곳에 있다.
    /// 접속 전에는 이 기기의 시간으로 움직이고, 접속하면 서버 시간에 맞춰 한 번 순간이동한다.
    /// 위에 선 플레이어는 PlayerLocomotion이 FrameDelta만큼 함께 옮긴다.
    /// </summary>
    [DefaultExecutionOrder(-100)] // 플레이어 이동보다 먼저 움직여야 이번 프레임 이동량을 태울 수 있다
    public class MovingPlatform : MonoBehaviour
    {
        [Tooltip("시작 위치 기준 끝 위치 (m)")]
        [SerializeField] private Vector3 _travel = new Vector3(0f, 6f, 0f);
        [SerializeField] private float _waitTime = 4f;
        [SerializeField] private float _travelTime = 4f;
        [Tooltip("발판이 시작 위치에 멈춰 있을 때만 열리는(꺼지는) 문")]
        [SerializeField] private GameObject[] _gatesAtStart;
        [Tooltip("발판이 끝 위치에 멈춰 있을 때만 열리는(꺼지는) 문")]
        [SerializeField] private GameObject[] _gatesAtEnd;
        [Tooltip("남은 시간 안내 (선택)")]
        [SerializeField] private Text[] _statusTexts;

        private Vector3 _start;
        private Vector3 _lastPosition;
        private int _lastStatusKey = int.MinValue;

        /// <summary>이번 프레임에 움직인 양 (위에 선 플레이어를 함께 옮길 때 쓴다).</summary>
        public Vector3 FrameDelta { get; private set; }

        /// <summary>지금 이동 중인지 (멀미 방지 비네트용).</summary>
        public bool IsMoving { get; private set; }

        private float Cycle => 2f * (_waitTime + _travelTime);

        private void Awake()
        {
            _start = transform.position;
            _lastPosition = _start;
        }

        private void Update()
        {
            var t = (float)(SharedTime() % Cycle);
            var (progress, atStart, atEnd, remaining) = Evaluate(t);

            transform.position = _start + _travel * progress;
            FrameDelta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            IsMoving = !atStart && !atEnd;
            // 움직인 콜라이더를 이번 프레임 CharacterController 판정에 바로 반영한다.
            Physics.SyncTransforms();

            SetGates(_gatesAtStart, !atStart);
            SetGates(_gatesAtEnd, !atEnd);
            UpdateStatus(atStart, atEnd, progress, remaining);
        }

        // 반환: 진행도(0=시작, 1=끝, 부드럽게 가속·감속), 멈춘 위치, 다음 출발까지 남은 시간
        private (float progress, bool atStart, bool atEnd, float remaining) Evaluate(float t)
        {
            if (t < _waitTime)
            {
                return (0f, true, false, _waitTime - t);
            }

            t -= _waitTime;
            if (t < _travelTime)
            {
                return (Mathf.SmoothStep(0f, 1f, t / _travelTime), false, false, 0f);
            }

            t -= _travelTime;
            if (t < _waitTime)
            {
                return (1f, false, true, _waitTime - t);
            }

            t -= _waitTime;
            return (1f - Mathf.SmoothStep(0f, 1f, t / _travelTime), false, false, 0f);
        }

        /// <summary>서버 시간 (접속 전에는 이 기기 시간). 레이스 장애물도 쓴다.</summary>
        internal static double SharedTime()
        {
            var network = NetworkManager.Singleton;
            if (network != null && network.IsListening && (network.IsServer || network.IsConnectedClient))
            {
                return network.ServerTime.Time;
            }

            return Time.timeAsDouble;
        }

        private static void SetGates(GameObject[] gates, bool closed)
        {
            if (gates == null)
            {
                return;
            }

            foreach (var gate in gates)
            {
                if (gate != null && gate.activeSelf != closed)
                {
                    gate.SetActive(closed);
                }
            }
        }

        private void UpdateStatus(bool atStart, bool atEnd, float progress, float remaining)
        {
            if (_statusTexts == null || _statusTexts.Length == 0)
            {
                return;
            }

            var seconds = Mathf.CeilToInt(remaining);
            var key = atStart ? seconds : atEnd ? 100 + seconds : progress > 0.5f ? -1 : -2;
            if (key == _lastStatusKey)
            {
                return;
            }

            _lastStatusKey = key;
            var up = _travel.y >= 0f;
            string message;
            if (atStart)
            {
                message = $"엘리베이터 도착!\n{seconds}초 뒤 {(up ? "올라가요" : "내려가요")}";
            }
            else if (atEnd)
            {
                message = $"엘리베이터 도착!\n{seconds}초 뒤 {(up ? "내려가요" : "올라가요")}";
            }
            else
            {
                message = "엘리베이터 이동 중...\n문이 열릴 때까지 기다려요";
            }

            foreach (var text in _statusTexts)
            {
                if (text != null)
                {
                    text.text = message;
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            var from = Application.isPlaying ? _start : transform.position;
            Gizmos.DrawLine(from, from + _travel);
            Gizmos.DrawWireCube(from + _travel, transform.lossyScale);
        }
    }
}
