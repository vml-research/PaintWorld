using JobExperienceWorld.UI;
using UnityEngine;
using UnityEngine.UI;
using Controls = JobExperienceWorld.Player.ControlSettings;
using Locomotion = JobExperienceWorld.Player.PlayerLocomotion;

namespace JobExperienceWorld.Paint
{
    /// <summary>내 총 손의 필살기 신호. 상태를 읽기만 하며 입력·이동을 가로채지 않는다.</summary>
    public class PaintSpecialPrompt : MonoBehaviour
    {
        private const int SpriteSize = 128;
        private const float CanvasScale = 0.0001f, BadgeSize = 500f, FillFollow = 0.15f;
        private const float ShowTime = 0.2f, HideTime = 0.15f, ReadyHold = 1.6f, StartHold = 0.5f;
        private const float ReminderInterval = 12f, ReminderTime = 0.3f, ShakeTime = 0.2f, PercentTime = 0.8f;
        private const float PulsePeriod = 1.2f, ShakeDistance = 0.006f, GlowAlpha = 0.35f;
        private const float ReadyHaptic = 0.6f, HapticTime = 0.12f, HapticGap = 0.1f;
        private const float YawFollow = 0.25f, ReadyDistance = 0.9f, StartDistance = 1.1f, ReadyHeight = -0.22f;
        private const float BannerWidth = 360f, BannerHeight = 56f, BannerBottom = 90f;
        private const float ReadyWidth = 3600f, ReadyPanelHeight = 1000f, StartWidth = 4800f, StartPanelHeight = 900f;
        private const float BadgeHeight = 0.07f, BadgeEyeOffset = 0.03f, NameSlide = 200f, OutlineOffset = 6f;
        private const float ReminderScale = 0.3f, NoticeInitialScale = 0.85f, BackgroundAlpha = 0.85f;
        private const float MutedAlpha = 0.5f, DenyVolume = 0.4f, NoticeVolume = 0.7f;
        private const int ButtonFont = 220, TimeFont = 150, NameFont = 120, PercentFont = 115;
        private const int ReadyTitleFont = 280, ReadyNameFont = 230, StartFont = 420;
        private const int DesktopFont = 22, DesktopNoticeFont = 30;
        private PlayerPaintGun _gun;
        private OVRCameraRig _rig;
        private Camera _camera;
        private Canvas _badge, _readyCanvas, _startCanvas;
        private CanvasGroup _readyGroup, _startGroup;
        private Image _fill, _glow;
        private Text _button, _name, _percent, _readyButton, _readyName, _startText;
        private readonly Text[] _startOutline = new Text[4];
        private Sprite _ringSprite, _diskSprite;
        private Texture2D _ringTexture, _diskTexture;
        private float _displayFill, _fillVelocity, _yaw, _yawVelocity;
        private float _readyAt = -100f, _startAt = -100f, _denyAt = -100f, _reminderAt = -100f, _nextReminder;
        private float _secondHapticAt = -1f;
        private bool _wasReady, _visible, _hasYaw;
        private GUIStyle _bannerStyle, _noticeStyle;

        private PaintPlayerState State => _gun != null ? _gun.State : null;
        private static bool Desktop => Locomotion.Local != null && Locomotion.Local.IsDesktopMode;
        private static string Button => Controls.LeftHanded ? "X" : "A";

        public static PaintSpecialPrompt Create(PlayerPaintGun gun)
        {
            var go = new GameObject("PaintSpecialPrompt");
            go.transform.SetParent(gun.transform, false);
            var prompt = go.AddComponent<PaintSpecialPrompt>();
            prompt._gun = gun;
            prompt._rig = FindAnyObjectByType<OVRCameraRig>();
            prompt._camera = Camera.main;
            prompt.Build();
            return prompt;
        }

