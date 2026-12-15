using JobExperienceWorld.Player;
using JobExperienceWorld.Server;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 장애물 레이스 시간 재기 (지시서 024, 이 기기만). 출발선 상자에 들어갔다가 앞(상자 forward)으로 빠져나가면 시작,
    /// 골인 상자에 들어가면 멈추고 RaceRecords에 보낸다. 출발할 때 코스 체크포인트를 되돌려 처음부터 다시 저장한다.
    /// 달리는 동안 시간: VR은 총을 들지 않는 손 위 작은 판, 데스크톱은 화면 위 가운데.
    /// </summary>
    public class RaceTimer : MonoBehaviour
    {
        private const float ResultSeconds = 4f;

        [Tooltip("출발선 (forward = 코스 방향, 바닥 중심)")]
        [SerializeField] private Transform _start;
        [SerializeField] private Transform _finish;
        [Tooltip("출발선·골인 감지 상자 크기 (x 폭, y 높이, z 깊이)")]
        [SerializeField] private Vector3 _gateSize = new Vector3(10f, 3f, 1f);
        [SerializeField] private TutorialCheckpoint[] _checkpoints = System.Array.Empty<TutorialCheckpoint>();

        private enum State { Idle, Armed, Running }

        private State _state;
        private float _startTime, _resultUntil;
        private string _result;
        private Canvas _wrist;
        private Text _wristText;
        private OVRCameraRig _rig;

        private void Update()
        {
            var player = PlayerLocomotion.Local;
            var zones = WorldZones.Instance;
            if (player == null || (zones != null && zones.CurrentKind != ZoneKind.Race))
            {
                _state = State.Idle;
                UpdateWrist(null);
                return;
            }

            var position = player.transform.position;
            var start = Local(_start, position);
            var inStart = Inside(start);
            switch (_state)
            {
                case State.Idle:
                    if (inStart) _state = State.Armed;
                    break;
                case State.Armed:
                    if (Across(start)) Begin();
                    else if (!inStart) _state = State.Idle;
                    break;
                case State.Running:
                    if (inStart) _state = State.Armed; // 출발선으로 돌아오면 다시 잰다
                    else if (Inside(Local(_finish, position))) Finish();
                    break;
            }

            UpdateWrist(player);
        }

        private void Begin()
        {
            _state = State.Running;
            _startTime = Time.time;
            foreach (var checkpoint in _checkpoints)
            {
                if (checkpoint != null) checkpoint.Rearm();
            }

            // 지난 판의 골인 체크포인트가 부활 위치로 남지 않게. 출발선 상자 밖(앞)이라 부활해도 시간이 다시 시작되지 않는다.
            PlayerLocomotion.Local.SetRespawnPoint(_start.position + _start.forward * 1.5f, _start.rotation);
        }

        private void Finish()
        {
            _state = State.Idle;
            var seconds = Time.time - _startTime;
            _result = $"골인! {RaceRecords.Format(seconds)}";
            _resultUntil = Time.time + ResultSeconds;
            var records = RaceRecords.For(ZoneKind.Race);
            var comparison = "";
            if (seconds > RaceRecords.MaxSeconds) comparison = "\n10분을 넘어 기록판에는 남지 않아요";
            else if (records != null && records.IsSpawned && seconds >= RaceRecords.MinSeconds)
            {
                // Host는 제출 즉시 순위가 바뀔 수 있어 먼저 이 기기에 보인 선두와 비교한다.
                foreach (var leader in records.Top)
                {
                    var gap = Mathf.RoundToInt(seconds * 10) - Mathf.RoundToInt(leader.Seconds * 10);
                    comparison = gap == 0 ? "\n기록판 1위와 같은 시간!" :
                        gap < 0 ? $"\n기록판 1위보다 {-gap / 10f:0.0}초 빨라요!" : $"\n기록판 1위까지 {gap / 10f:0.0}초!";
                    break;
                }
                records.SubmitRpc(seconds);
            }
            AnnouncementDisplay.Show(_result + comparison, ResultSeconds);

            Debug.Log($"[RaceTimer] 완주 {seconds:0.00}초");
        }

        // 위 줄: 파티 라운드 상태 (지시서 052a, 레이스 방 안일 때), 아래 줄: 내 시간
        private string Status()
        {
            var party = RaceParty.Instance != null ? RaceParty.Instance.LocalStatus() : null;
            var timer = TimerStatus();
            if (party == null) return timer;
            return timer == null ? party : party + "\n" + timer;
        }

        private string TimerStatus()
        {
            if (_state == State.Running) return $"레이스 {RaceRecords.Format(Time.time - _startTime)}";
            if (Time.time < _resultUntil) return _result;
            return _state == State.Armed ? "출발선을 넘으면 시작!" : null;
        }

        private Vector3 Local(Transform gate, Vector3 world) => gate != null ? gate.InverseTransformPoint(world) : new Vector3(0f, -100f, 0f);

        private bool Inside(Vector3 local) =>
            Mathf.Abs(local.x) <= _gateSize.x / 2f && local.y >= -0.5f && local.y <= _gateSize.y && Mathf.Abs(local.z) <= _gateSize.z / 2f;

        private bool Across(Vector3 local) =>
            Mathf.Abs(local.x) <= _gateSize.x / 2f && local.z > _gateSize.z / 2f;

        // ───────── 시간 표시 ─────────

        private void UpdateWrist(PlayerLocomotion player)
        {
            var status = player != null && !player.IsDesktopMode ? Status() : null;
            if (status == null)
            {
                if (_wrist != null && _wrist.enabled) _wrist.enabled = false;
                return;
            }

            if (_wrist == null) BuildWrist();
            if (_rig == null) _rig = FindAnyObjectByType<OVRCameraRig>();
            if (_rig == null) return;

            _wrist.enabled = true;
            _wristText.text = status;
            var hand = ControlSettings.OffHandAnchor(_rig);
            _wrist.transform.position = hand.position + hand.up * 0.06f;
            _wrist.transform.rotation = Quaternion.LookRotation(_wrist.transform.position - _rig.centerEyeAnchor.position);
        }

        private void BuildWrist()
        {
            var go = new GameObject("RaceWristTimer");
            go.transform.SetParent(transform, false);
            _wrist = go.AddComponent<Canvas>();
            _wrist.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(900f, 320f); // 두 줄 (파티 상태 + 시간)
            rect.localScale = Vector3.one * 0.0002f;
            var background = new GameObject("Background").AddComponent<Image>();
            background.transform.SetParent(rect, false);
            background.color = new Color(0.08f, 0.1f, 0.14f, 0.85f);
            Stretch(background.rectTransform);
            _wristText = new GameObject("Text").AddComponent<Text>();
            _wristText.transform.SetParent(rect, false);
            _wristText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _wristText.fontSize = 80;
            _wristText.alignment = TextAnchor.MiddleCenter;
            _wristText.color = Color.white;
            Stretch(_wristText.rectTransform);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnGUI()
        {
            var player = PlayerLocomotion.Local;
            var status = player != null && player.IsDesktopMode ? Status() : null;
            if (status != null)
            {
                var lines = status.Split('\n').Length;
                GUI.Box(new Rect(Screen.width / 2f - 150f, 10f, 300f, 8f + 20f * lines), status);
            }
        }
    }
}
