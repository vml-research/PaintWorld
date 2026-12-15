using JobExperienceWorld.DebugTools;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Player
{
    /// <summary>
    /// 설정 창 (씬에 하나). 왼손 컨트롤러의 메뉴 버튼(☰)으로 열고 닫으며, 열 때 눈앞 0.7 m에 나타난다. 멀리 걸어가면 저절로 닫힌다.
    ///   - 왼손잡이: 양손 역할 바꾸기 (ControlSettings)
    ///   - 비네트: 멀미 방지 시야 가림 세기 약·중·강
    ///   - 광장으로 돌아가기 (지시서 025, 모든 구역: 미로가 무서우면 바로 나온다)
    /// UI 레이는 주로 쓰는 손에만 켠다 (다른 손 트리거는 점프라 레이가 있으면 판을 누를 때 함께 점프한다).
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        private const float Distance = 0.7f;
        private const float AutoCloseDistance = 2f;

        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _leftHandedButton;
        [SerializeField] private Text _leftHandedLabel;
        [SerializeField] private Button _vignetteButton;
        [SerializeField] private Text _vignetteLabel;
        [SerializeField] private Text _description;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _plazaButton;
        [SerializeField] private Button _debugButton;
        [SerializeField] private GameObject _debugPanel;

        private OVRCameraRig _rig;
        private GameObject[] _leftRays = System.Array.Empty<GameObject>();
        private GameObject[] _rightRays = System.Array.Empty<GameObject>();
        private Button _gentleButton;
        private Text _gentleLabel;

        private void Awake()
        {
            _panel.SetActive(false);
            _leftHandedButton.onClick.AddListener(() => ControlSettings.LeftHanded = !ControlSettings.LeftHanded);
            _closeButton.onClick.AddListener(Close);
            if (_plazaButton != null) _plazaButton.onClick.AddListener(() =>
            {
                if (JobExperienceWorld.Network.NetworkPlayer.TryReturnToPlaza()) Close();
            });
            if (_vignetteButton != null)
            {
                _vignetteButton.onClick.AddListener(ControlSettings.NextVignetteLevel);
                AddGentleButton();
            }
            if (_debugPanel != null) _debugPanel.SetActive(false);
            if (_debugButton != null) _debugButton.onClick.AddListener(() =>
            {
                if (DebugFlags.Enabled && _debugPanel != null)
                {
                    _debugPanel.transform.SetPositionAndRotation(_panel.transform.position + _panel.transform.right * 0.85f, _panel.transform.rotation);
                    _debugPanel.SetActive(!_debugPanel.activeSelf);
                }
            });
        }

        private void OnEnable()
        {
            ControlSettings.Changed += Apply;
        }

        private void OnDisable()
        {
            ControlSettings.Changed -= Apply;
        }

        private void Start()
        {
            _rig = FindAnyObjectByType<OVRCameraRig>();
            if (_rig != null)
            {
                _leftRays = FindRays(_rig.transform, "ComprehensiveInteractorsLeft");
                _rightRays = FindRays(_rig.transform, "ComprehensiveInteractorsRight");
            }

            Apply();
            if (_debugButton != null) _debugButton.gameObject.SetActive(DebugFlags.Enabled);
        }

        // 미로 "무서움 줄이기" (지시서 054): 씬을 다시 짓지 않도록 멀미 방지 버튼을 복제해 윗줄을 세 칸으로 나눈다.
        private void AddGentleButton()
        {
            var left = (RectTransform)_leftHandedButton.transform;
            var vignette = (RectTransform)_vignetteButton.transform;
            var copy = Instantiate(_vignetteButton.gameObject, vignette.parent, false);
            copy.name = "GentleMazeButton";
            var rect = (RectTransform)copy.transform;
            left.anchorMin = new Vector2(0.05f, left.anchorMin.y);
            left.anchorMax = new Vector2(0.34f, left.anchorMax.y);
            vignette.anchorMin = new Vector2(0.355f, vignette.anchorMin.y);
            vignette.anchorMax = new Vector2(0.645f, vignette.anchorMax.y);
            rect.anchorMin = new Vector2(0.66f, vignette.anchorMin.y);
            rect.anchorMax = new Vector2(0.95f, vignette.anchorMax.y);
            foreach (var text in new[] { _leftHandedLabel, _vignetteLabel })
            {
                if (text != null) text.fontSize = Mathf.Min(text.fontSize, 26);
            }

            _gentleButton = copy.GetComponent<Button>();
            _gentleButton.onClick = new Button.ButtonClickedEvent();
            _gentleButton.onClick.AddListener(() => ControlSettings.GentleMaze = !ControlSettings.GentleMaze);
            _gentleLabel = copy.GetComponentInChildren<Text>();
            _gentleLabel.fontSize = Mathf.Min(_gentleLabel.fontSize, 26);
        }

        // 컨트롤러 레이·손 레이 (Interaction SDK 리그 안)
        private static GameObject[] FindRays(Transform rig, string sideName)
        {
            var result = new System.Collections.Generic.List<GameObject>();
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                if ((t.name == "ControllerRayInteractor" || t.name == "HandRayInteractor") && HasAncestor(t, sideName))
                {
                    result.Add(t.gameObject);
                }
            }

            return result.ToArray();
        }

        private static bool HasAncestor(Transform t, string name)
        {
            for (var p = t.parent; p != null; p = p.parent)
            {
                if (p.name == name)
                {
                    return true;
                }
            }

            return false;
        }

        private void Apply()
        {
            var left = ControlSettings.LeftHanded;
            foreach (var ray in _leftRays)
            {
                ray.SetActive(left);
            }

            foreach (var ray in _rightRays)
            {
                ray.SetActive(!left);
            }

            _leftHandedLabel.text = left ? "왼손잡이: 켜짐" : "왼손잡이: 꺼짐";
            if (_vignetteLabel != null) _vignetteLabel.text = $"멀미 방지: {ControlSettings.VignetteName}";
            if (_gentleLabel != null) _gentleLabel.text = ControlSettings.GentleMaze ? "무서움 줄이기: 켜짐" : "무서움 줄이기: 꺼짐";
            if (_gentleButton != null) _gentleButton.image.color = ControlSettings.GentleMaze ? new Color(0.95f, 0.6f, 0.2f) : new Color(0.25f, 0.45f, 0.8f);
            _leftHandedButton.image.color = left ? new Color(0.95f, 0.6f, 0.2f) : new Color(0.25f, 0.45f, 0.8f);
            _description.text = left
                ? "왼손: 물감총 · 레이 · Y 시점 맞추기\n오른손: 걷기 스틱 · 트리거 점프"
                : "오른손: 물감총 · 레이 · B 시점 맞추기\n왼손: 걷기 스틱 · 트리거 점프";
        }

        // Interaction SDK(ScrollLocomotionGate의 ActiveStateTracker)가 상황에 따라 레이 오브젝트를 다시 켜므로, 다른 손 레이는 매 프레임 꺼 둔다.
        // 주로 쓰는 손 레이는 SDK에 맡긴다 (Apply에서 한 번 켜기만).
        private void LateUpdate()
        {
            foreach (var ray in ControlSettings.LeftHanded ? _rightRays : _leftRays)
            {
                if (ray.activeSelf)
                {
                    ray.SetActive(false);
                }
            }
        }

        private void Update()
        {
            // config.json이 Android에서 비동기로 로드된 뒤의 플래그도 반영한다.
            if (_debugButton != null && _debugButton.gameObject.activeSelf != DebugFlags.Enabled)
                _debugButton.gameObject.SetActive(DebugFlags.Enabled);
            var locomotion = PlayerLocomotion.Local;
            if (_rig == null || locomotion == null || locomotion.IsDesktopMode)
            {
                return;
            }

            if (OVRInput.GetDown(OVRInput.Button.Start))
            {
                if (_panel.activeSelf)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }
            else if (_panel.activeSelf && Vector3.Distance(_panel.transform.position, _rig.centerEyeAnchor.position) > AutoCloseDistance)
            {
                Close();
            }
        }

        private void Open()
        {
            var eye = _rig.centerEyeAnchor;
            var forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : _rig.transform.forward;
            // 캔버스는 +z 쪽에서 보는 사람에게 읽힌다 → 판의 앞(forward)을 사람 반대쪽으로
            _panel.transform.SetPositionAndRotation(eye.position + forward * Distance + Vector3.down * 0.1f, Quaternion.LookRotation(forward));
            _panel.SetActive(true);
        }

        private void Close()
        {
            _panel.SetActive(false);
            if (_debugPanel != null) _debugPanel.SetActive(false);
        }
    }
}
