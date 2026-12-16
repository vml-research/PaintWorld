using JobExperienceWorld.UI;
using System.Text;
using JobExperienceWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.DebugTools
{
    public class DebugVrPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button[] _teleportButtons;
        [SerializeField] private Button _flyButton;
        [SerializeField] private Button _speedButton;
        [SerializeField] private Button _godButton;
        [SerializeField] private Button _inkButton;
        [SerializeField] private Button _downButton;
        [SerializeField] private Button _respawnButton;
        [SerializeField] private Button _wristButton;
        [SerializeField] private Text _info;
        private OVRCameraRig _rig;
        private Text _wrist;
        private bool _showWrist;
        private float _nextRefresh;
        private readonly StringBuilder _text = new StringBuilder();

        private void Start()
        {
            _rig = FindAnyObjectByType<OVRCameraRig>();
            for (var i = 0; i < _teleportButtons.Length; i++)
            {
                var index = i;
                _teleportButtons[i].onClick.AddListener(() => DebugTeleports.TryTeleport(index));
            }
            _flyButton.onClick.AddListener(DebugPanel.ToggleFly);
            _speedButton.onClick.AddListener(DebugPanel.CycleSpeed);
            _godButton.onClick.AddListener(() => { var c = DebugPanel.LocalCheats; if (DebugFlags.Enabled && c != null) c.RequestGod(!c.God); });
            _inkButton.onClick.AddListener(() => { var c = DebugPanel.LocalCheats; if (DebugFlags.Enabled && c != null) c.RequestInfiniteInk(!c.InfiniteInk); });
            _downButton.onClick.AddListener(() => { if (DebugFlags.Enabled) DebugPanel.LocalCheats?.RequestSelfDown(); });
            _respawnButton.onClick.AddListener(() => { if (DebugFlags.Enabled) DebugPanel.LocalCheats?.RequestInstantRespawn(); });
            _wristButton.onClick.AddListener(() => { if (DebugFlags.Enabled) _showWrist = !_showWrist; });
        }

        private void Update()
        {
            if (!DebugFlags.Enabled) return;
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.25f;
            var stats = DebugPanel.Instance != null ? DebugPanel.Instance.Stats : null;
            var line = stats != null ? stats.Line : "성능 측정 중";
            if (_wrist != null) _wrist.text = line;
            if (_panel == null || !_panel.activeInHierarchy) return;
            var movement = PlayerLocomotion.Local;
            SetButton(_flyButton, "날기", movement != null && movement.DebugFly);
            _speedButton.GetComponentInChildren<Text>().text = $"속도 ×{(movement != null ? movement.DebugSpeedMultiplier : 1f)}";
            SetButton(_wristButton, "손목 성능", _showWrist);
            var cheats = DebugPanel.LocalCheats;
            SetButton(_godButton, "무적", cheats != null && cheats.God);
            SetButton(_inkButton, "무한 잉크", cheats != null && cheats.InfiniteInk);
            foreach (var button in new[] { _godButton, _inkButton, _downButton, _respawnButton }) button.interactable = cheats != null && cheats.IsSpawned;
            _text.Clear().Append(line).Append('\n');
            var recent = LogShipper.Recent;
            var start = recent.Count;
            var count = 0;
            while (start > 0 && count < 8) { start--; if (recent[start].Level != LogType.Log) count++; }
            for (var i = start; i < recent.Count; i++)
            {
                var item = recent[i];
                if (item.Level == LogType.Log) continue;
                var error = item.Level != LogType.Warning;
                var message = item.ToString().Replace("\r", " ").Replace("\n", " ");
                if (message.Length > 80) message = message.Substring(0, 80) + "…";
                message = message.Replace("<", "‹").Replace(">", "›");
                if (error) _text.Append($"<color={UiPalette.Hex(UiPalette.Danger)}>");
                _text.Append(message);
                if (error) _text.Append("</color>");
                _text.Append('\n');
            }
            _info.text = _text.Append(LogShipper.Status).ToString();
        }

        private static void SetButton(Button button, string label, bool on)
        {
            button.GetComponentInChildren<Text>().text = label + (on ? ": 켜짐" : ": 꺼짐");
            button.image.color = on ? UiPalette.Selected : UiPalette.Raised;
        }

        private void LateUpdate()
        {
            var visible = DebugFlags.Enabled && _showWrist && _rig != null && PlayerLocomotion.Local != null && !PlayerLocomotion.Local.IsDesktopMode;
            if (visible && _wrist == null)
            {
                var go = new GameObject("DebugWristStats", typeof(RectTransform), typeof(Canvas));
                go.transform.SetParent(transform, false);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 60;
                var rect = (RectTransform)go.transform;
                rect.sizeDelta = new Vector2(1100, 120);
                rect.localScale = Vector3.one * 0.0002f;
                var text = new GameObject("Text", typeof(RectTransform), typeof(Text));
                text.transform.SetParent(rect, false);
                _wrist = text.GetComponent<Text>();
                _wrist.font = _info.font;
                _wrist.fontSize = 32;
                _wrist.alignment = TextAnchor.MiddleCenter;
                _wrist.raycastTarget = false;
                _wrist.rectTransform.anchorMin = Vector2.zero;
                _wrist.rectTransform.anchorMax = Vector2.one;
                _wrist.rectTransform.offsetMin = _wrist.rectTransform.offsetMax = Vector2.zero;
                text.AddComponent<Outline>().effectColor = UiPalette.TextShadow;
            }
            if (_wrist == null) return;
            var wrist = _wrist.transform.parent;
            wrist.gameObject.SetActive(visible);
            if (!visible) return;
            var hand = ControlSettings.OffHandAnchor(_rig);
            wrist.position = hand.position + hand.up * 0.11f;
            wrist.rotation = Quaternion.LookRotation(wrist.position - _rig.centerEyeAnchor.position);
        }
    }
}