        private void Build()
        {
            var font = UiFeedback.Regular;
            _ringSprite = CreateSprite(true, out _ringTexture);
            _diskSprite = CreateSprite(false, out _diskTexture);
            _badge = PaintHud.NewCanvas("SpecialBadge", transform, Vector2.one * BadgeSize, CanvasScale);
            var rect = (RectTransform)_badge.transform;
            var back = Ring(rect, UiPalette.Surface);
            PaintHud.Anchor(back.rectTransform, Vector2.zero, Vector2.one);
            _glow = Ring(rect, UiPalette.Alpha(UiPalette.Text, GlowAlpha));
            PaintHud.Anchor(_glow.rectTransform, Vector2.one * -0.08f, Vector2.one * 1.08f);
            _fill = Ring(rect, UiPalette.Text);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Radial360;
            _fill.fillOrigin = (int)Image.Origin360.Top;
            _fill.fillClockwise = true;
            _button = PaintHud.Label(rect, font, "A", ButtonFont, Vector2.zero, Vector2.one);
            _button.alignment = TextAnchor.MiddleCenter;
            _button.fontStyle = FontStyle.Bold;
            _name = PaintHud.Label(rect, font, "", NameFont, new Vector2(1.2f, 0.15f), new Vector2(4.8f, 0.85f));
            _name.fontStyle = FontStyle.Bold;
            _percent = PaintHud.Label(rect, font, "", PercentFont, new Vector2(-0.2f, -0.5f), new Vector2(1.2f, -0.05f));
            _percent.alignment = TextAnchor.MiddleCenter;

            _readyCanvas = PaintHud.NewCanvas("SpecialReadyNotice", transform, new Vector2(ReadyWidth, ReadyPanelHeight), CanvasScale);
            _readyGroup = Group(_readyCanvas);
            rect = (RectTransform)_readyCanvas.transform;
            var background = PaintHud.Image(rect, UiPalette.Alpha(UiPalette.Bg, BackgroundAlpha));
            PaintHud.Anchor(background.rectTransform, Vector2.zero, Vector2.one);
            var title = PaintHud.Label(rect, font, "필살기 준비!", ReadyTitleFont, new Vector2(0.03f, 0.5f), new Vector2(0.97f, 0.98f));
            title.alignment = TextAnchor.MiddleCenter;
            title.fontStyle = FontStyle.Bold;
            var keyImage = PaintHud.Image(rect, UiPalette.Raised);
            keyImage.sprite = _diskSprite;
            keyImage.preserveAspect = true;
            PaintHud.Anchor(keyImage.rectTransform, new Vector2(0.13f, 0.05f), new Vector2(0.26f, 0.48f));
            _readyButton = PaintHud.Label(keyImage.rectTransform, font, "A", ButtonFont, Vector2.zero, Vector2.one);
            _readyButton.alignment = TextAnchor.MiddleCenter;
            _readyButton.fontStyle = FontStyle.Bold;
            _readyName = PaintHud.Label(rect, font, "", ReadyNameFont, new Vector2(0.3f, 0.05f), new Vector2(0.95f, 0.48f));

            _startCanvas = PaintHud.NewCanvas("SpecialStartNotice", transform, new Vector2(StartWidth, StartPanelHeight), CanvasScale);
            _startGroup = Group(_startCanvas);
            rect = (RectTransform)_startCanvas.transform;
            for (var i = 0; i < _startOutline.Length; i++)
            {
                var shadow = PaintHud.Label(rect, font, "", StartFont, Vector2.zero, Vector2.one);
                shadow.alignment = TextAnchor.MiddleCenter;
                shadow.fontStyle = FontStyle.Bold;
                shadow.rectTransform.anchoredPosition = new Vector2(i < 2 ? (i == 0 ? -OutlineOffset : OutlineOffset) : 0f, i >= 2 ? (i == 2 ? -OutlineOffset : OutlineOffset) : 0f);
                _startOutline[i] = shadow;
            }
            _startText = PaintHud.Label(rect, font, "", StartFont, Vector2.zero, Vector2.one);
            _startText.alignment = TextAnchor.MiddleCenter;
            _startText.fontStyle = FontStyle.Bold;
            Hide();
        }

        private Image Ring(RectTransform parent, Color color)
        {
            var image = PaintHud.Image(parent, color);
            image.sprite = _ringSprite;
            PaintHud.Anchor(image.rectTransform, Vector2.zero, Vector2.one);
            return image;
        }

