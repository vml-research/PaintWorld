using JobExperienceWorld.UI;
using JobExperienceWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 운영자 공지·퇴장 안내를 이 기기 화면에 띄운다. VR = 눈앞 1.2 m·아래 10° 판(머리 yaw를 부드럽게 따라옴),
    /// 데스크톱 = 화면 위 가운데 OnGUI 배너. 새 공지가 오면 바로 바꾼다. 처음 Show할 때 스스로 생긴다.
    /// </summary>
    public class AnnouncementDisplay : MonoBehaviour
    {
        private const float Distance = 1.2f, DownAngle = 10f, YawFollow = 0.25f;
        private const float CanvasScale = 0.0001f, CanvasWidth = 9000f, CanvasHeight = 2400f;
        private const int VrFont = 360, DesktopFont = 28;

        private static AnnouncementDisplay _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private Canvas _canvas;
        private Text _text;
        private string _message = "";
        private float _hideAt;
        private bool _connectionNotice;
        private float _yaw, _yawVelocity;
        private bool _hasYaw;
        private GUIStyle _style;

        /// <summary>seconds 동안 보인다. 0 이하면 계속 (퇴장 안내).</summary>
        public static void Show(string message, float seconds)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            if (_instance == null)
            {
                _instance = new GameObject("AnnouncementDisplay").AddComponent<AnnouncementDisplay>();
            }

            // 퇴장 고정 안내는 게임 내 결과 메시지로도 교체하지 않는다.
            if (Visible && !_instance._connectionNotice && float.IsPositiveInfinity(_instance._hideAt)) return;
            _instance._connectionNotice = false;
            _instance._message = message;
            _instance._hideAt = seconds > 0f ? Time.unscaledTime + seconds : float.PositiveInfinity;
            _instance._hasYaw = false;
            if (_instance._text != null)
            {
                _instance._text.text = message;
            }
        }

        public static void ShowPersistent(string message) => Show(message, 0f);

        // 운영자 공지·퇴장 안내가 끝나기 전에는 게임 연결 안내가 자리를 빼앗지 않는다.
        public static bool TryShowConnection(string message, float seconds)
        {
            if (Visible && !_instance._connectionNotice) return false;
            if (Visible && _instance._message == message) return true;
            Show(message, seconds);
            _instance._connectionNotice = true;
            return true;
        }

        public static float DesktopBottom => Visible ? _instance._bottom : 0f;
        private float _bottom;
        private static bool Visible => _instance != null && Time.unscaledTime < _instance._hideAt;

        private static bool Desktop => PlayerLocomotion.Local != null ? PlayerLocomotion.Local.IsDesktopMode : !UnityEngine.XR.XRSettings.isDeviceActive;

        private void Awake()
        {
            var go = new GameObject("AnnouncementCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = 200;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            rect.localScale = Vector3.one * CanvasScale;

            var back = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
            back.transform.SetParent(rect, false);
            back.color = UiPalette.Bg;
            back.raycastTarget = false;
            Stretch(back.rectTransform);

            _text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            _text.transform.SetParent(rect, false);
            _text.font = UiFeedback.Regular;
            _text.fontSize = VrFont;
            _text.fontStyle = FontStyle.Bold;
            _text.color = UiPalette.Warning;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.raycastTarget = false;
            _text.text = _message;
            Stretch(_text.rectTransform);
            _text.rectTransform.offsetMin = new Vector2(250f, 100f);
            _text.rectTransform.offsetMax = new Vector2(-250f, -100f);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            _canvas.enabled = Visible && !Desktop && camera != null;
            if (!_canvas.enabled)
            {
                return;
            }

            var eye = camera.transform;
            if (!_hasYaw)
            {
                _yaw = eye.eulerAngles.y;
                _yawVelocity = 0f;
                _hasYaw = true;
            }

            _yaw = Mathf.SmoothDampAngle(_yaw, eye.eulerAngles.y, ref _yawVelocity, YawFollow);
            var rotation = Quaternion.Euler(DownAngle, _yaw, 0f);
            _canvas.transform.SetPositionAndRotation(eye.position + rotation * Vector3.forward * Distance, rotation);
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        private void OnGUI()
        {
            if (!Visible || !Desktop)
            {
                return;
            }

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    font = UiFeedback.Bold, alignment = TextAnchor.MiddleCenter, fontSize = DesktopFont, wordWrap = true,
                };
                _style.normal.textColor = UiPalette.Warning;
            }

            var width = Mathf.Min(900f, Screen.width - 40f);
            var height = _style.CalcHeight(new GUIContent(_message), width - 40f) + 24f;
            var rect = new Rect((Screen.width - width) * 0.5f, 60f, width, height);
            _bottom = rect.yMax;
            var oldColor = GUI.color;
            GUI.color = UiPalette.OverlayStrong;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUI.Label(new Rect(rect.x + 20f, rect.y, rect.width - 40f, rect.height), _message, _style);
        }
#endif
    }
}
