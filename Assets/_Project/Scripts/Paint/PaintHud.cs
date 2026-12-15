using UnityEngine;
using UnityEngine.UI;
using Locomotion = JobExperienceWorld.Player.PlayerLocomotion;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 내 물감 놀이 HUD (소유자 기기만, 아레나 안에서만):
    ///   - VR: 총을 들지 않은 손(기본 왼손) 위에 작은 판 — HP 바, 잉크 바(내 색), 내 색이 칠한 %
    ///   - 데스크톱: 화면 왼쪽 아래 같은 내용 (OnGUI)
    ///   - 다운: 관전석으로 이동하기 전까지 눈앞 회색 판, 나와 관련된 다운 알림은 3초 표시
    ///   - 053a: 내 순위·1위와의 차이 줄(오르면 노랑+소리, 내려가면 빨강), 물감 폭풍 알림, 결과 때 내 순위·칭호
    /// PaintPlayerState가 만든다.
    /// </summary>
    public class PaintHud : MonoBehaviour
    {
        private const int ArrowSize = 32;
        private const float SupplyAlpha = 0.8f;
        private PaintPlayerState _state;
        private OVRCameraRig _rig;
        private Canvas _wrist;
        private RectTransform _hpFill;
        private RectTransform _inkFill;
        private Image _inkImage;
        private Text _info;
        private Text _inkLabel;
        private Image _supplyArrow;
        private Text _supplyText;
        private Texture2D _arrowTexture;
        private Sprite _arrowSprite;
        private PaintSpecialPrompt _specialPrompt;
        private Text _specialText;
        private RectTransform _specialFill;
        private Image _specialImage;
        private Canvas _downCanvas;
        private bool _inArena;
        private Canvas _feedCanvas;
        private Text _floatingFeed;
        private Text _detail;
        private Text _rankText;
        private readonly System.Collections.Generic.List<int> _counts = new();
        private string _rankLine = "";
        private int _rank;
        private float _rankFlashUntil;
        private bool _rankFlashUp;
        private string _feed, _reward;
        private float _feedUntil;
        private ArenaMatch.Phase _lastPhase;
        private int _lastSecond = -1;
        private bool _lastFeed;
        internal string Headline { get; private set; } = "";
        internal string Detail { get; private set; } = "";
        internal bool Compact { get; private set; }
        internal bool IsFeed { get; private set; }

        internal void ShowDown(PaintPlayerState other, bool scored, int coins, int special)
        {
            var name = other.NetPlayer != null ? other.NetPlayer.DisplayName : $"플레이어 {other.OwnerClientId}";
            _feed = scored ? $"{name} 다운!" : $"{name}에게 다운됐어요";
            _reward = coins > 0 ? $"코인 +{coins}" : "";
            if (special > 0) _reward += (_reward.Length > 0 ? "  ·  " : "") + $"필살기 +{special}%";
            _feedUntil = Time.time + 3f;
            _lastSecond = -1;
        }

        // 서버 시계로 판단해 중도 입장·관전석에서도 현재 단계만 보인다.
        private void UpdateBanner()
        {
            var match = ArenaMatch.Instance;
            var phase = match != null && match.IsSpawned ? match.CurrentPhase : ArenaMatch.Phase.Waiting;
            var seconds = phase == ArenaMatch.Phase.Waiting ? 0 : Mathf.CeilToInt(match.Remaining);
            var feed = Time.time < _feedUntil;
            if (!_inArena && !_state.IsDown)
            {
                _lastSecond = -1;
                Headline = Detail = "";
                _feedUntil = 0;
                return;
            }
            if (_lastSecond == seconds && _lastPhase == phase && _lastFeed == feed) return;
            _lastSecond = seconds;
            _lastPhase = phase;
            _lastFeed = feed;
            Compact = IsFeed = false;
            Detail = "";
            if (phase == ArenaMatch.Phase.Countdown)
            {
                Headline = $"준비   {Mathf.Max(1, seconds)}";
                Detail = "가장 넓게 칠한 색이 이겨요";
            }
            else if (phase == ArenaMatch.Phase.Results)
            {
                Headline = "경기 종료!";
                Detail = $"{match.Winner}\n{PersonalResult(match)}";
            }
            else if (phase == ArenaMatch.Phase.Playing && ArenaRules.IsStormNotice(true, match.Remaining))
            {
                Headline = "물감 폭풍!";
                Detail = "마지막 1분 · 칠하기 1.5배 · 잉크 2배";
            }
            else if (feed)
            {
                IsFeed = true;
                Headline = _feed;
                Detail = _reward;
            }
            else if (phase == ArenaMatch.Phase.Playing && seconds > ArenaMatch.RoundSeconds - 3)
            {
                Headline = "시작!";
                Detail = "우리 색으로 바닥과 벽을 칠해요";
            }
            else if (phase == ArenaMatch.Phase.Playing && seconds <= ArenaMatch.UrgentSeconds)
            {
                Headline = $"마지막 {Mathf.Max(1, seconds)}초!";
            }
            else
            {
                Compact = true;
                Headline = ArenaMatch.StatusText(out _);
            }
        }

        public static PaintHud Create(PaintPlayerState state)
        {
            var hud = new GameObject("PaintHud").AddComponent<PaintHud>();
            hud._state = state;
            hud._rig = FindAnyObjectByType<OVRCameraRig>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 손목 판 (0.16 m × 0.12 m)
            hud._wrist = NewCanvas("WristHud", hud.transform, new Vector2(800f, 600f), 0.0002f);
            var rect = (RectTransform)hud._wrist.transform;
            var background = Image(rect, new Color(0.08f, 0.1f, 0.14f, 0.85f));
            Anchor(background.rectTransform, Vector2.zero, Vector2.one);
            Label(rect, font, "HP", 60, new Vector2(0.04f, 0.76f), new Vector2(0.22f, 0.98f));
            hud._hpFill = Bar(rect, new Vector2(0.24f, 0.8f), new Vector2(0.96f, 0.94f), new Color(0.35f, 0.9f, 0.4f), out _);
            hud._inkLabel = Label(rect, font, "잉크", 52, new Vector2(0.04f, 0.54f), new Vector2(0.24f, 0.76f));
            hud._inkFill = Bar(rect, new Vector2(0.28f, 0.58f), new Vector2(0.91f, 0.72f), Color.white, out hud._inkImage);
            hud.BuildSupplyArrow(rect, font);
            hud._info = Label(rect, font, "", 50, new Vector2(0.04f, 0.35f), new Vector2(0.96f, 0.55f));
            hud._specialFill = Bar(rect, new Vector2(0.04f, 0.24f), new Vector2(0.7f, 0.32f), Color.white, out hud._specialImage);
            var specialBack = (RectTransform)hud._specialFill.parent;
            for (var i = 1; i <= 3; i++)
            {
                var tick = Image(specialBack, new Color(0.04f, 0.05f, 0.08f, 0.9f));
                Anchor(tick.rectTransform, new Vector2(i * 0.25f - 0.003f, 0f), new Vector2(i * 0.25f + 0.003f, 1f));
            }
            var specialBadge = Image(rect, new Color(0.04f, 0.05f, 0.08f, 0.9f));
            Anchor(specialBadge.rectTransform, new Vector2(0.72f, 0.19f), new Vector2(0.98f, 0.36f));
            hud._specialText = Label(specialBadge.rectTransform, font, "", 42, Vector2.zero, Vector2.one);
            hud._specialText.alignment = TextAnchor.MiddleCenter;
            hud._rankText = Label(rect, font, "", 54, new Vector2(0.04f, 0.01f), new Vector2(0.96f, 0.18f));
            hud._rankText.fontStyle = FontStyle.Bold;
            hud._feedCanvas = NewCanvas("DownFeed", hud.transform, new Vector2(1500f, 360f), 0.00042f);
            var feed = (RectTransform)hud._feedCanvas.transform;
            Anchor(Image(feed, new Color(0.047f, 0.055f, 0.071f, 0.86f)).rectTransform, Vector2.zero, Vector2.one);
            hud._floatingFeed = Label(feed, font, "", 108, Vector2.zero, Vector2.one);
            hud._floatingFeed.alignment = TextAnchor.MiddleCenter;
            hud._floatingFeed.fontStyle = FontStyle.Bold;
            hud._floatingFeed.supportRichText = false;
            hud._detail = Label(feed, font, "", 70, Vector2.zero, new Vector2(1f, 0.44f));
            hud._detail.alignment = TextAnchor.MiddleCenter;
            hud._feedCanvas.enabled = false;

            // 다운 화면: 눈앞 0.4 m에 회색 판
            hud._downCanvas = NewCanvas("DownOverlay", hud.transform, new Vector2(2000f, 1400f), 0.0005f);
            var downRect = (RectTransform)hud._downCanvas.transform;
            var grey = Image(downRect, new Color(0.15f, 0.15f, 0.18f, 0.7f));
            Anchor(grey.rectTransform, Vector2.zero, Vector2.one);
            var downText = Label(downRect, font, "다운!\n잠시 뒤 관전석으로 가요", 160, Vector2.zero, Vector2.one);
            downText.alignment = TextAnchor.MiddleCenter;
            downText.fontStyle = FontStyle.Bold;
            hud._downCanvas.enabled = false;
            return hud;
        }

        public void SetDown(bool down)
        {
            if (_downCanvas != null)
            {
                _downCanvas.enabled = down && _inArena;
            }
        }

        private void LateUpdate()
        {
            if (_state == null || _state.NetPlayer == null || _rig == null)
            {
                return;
            }

            var arena = PaintArena.Instance;
            var feet = _state.NetPlayer.Feet;
            _inArena = arena != null && feet != null && arena.Contains(feet.position);
            var desktop = Locomotion.Local != null && Locomotion.Local.IsDesktopMode;
            var eye = _rig.centerEyeAnchor;

            // 손목 판: 왼손 위에 띄우고 눈을 향하게 (데스크톱은 OnGUI로 대신)
            var showWrist = _inArena && !desktop;
            if (_wrist.enabled != showWrist)
            {
                _wrist.enabled = showWrist;
            }

            if (showWrist)
            {
                var hand = JobExperienceWorld.Player.ControlSettings.OffHandAnchor(_rig); // 총을 들지 않은 손
                _wrist.transform.position = hand.position + hand.up * 0.06f;
                _wrist.transform.rotation = Quaternion.LookRotation(_wrist.transform.position - eye.position);
            }

            _downCanvas.enabled = _state.IsDown && _inArena;
            if (_downCanvas.enabled)
            {
                _downCanvas.transform.SetPositionAndRotation(eye.position + eye.forward * 0.4f, eye.rotation);
            }

            UpdateBanner();
            _feedCanvas.enabled = !desktop && !Compact && Headline.Length > 0 && !_downCanvas.enabled;
            if (_feedCanvas.enabled)
            {
                if (_floatingFeed.text != Headline || _detail.text != Detail)
                {
                    _floatingFeed.text = Headline;
                    _floatingFeed.fontSize = IsFeed ? 78 : 108;
                    _floatingFeed.color = IsFeed ? Color.white : PointsFlashColor;
                    _detail.text = Detail;
                    _detail.color = IsFeed ? PointsFlashColor : Color.white;
                    Anchor(_floatingFeed.rectTransform, new Vector2(0f, Detail.Length > 0 ? 0.36f : 0f), Vector2.one);
                }
                _feedCanvas.transform.SetPositionAndRotation(eye.TransformPoint(new Vector3(0f, IsFeed ? -0.19f : 0.19f, 0.95f)), eye.rotation);
            }

            _hpFill.anchorMax = new Vector2(_state.Hp / (float)PaintPlayerState.MaxHp, 1f);
            _inkFill.anchorMax = new Vector2(_state.Ink / PaintPlayerState.MaxInk, 1f);
            _inkImage.color = PaintPalette.Colors[_state.ColorIndex];
            _inkLabel.text = "잉크";
            _supplyArrow.enabled = _state.OnOwnColor;
            _supplyArrow.color = PaintPalette.Colors[_state.ColorIndex];
            _supplyText.enabled = _state.OnOwnColor;
            _specialFill.anchorMax = new Vector2(SpecialFill(), 1f);
            _specialImage.color = PaintPalette.Colors[_state.ColorIndex];
            _specialText.text = _state.SpecialActive ? $"{_state.SpecialRemaining:0.0}초" : _state.SpecialReady
                ? $"{(JobExperienceWorld.Player.ControlSettings.LeftHanded ? "X" : "A")} 준비" : $"{_state.Special:0}%";
            _specialText.color = Color.white;
            _info.text = InfoText();
            _info.color = PointsFlashing ? PointsFlashColor : Color.white;
            UpdateRank();
            _rankText.text = _rankLine;
            _rankText.color = RankColor;
        }

        // 내 순위와 1위와의 차이 (053a). 진행 중 순위가 바뀌면 1초 강조 (오르면 노랑 + 소리, 내려가면 빨강).
        private static readonly Color RankDownColor = new Color(1f, 0.45f, 0.4f);
        private Color RankColor => Time.time < _rankFlashUntil ? (_rankFlashUp ? PointsFlashColor : RankDownColor) : Color.white;

        private void UpdateRank()
        {
            var turf = TurfManager.Instance;
            var match = ArenaMatch.Instance;
            var phase = match != null && match.IsSpawned ? match.CurrentPhase : ArenaMatch.Phase.Waiting;
            if (turf == null || phase == ArenaMatch.Phase.Countdown)
            {
                _rankLine = "";
                _rank = 0;
                return;
            }

            turf.CopyCounts(_counts);
            var rank = ArenaRules.Rank(_counts, _state.ColorIndex, out _);
            if (phase == ArenaMatch.Phase.Playing && _rank > 0 && rank > 0 && rank != _rank)
            {
                _rankFlashUp = rank < _rank;
                _rankFlashUntil = Time.time + 1f;
                if (_rankFlashUp && _inArena) PaintSfx.Instance?.Play2D(PaintSfx.Clip.HitConfirm, 0.5f);
            }

            _rank = rank;
            _rankLine = ArenaRules.RankText(_counts, _state.ColorIndex, turf.TotalCells);
        }

        // 결과 줄: "나 2위 · 빨강 18.5% · 다운 2 · 칠하기왕"
        private string PersonalResult(ArenaMatch match)
        {
            var turf = TurfManager.Instance;
            var line = "나 ";
            if (turf != null)
            {
                turf.CopyCounts(_counts);
                var rank = ArenaRules.Rank(_counts, _state.ColorIndex, out _);
                line += rank > 0 ? $"{rank}위 · {PaintPalette.Names[_state.ColorIndex]} {turf.Percent(_state.ColorIndex):0.0}%" : "칠한 곳 없음";
            }

            line += $" · 다운 {_state.Downs}";
            var titles = match.TitlesOf(_state.OwnerClientId);
            return titles.Length > 0 ? $"{line} · {titles}!" : line;
        }

        private float SpecialFill() => _state.SpecialActive
            ? Mathf.Clamp01(_state.SpecialRemaining / PaintWeapons.SpecialDuration(_state.Weapon))
            : _state.Special / PaintPlayerState.SpecialMax;

        // withRound: VR 손 위 판은 라운드 시간을 앞에 붙인다 (데스크톱은 화면 위에 따로)
        private string InfoText(bool withRound = true)
        {
            var turf = TurfManager.Instance;
            var percent = turf != null ? turf.Percent(_state.ColorIndex) : 0f;
            var gun = _state.GetComponent<PlayerPaintGun>();
            var charge = gun != null && gun.IsCooling ? " · 식는 중"
                : gun != null && gun.Charge > 0f ? $" · 충전 {gun.Charge * 100f:0}%" : "";
            var points = _state.PointsEarned;
            if (points > _shownPoints) _pointsFlashUntil = Time.time + PointsFlashSeconds; // 오르면 잠깐 노랗게
            _shownPoints = points;
            var earned = points > 0 ? $" · 코인 +{points}" : "";
            var round = withRound ? ArenaMatch.StatusText(out _) : "";
            if (round.Length > 0) round += " · ";
            return $"{round}{PaintWeapons.Get(_state.Weapon).Name}{charge} · {PaintPalette.Names[_state.ColorIndex]} {percent:0.0}%{earned}";
        }

        // 장식 포인트 (지시서 026): 이번 접속 동안 번 양, 오를 때 강조
        private const float PointsFlashSeconds = 1.5f;
        private static readonly Color PointsFlashColor = new Color(1f, 0.85f, 0.2f);
        private int _shownPoints;
        private float _pointsFlashUntil;
        private bool PointsFlashing => Time.time < _pointsFlashUntil;

#if UNITY_EDITOR || UNITY_STANDALONE
        private GUIStyle _rankStyle;

        private void OnGUI()
        {
            if (Locomotion.Local == null || !Locomotion.Local.IsDesktopMode || _state == null)
            {
                return;
            }

            if (_state.IsDown)
            {
                GUI.Label(new Rect(20f, Screen.height - 195f, 600f, 28f), "R: 부활 (자동 위치) · X: 아레나 나가기");
            }

            if (!_inArena)
            {
                return;
            }

            if (_specialPrompt == null) _specialPrompt = _state.GetComponentInChildren<PaintSpecialPrompt>();
            if (_specialPrompt != null) _specialPrompt.DrawDesktop();

            var y = Screen.height - 165;
            if (_rankLine.Length > 0)
            {
                GUI.Box(new Rect(10, y - 34, 340, 30), GUIContent.none);
                _rankStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                _rankStyle.normal.textColor = RankColor;
                GUI.Label(new Rect(20, y - 31, 320, 26), _rankLine, _rankStyle);
            }

            GUI.Box(new Rect(10, y, 340, 68), GUIContent.none);
            var info = InfoText(false);
            var previousColor = GUI.color;
            if (PointsFlashing) GUI.color = PointsFlashColor;
            GUI.Label(new Rect(20, y + 6, 320, 20), $"HP {_state.Hp}   잉크 {_state.Ink:0}{(_state.OnOwnColor ? "(보급 ×2)" : "")}   {info}");
            GUI.color = previousColor;
            DrawBar(new Rect(20, y + 30, 320, 12), _state.Hp / (float)PaintPlayerState.MaxHp, new Color(0.35f, 0.9f, 0.4f));
            DrawBar(new Rect(20, y + 48, 320, 12), _state.Ink / PaintPlayerState.MaxInk, PaintPalette.Colors[_state.ColorIndex]);
            if (_state.IsDown)
            {
                GUI.Label(new Rect(Screen.width / 2f - 160, Screen.height / 2f - 40, 400, 30), "다운! 잠시 뒤 관전석으로 가요");
            }
        }

        private static void DrawBar(Rect rect, float fill, Color color)
        {
            var previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
#endif

        private void BuildSupplyArrow(RectTransform parent, Font font)
        {
            _arrowTexture = new Texture2D(ArrowSize, ArrowSize, TextureFormat.RGBA32, false);
            _arrowTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[ArrowSize * ArrowSize];
            for (var y = 0; y < ArrowSize; y++)
            for (var x = 0; x < ArrowSize; x++)
            {
                var px = (x + 0.5f) / ArrowSize;
                var py = (y + 0.5f) / ArrowSize;
                var shaft = py <= 0.5f && Mathf.Abs(px - 0.5f) <= 0.12f;
                var triangle = py >= 0.4f && Mathf.Abs(px - 0.5f) < (1f - py) * 0.75f;
                pixels[y * ArrowSize + x] = shaft || triangle ? Color.white : Color.clear;
            }
            _arrowTexture.SetPixels(pixels);
            _arrowTexture.Apply(false, true);
            _arrowSprite = Sprite.Create(_arrowTexture, new Rect(0f, 0f, ArrowSize, ArrowSize), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
            _supplyArrow = Image(parent, Color.white);
            _supplyArrow.sprite = _arrowSprite;
            Anchor(_supplyArrow.rectTransform, new Vector2(0.92f, 0.6f), new Vector2(0.98f, 0.7f));
            _supplyText = Label(parent, font, "보급 중", 32, new Vector2(0.58f, 0.72f), new Vector2(0.91f, 0.8f));
            _supplyText.color = new Color(1f, 1f, 1f, SupplyAlpha);
            _supplyArrow.enabled = _supplyText.enabled = false;
        }

        private void OnDestroy()
        {
            if (_arrowSprite != null) Destroy(_arrowSprite);
            if (_arrowTexture != null) Destroy(_arrowTexture);
        }

        internal static Canvas NewCanvas(string name, Transform parent, Vector2 size, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * scale;
            return canvas;
        }

        private static RectTransform Bar(RectTransform parent, Vector2 min, Vector2 max, Color color, out Image fillImage)
        {
            var back = Image(parent, new Color(0f, 0f, 0f, 0.6f));
            Anchor(back.rectTransform, min, max);
            fillImage = Image(back.rectTransform, color);
            Anchor(fillImage.rectTransform, Vector2.zero, Vector2.one);
            return fillImage.rectTransform;
        }

        internal static Text Label(RectTransform parent, Font font, string content, int size, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            Anchor(text.rectTransform, min, max);
            return text;
        }

        internal static Image Image(RectTransform parent, Color color)
        {
            var go = new GameObject("Image", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