        private static CanvasGroup Group(Canvas canvas)
        {
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        private static Sprite CreateSprite(bool ring, out Texture2D texture)
        {
            texture = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false);
            texture.name = ring ? "SpecialBadgeRing" : "SpecialButtonDisk";
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[SpriteSize * SpriteSize];
            for (var y = 0; y < SpriteSize; y++)
            for (var x = 0; x < SpriteSize; x++)
            {
                var radius = (new Vector2(x + 0.5f, y + 0.5f) / SpriteSize - Vector2.one * 0.5f).magnitude * 2f;
                var alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.94f, 1f, radius));
                if (ring) alpha *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.78f, radius));
                pixels[y * SpriteSize + x] = UiPalette.Alpha(Color.white, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, SpriteSize, SpriteSize), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
        }

        public void Hide()
        {
            _visible = false;
            _wasReady = false;
            _hasYaw = false;
            _readyAt = _startAt = _denyAt = _reminderAt = -100f;
            _secondHapticAt = -1f;
            if (_badge != null) _badge.enabled = false;
            if (_readyCanvas != null) _readyCanvas.enabled = false;
            if (_startCanvas != null) _startCanvas.enabled = false;
        }

        public void Deny()
        {
            _denyAt = Time.time;
            PaintSfx.Instance?.Play2D(PaintSfx.Clip.Deny, DenyVolume);
        }

        public void OnSpecialStarted(PaintWeaponType weapon)
        {
            _startAt = Time.time;
            _readyAt = -100f;
            _secondHapticAt = -1f;
            _startText.text = PaintWeapons.SpecialName(weapon) + "!";
            foreach (var shadow in _startOutline) shadow.text = _startText.text;
            PaintSfx.Instance?.Play2D(PaintSfx.Clip.SpecialStart, NoticeVolume);
        }

        private void LateUpdate()
        {
            var state = State;
            var arena = PaintArena.Instance;
            var feet = _gun != null && _gun.NetPlayer != null ? _gun.NetPlayer.Feet : null;
            _visible = _gun != null && _gun.IsOwner && _gun.IsSpawned && _gun.isActiveAndEnabled &&
                state != null && !state.IsDown && arena != null && feet != null && arena.Contains(feet.position);
            if (!_visible) { Hide(); return; }
            if (state.SpecialReady && !_wasReady)
            {
                _readyAt = Time.time;
                _nextReminder = Time.time + ReminderInterval;
                _gun.Vibrate(ReadyHaptic, HapticTime);
                _secondHapticAt = Time.time + HapticTime + HapticGap;
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.SpecialReady, NoticeVolume);
            }
            _wasReady = state.SpecialReady;
            if (_secondHapticAt >= 0f && Time.time >= _secondHapticAt)
            {
                _gun.Vibrate(ReadyHaptic, HapticTime);
                _secondHapticAt = -1f;
            }
            if (state.SpecialReady && Time.time >= _nextReminder)
            {
                _reminderAt = Time.time;
                _nextReminder = Time.time + ReminderInterval;
                _gun.Vibrate(0.25f, 0.05f);
            }
            var target = state.SpecialActive ? Mathf.Clamp01(state.SpecialRemaining / PaintWeapons.SpecialDuration(state.Weapon)) : state.Special / PaintPlayerState.SpecialMax;
            _displayFill = Mathf.SmoothDamp(_displayFill, target, ref _fillVelocity, FillFollow);
            var color = PaintPalette.Colors[state.ColorIndex];
            var eye = _rig != null ? _rig.centerEyeAnchor : _camera != null ? _camera.transform : null;
            _badge.enabled = !Desktop && eye != null && (state.Special > 0f || state.SpecialActive || Time.time - _denyAt < PercentTime);
            if (_badge.enabled && _rig != null)
            {
                var hand = Controls.MainHandAnchor(_rig);
                var toEye = (eye.position - hand.position).normalized;
                var shakeAge = (Time.time - _denyAt) / ShakeTime;
                var shake = shakeAge < 1f ? Mathf.Sin(shakeAge * Mathf.PI * 6f) * (1f - Ease(shakeAge)) * ShakeDistance : 0f;
                _badge.transform.position = hand.position + hand.up * BadgeHeight + toEye * BadgeEyeOffset + eye.right * shake;
                _badge.transform.rotation = Quaternion.LookRotation(_badge.transform.position - eye.position);
                var scale = state.SpecialReady ? Pulse() : 1f;
                var reminderAge = (Time.time - _reminderAt) / ReminderTime;
                if (reminderAge < 1f) scale += Mathf.Sin(Mathf.PI * Ease(reminderAge)) * ReminderScale;
                _badge.transform.localScale = Vector3.one * (CanvasScale * scale);
            }
            _fill.color = color;
            _fill.fillAmount = state.SpecialReady ? 1f : _displayFill;
            _glow.enabled = state.SpecialReady;
            _button.text = state.SpecialActive ? state.SpecialRemaining.ToString("0.0") : Button;
            _button.fontSize = state.SpecialActive ? TimeFont : ButtonFont;
            _button.color = state.SpecialReady || state.SpecialActive ? UiPalette.Text : UiPalette.Alpha(UiPalette.Disabled, MutedAlpha);
            var showName = state.SpecialReady || state.SpecialActive;
            _name.text = showName ? PaintWeapons.SpecialName(state.Weapon) : "";
            _name.color = color;
            _name.rectTransform.anchoredPosition = Vector2.right * (1f - Ease((Time.time - _readyAt) / ShowTime)) * NameSlide;
            _percent.text = Time.time - _denyAt < PercentTime ? $"{state.Special:0}%" : "";
            _readyButton.text = Button;
            _readyName.text = PaintWeapons.SpecialName(state.Weapon);
            _readyName.color = _startText.color = color;
            if (eye == null) return;
            if (!_hasYaw) { _yaw = eye.eulerAngles.y; _hasYaw = true; }
            _yaw = Mathf.SmoothDampAngle(_yaw, eye.eulerAngles.y, ref _yawVelocity, YawFollow);
            var rotation = Quaternion.Euler(0f, _yaw, 0f);
            Notice(_readyCanvas, _readyGroup, _readyAt, ReadyHold, eye.position + rotation * Vector3.forward * ReadyDistance + Vector3.up * ReadyHeight, rotation);
            Notice(_startCanvas, _startGroup, _startAt, StartHold, eye.position + rotation * Vector3.forward * StartDistance, rotation);
        }

        private static void Notice(Canvas canvas, CanvasGroup group, float start, float hold, Vector3 position, Quaternion rotation)
        {
            var age = Time.time - start;
            canvas.enabled = !Desktop && age >= 0f && age < ShowTime + hold + HideTime;
            if (!canvas.enabled) return;
            canvas.transform.SetPositionAndRotation(position, rotation);
            canvas.transform.localScale = Vector3.one * CanvasScale * Mathf.LerpUnclamped(NoticeInitialScale, 1f, Back(age / ShowTime));
            group.alpha = Alpha(age, hold);
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        internal void DrawDesktop()
        {
            if (!Desktop || !_visible || State == null) return;
            if (_bannerStyle == null)
            {
                _bannerStyle = new GUIStyle(GUI.skin.label) { font = UiFeedback.Regular, alignment = TextAnchor.MiddleCenter, fontSize = DesktopFont, fontStyle = FontStyle.Bold };
                _noticeStyle = new GUIStyle(_bannerStyle) { fontSize = DesktopNoticeFont };
            }
            var state = State;
            var color = PaintPalette.Colors[state.ColorIndex];
            var rect = new Rect((Screen.width - BannerWidth) * 0.5f, Screen.height - BannerBottom - BannerHeight, BannerWidth, BannerHeight);
            var shakeAge = (Time.time - _denyAt) / ShakeTime;
            if (shakeAge < 1f) rect.x += Mathf.Sin(shakeAge * Mathf.PI * 6f) * (1f - Ease(shakeAge)) * 6f;
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            if (state.SpecialReady) GUIUtility.ScaleAroundPivot(Vector2.one * Pulse(), rect.center);
            GUI.color = UiPalette.OverlayStrong;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = state.SpecialReady ? color : UiPalette.Disabled;
            Border(rect);
            GUI.color = UiPalette.Text;
            var label = state.SpecialActive ? $"{PaintWeapons.SpecialName(state.Weapon)} {state.SpecialRemaining:0.0}초"
                : state.SpecialReady ? $"[G] {PaintWeapons.SpecialName(state.Weapon)} 준비!" : $"필살기 {state.Special:0}%";
            GUI.Label(new Rect(rect.x, rect.y + 3f, rect.width, 38f), label, _bannerStyle);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 8f, rect.yMax - 10f, (rect.width - 16f) * (state.SpecialReady ? 1f : _displayFill), 4f), Texture2D.whiteTexture);
            GUI.matrix = oldMatrix;
            var startAge = Time.time - _startAt;
            var readyAge = Time.time - _readyAt;
            var start = startAge < ShowTime + StartHold + HideTime;
            var age = start ? startAge : readyAge;
            var hold = start ? StartHold : ReadyHold;
            if (age >= 0f && age < ShowTime + hold + HideTime)
            {
                var noticeRect = new Rect(rect.x - 70f, rect.y - 90f, rect.width + 140f, 75f);
                GUIUtility.ScaleAroundPivot(Vector2.one * Mathf.LerpUnclamped(NoticeInitialScale, 1f, Back(age / ShowTime)), noticeRect.center);
                var alpha = Alpha(age, hold);
                GUI.color = UiPalette.Alpha(UiPalette.Bg, alpha * 0.9f);
                GUI.DrawTexture(noticeRect, Texture2D.whiteTexture);
                GUI.color = UiPalette.Alpha(color, alpha);
                GUI.Label(noticeRect, start ? _startText.text : $"필살기 준비!\n[G] {PaintWeapons.SpecialName(state.Weapon)}", _noticeStyle);
            }
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }

        private static void Border(Rect rect)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), Texture2D.whiteTexture);
        }
#endif

        private static float Alpha(float age, float hold)
            => age < ShowTime ? Ease(age / ShowTime) : 1f - Mathf.Pow(Mathf.Clamp01((age - ShowTime - hold) / HideTime), 3f);
        private static float Pulse() => 1f + (1f - Mathf.Cos(Time.time * Mathf.PI * 2f / PulsePeriod)) * 0.04f;
        private static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
        private static float Back(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + 2.70158f * t * t * t + 1.70158f * t * t;
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (_ringSprite != null) Destroy(_ringSprite);
            if (_diskSprite != null) Destroy(_diskSprite);
            if (_ringTexture != null) Destroy(_ringTexture);
            if (_diskTexture != null) Destroy(_diskTexture);
        }
    }
}
