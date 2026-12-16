using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System.Collections.Generic;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace JobExperienceWorld.Player
{
    /// <summary>
    /// 학생 PC 데스크톱 클라이언트 (지시서 022, UI Toolkit). 헤드셋 없는 PlayerLocomotion이 만든다 (VR에는 없음).
    /// 화면을 왼쪽 클릭하면 마우스를 잠가 마우스 이동 = 시선 (클릭은 그대로 총·카메라), Esc = 잠금 풀고 메뉴.
    /// 메뉴가 열려 있는 동안은 이동·총·카메라 입력을 막는다 (게임은 멈추지 않음, 멀티플레이라서).
    /// 아래 한 줄은 구역마다 다른 조작 힌트.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DesktopMenu : MonoBehaviour
    {
        private const string PanelSettingsPath = "Desktop/DesktopPanelSettings", TreePath = "Desktop/DesktopMenu";
        private const float HintRefresh = 0.25f;

        private static readonly (string key, string action)[] Controls =
        {
            ("WASD", "걷기"),
            ("Space", "점프"),
            ("마우스", "둘러보기 (화면을 한 번 누르면)"),
            ("Q / E", "몸 돌리기"),
            ("P · 클릭 · V", "카메라 꺼내기 · 찰칵 · 셀카 (광장)"),
            ("← →", "거울 위 캐릭터 바꾸기 (광장)"),
            ("클릭", "물감총 쏘기 (경기장)"),
            ("1~6 · C · G", "무기 · 색 · 필살기 (경기장)"),
            ("R · X", "다운됐을 때 부활 · 나가기"),
            ("F", "손도장 찍기 (미로)"),
            ("Esc", "메뉴 열기·닫기"),
        };

        /// <summary>메뉴가 열려 있으면 true: 이동·총·카메라가 입력을 읽지 않는다.</summary>
        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsOpen = false;
            _transitionFrame = -1;
            Held.Clear();
        }

        private static int _transitionFrame = -1;
        private static readonly HashSet<ButtonControl> Held = new();

        // 메뉴 Update보다 먼저 실행되는 입력도 Esc를 소비한다.
        public static bool BlocksInput => IsOpen || _transitionFrame == Time.frameCount ||
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);

        public static bool Pressed(ButtonControl button) =>
            !BlocksInput && button.isPressed && !Held.Contains(button);

        private static void RememberHeldButtons()
        {
            Held.Clear();
            if (Keyboard.current != null)
                foreach (var key in Keyboard.current.allKeys)
                    if (key.isPressed) Held.Add(key);
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.leftButton.isPressed) Held.Add(mouse.leftButton);
            if (mouse.rightButton.isPressed) Held.Add(mouse.rightButton);
        }

        private VisualElement _menu, _crosshair;
        private Label _hint, _goal;
        private Button _gentle;
        private VisualElement _banner;
        private Label _headline, _detail;
        private PaintPlayerState _paint;
        private Button _plaza;
        private string _lastHint;
        private float _nextHint;
        private bool _pendingLock;

        public static DesktopMenu Create(Transform parent)
        {
            var panelSettings = Resources.Load<PanelSettings>(PanelSettingsPath);
            var tree = Resources.Load<VisualTreeAsset>(TreePath);
            if (panelSettings == null || tree == null)
            {
                Debug.LogWarning($"[DesktopMenu] Resources/{PanelSettingsPath} 또는 {TreePath}가 없어 데스크톱 메뉴를 띄우지 않습니다.");
                return null;
            }

            var go = new GameObject("DesktopMenu");
            go.SetActive(false); // UIDocument가 설정을 다 받은 뒤 켜지게
            go.transform.SetParent(parent, false);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = tree;
            var menu = go.AddComponent<DesktopMenu>();
            go.SetActive(true);
            return menu;
        }

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("desktop-host");
            root.pickingMode = PickingMode.Ignore;
            _menu = root.Q("menu");
            _crosshair = root.Q("crosshair");
            _goal = root.Q<Label>("goal");
            _hint = root.Q<Label>("hint");
            _banner = root.Q("banner");
            _headline = root.Q<Label>("headline");
            _detail = root.Q<Label>("detail");
            _plaza = root.Q<Button>("plaza");

            var controls = root.Q("controls");
            controls.Clear();
            foreach (var (key, action) in Controls)
            {
                var row = new VisualElement();
                row.AddToClassList("desktop__row");
                var keyLabel = new Label(key);
                keyLabel.AddToClassList("desktop__key");
                var actionLabel = new Label(action);
                actionLabel.AddToClassList("desktop__action");
                row.Add(keyLabel);
                row.Add(actionLabel);
                controls.Add(row);
            }

            // 미로 무서움 줄이기 (지시서 054)
            _gentle = root.Q<Button>("gentle");
            _gentle.clicked += () => ControlSettings.GentleMaze = !ControlSettings.GentleMaze;
            UpdateGentle();
            ControlSettings.Changed += UpdateGentle;
            root.Q<Button>("resume").clicked += Close;
            _plaza.clicked += GoToPlaza;
            root.Q<Button>("quit").clicked += Quit;
            SetOpen(false);
        }

        private void UpdateGentle()
        {
            if (_gentle != null) _gentle.text = ControlSettings.GentleMaze ? "무서움 줄이기: 켜짐" : "무서움 줄이기: 꺼짐";
        }

        private void OnDisable()
        {
            ControlSettings.Changed -= UpdateGentle;
            ResetStatics();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (Held.Count > 0) Held.RemoveWhere(button => !button.isPressed || button.wasReleasedThisFrame);
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else SetOpen(true);
            }

            // 클릭한 다음 프레임에 잠근다: 그 클릭이 OnGUI 창(캐릭터 ID 입력·디버그 F1)에 들어갔으면 잠그지 않는다.
            if (_pendingLock)
            {
                _pendingLock = false;
                if (!IsOpen && GUIUtility.hotControl == 0 && GUIUtility.keyboardControl == 0)
                {
                    Lock(true);
                }
            }
            else if (!IsOpen && Cursor.lockState != CursorLockMode.Locked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                _pendingLock = true;
            }

            if (Time.unscaledTime >= _nextHint)
            {
                _nextHint = Time.unscaledTime + HintRefresh;
                RefreshHint();
            }
        }

        private void LateUpdate()
        {
            var goal = IsOpen ? "" : ZoneGoal.Text;
            _goal.style.display = goal.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (goal.Length > 0)
            {
                _goal.text = goal;
                var bottom = Server.AnnouncementDisplay.DesktopBottom;
                var scale = _goal.panel.visualTree.layout.height / Mathf.Max(Screen.height, 1);
                _goal.style.top = Mathf.Max(72f, (bottom + 8f) * scale);
            }

            var hud = _paint != null ? _paint.Hud : null;
            var hidden = IsOpen || hud == null || hud.Headline.Length == 0;
            _banner.EnableInClassList("desktop__banner--hidden", hidden);
            if (hidden) return;
            _headline.text = hud.Headline;
            _detail.text = hud.Detail;
            _banner.EnableInClassList("desktop__banner--compact", hud.Compact);
            _banner.EnableInClassList("desktop__banner--feed", hud.IsFeed);
            _detail.EnableInClassList("desktop__banner--hidden", hud.Detail.Length == 0);
        }

        private void RefreshHint()
        {
            var locked = Cursor.lockState == CursorLockMode.Locked;
            _crosshair.EnableInClassList("desktop__crosshair--hidden", !locked || IsOpen);

            var local = NetworkPlayer.Local;
            var state = local != null ? local.GetComponent<PaintPlayerState>() : null;
            _paint = state;
            var down = state != null && state.IsDown;
            _plaza.SetEnabled(local != null && !down);

            string hint;
            if (IsOpen)
            {
                hint = "Esc: 계속하기";
            }
            else if (down)
            {
                hint = "R 부활 · X 경기장 나가기 · Esc 메뉴";
            }
            else if (!locked)
            {
                hint = "화면을 누르면 마우스로 둘러봐요 · Esc 메뉴";
            }
            else if (WorldZones.Instance != null && WorldZones.Instance.CurrentKind == ZoneKind.Arena)
            {
                hint = "클릭 쏘기 · 1~6 무기 · C 색 · G 필살기 · WASD 걷기 · Esc 메뉴";
            }
            else if (WorldZones.Instance != null && WorldZones.Instance.CurrentKind == ZoneKind.Maze)
            {
                hint = "병 찾아 출구 문에 붓기 · F 손도장 · 휴게실은 안전 · 무서우면 Esc";
            }
            else
            {
                hint = "WASD 걷기 · Space 점프 · P 카메라 · ← → 캐릭터 · Esc 메뉴";
            }

            if (hint != _lastHint)
            {
                _lastHint = hint;
                _hint.text = hint;
            }
        }

        private void SetOpen(bool open)
        {
            if (IsOpen != open)
            {
                _transitionFrame = Time.frameCount;
                _pendingLock = false;
                if (!open) RememberHeldButtons();
            }
            IsOpen = open;
            _menu.EnableInClassList("desktop__menu--hidden", !open);
            if (open) Lock(false);
            _nextHint = 0f;
        }

        private static void Lock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Close()
        {
            SetOpen(false);
            Lock(true);
        }

        private void GoToPlaza()
        {
            if (NetworkPlayer.TryReturnToPlaza())
            {
                Close();
            }
        }

        private static void Quit()
        {
            Debug.Log("[DesktopMenu] 종료");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
