using System.Collections.Generic;
using System.Linq;
using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 관전 화면 자막 (지시서 018, UI Toolkit): 관제 패널을 Tab으로 숨기면 보인다.
    /// 왼쪽 위 모드 칩, 오른쪽 위 킬 알림(최대 3줄, 4초), 왼쪽 아래 지금 보는 사람 카드, 오른쪽 아래 경기장 점수(상위 5색).
    /// 글자는 0.25초마다 바뀐 것만 고친다. 색·크기는 Tokens.uss / Spectator.uss에 있고, 여기서는 클래스만 바꾼다(물감 색은 데이터라 예외).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class SpectatorView : MonoBehaviour
    {
        private const string PanelSettingsPath = "Spectator/SpectatorPanelSettings", TreePath = "Spectator/Spectator";
        private const float Refresh = 0.25f, FeedSeconds = 4f, FeedFadeMs = 350;
        private const int ScoreRows = 5, FeedRows = 3, LowHp = 40, CriticalHp = 20;

        private class ScoreRow
        {
            public VisualElement Root, Swatch;
            public Label Color, Percent, Names;
        }

        private class FeedItem
        {
            public VisualElement Root, Swatch;
            public Label Attacker, Victim, Weapon;
            public IVisualElementScheduledItem Hide;
        }

        private SpectatorDirector _director;
        private ServerObserverCamera _camera;
        private bool _visible;

        private VisualElement _root, _chip, _card, _stripe, _swatch, _hpFill, _timer, _timerFill, _score, _feed;
        private Label _scoreTitle, _modeLabel, _empty, _name, _id, _colorLabel, _downs, _zone;
        private readonly List<ScoreRow> _scoreRows = new List<ScoreRow>();
        private readonly List<FeedItem> _feedItems = new List<FeedItem>();
        private readonly List<(int color, float percent)> _ranking = new List<(int, float)>();

        private float _nextRefresh;
        private NetworkPlayer _shown;
        // 바뀐 것만 고치려고 마지막으로 넣은 값을 기억한다
        private string _lastName, _lastId, _lastMode, _lastEmpty, _lastZone, _lastColor, _lastDowns, _lastScore;
        private int _lastHp = -1, _lastStripe = -2, _lastCardState = -1;

        public static SpectatorView Create(Transform parent, SpectatorDirector director, ServerObserverCamera camera)
        {
            var panelSettings = Resources.Load<PanelSettings>(PanelSettingsPath);
            var tree = Resources.Load<VisualTreeAsset>(TreePath);
            if (panelSettings == null || tree == null)
            {
                Debug.LogWarning($"[SpectatorView] Resources/{PanelSettingsPath} 또는 {TreePath}가 없어 관전 자막을 띄우지 않습니다.");
                return null;
            }

            var go = new GameObject("SpectatorView");
            go.SetActive(false); // UIDocument가 설정을 다 받은 뒤 켜지게
            go.transform.SetParent(parent, false);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = tree;
            var view = go.AddComponent<SpectatorView>();
            view._director = director;
            view._camera = camera;
            go.SetActive(true);
            return view;
        }

        /// <summary>관제 패널이 숨으면 true.</summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                _root?.EnableInClassList("spectator--hidden", !value);
            }
        }

        private void OnEnable()
        {
            // UIDocument는 꺼졌다 켜지면 트리를 새로 만든다 → 요소는 여기서 다시 찾는다
            var root = GetComponent<UIDocument>().rootVisualElement;
            _root = root.Q<VisualElement>("spectator");
            _root.parent?.AddToClassList("spectator-host"); // TemplateContainer가 화면을 채우게
            _chip = root.Q<VisualElement>("mode-chip");
            _modeLabel = root.Q<Label>("mode-label");
            _feed = root.Q<VisualElement>("feed");
            _empty = root.Q<Label>("empty");
            _card = root.Q<VisualElement>("card");
            _stripe = root.Q<VisualElement>("card-stripe");
            _name = root.Q<Label>("card-name");
            _id = root.Q<Label>("card-id");
            _swatch = root.Q<VisualElement>("card-swatch");
            _colorLabel = root.Q<Label>("card-color");
            _hpFill = root.Q<VisualElement>("card-hp-fill");
            _downs = root.Q<Label>("card-downs");
            _zone = root.Q<Label>("card-zone");
            _timerFill = root.Q<VisualElement>("timer-fill");
            _timer = _timerFill?.parent;
            _score = root.Q<VisualElement>("score");
            _scoreTitle = root.Q<Label>("score-title");

            BuildScoreRows(root.Q<VisualElement>("score-rows"));
            BuildFeed();
            root.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore); // 관찰 카메라 마우스를 막지 않는다
            _hpFill.usageHints = UsageHints.DynamicTransform;
            _timerFill.usageHints = UsageHints.DynamicTransform;

            _lastName = _lastId = _lastMode = _lastEmpty = _lastZone = _lastColor = _lastDowns = _lastScore = null;
            _lastHp = -1;
            _lastStripe = -2;
            _lastCardState = -1;
            _shown = null;
            _card.AddToClassList("spectator__card--hidden");
            Visible = _visible;
            PaintPlayerState.Downed += OnDowned;
        }

        private void OnDisable() => PaintPlayerState.Downed -= OnDowned;

        private void BuildScoreRows(VisualElement container)
        {
            _scoreRows.Clear();
            container.Clear();
            for (var i = 0; i < ScoreRows; i++)
            {
                var row = new ScoreRow { Root = new VisualElement(), Swatch = new VisualElement(), Color = new Label(), Percent = new Label(), Names = new Label() };
                row.Root.AddToClassList("spectator__score-row");
                row.Swatch.AddToClassList("spectator__score-swatch");
                row.Color.AddToClassList("spectator__score-color");
                row.Percent.AddToClassList("spectator__score-percent");
                row.Names.AddToClassList("spectator__score-names");
                row.Root.Add(row.Swatch);
                row.Root.Add(row.Color);
                row.Root.Add(row.Percent);
                row.Root.Add(row.Names);
                container.Add(row.Root);
                _scoreRows.Add(row);
            }
        }

        private void BuildFeed()
        {
            _feedItems.Clear();
            _feed.Clear();
            for (var i = 0; i < FeedRows; i++)
            {
                var item = new FeedItem { Root = new VisualElement(), Swatch = new VisualElement(), Attacker = new Label(), Victim = new Label(), Weapon = new Label() };
                var arrow = new Label("▶");
                item.Root.AddToClassList("spectator__feed-item");
                item.Swatch.AddToClassList("spectator__feed-swatch");
                item.Attacker.AddToClassList("spectator__feed-name");
                arrow.AddToClassList("spectator__feed-arrow");
                item.Victim.AddToClassList("spectator__feed-name");
                item.Weapon.AddToClassList("spectator__feed-weapon");
                item.Root.Add(item.Swatch);
                item.Root.Add(item.Attacker);
                item.Root.Add(arrow);
                item.Root.Add(item.Victim);
                item.Root.Add(item.Weapon);
                item.Root.style.display = DisplayStyle.None;
                _feed.Add(item.Root);
                _feedItems.Add(item);
            }
        }

        private void Update()
        {
            if (_root == null || _director == null)
            {
                return;
            }

            // 남은 시간 띠: 크기(scale)만 바꾼다 — 레이아웃을 다시 계산하지 않게
            _timerFill.style.scale = new Scale(new Vector3(_director.Remaining01, 1f, 1f));

            var now = Time.unscaledTime;
            if (now < _nextRefresh)
            {
                return;
            }

            _nextRefresh = now + Refresh;
            RefreshChip();
            RefreshCard();
            RefreshScore();
        }

        private void RefreshChip()
        {
            var mode = _director.Mode;
            var race = mode == SpectatorMode.Race && JobExperienceWorld.Race.RaceParty.Instance != null
                ? JobExperienceWorld.Race.RaceParty.Instance.SpectatorStatus() : "";
            var modeText = mode == SpectatorMode.Off ? "" : race.Length > 0 ? $"레이스 관전 · {race}" : $"{SpectatorDirector.ModeName(mode)} 관전";
            if (modeText != _lastMode)
            {
                _lastMode = modeText;
                _modeLabel.text = modeText;
                _chip.EnableInClassList("spectator__chip--hidden", mode == SpectatorMode.Off);
            }

            var emptyText = mode == SpectatorMode.Off || _director.CandidateCount > 0 ? ""
                : mode == SpectatorMode.Arena ? "경기장에 아무도 없어요"
                : mode == SpectatorMode.Plaza ? "광장에 아무도 없어요"
                : mode == SpectatorMode.Race ? "레이스 방에 아무도 없어요"
                : "아직 들어온 사람이 없어요";
            if (emptyText != _lastEmpty)
            {
                _lastEmpty = emptyText;
                _empty.text = emptyText;
                _empty.EnableInClassList("spectator__empty--hidden", emptyText.Length == 0);
            }

            _timer.EnableInClassList("spectator__timer--hidden", _director.Current == null);
        }

        private void RefreshCard()
        {
            // 자동 관전이 꺼져 있으면 운영자가 [보기]로 따라가는 사람
            var player = _director.Current != null ? _director.Current : _camera != null ? _camera.Target : null;
            if (player != null && (!player.IsSpawned || player.Feet == null))
            {
                player = null;
            }

            if (player != _shown)
            {
                _shown = player;
                _card.RemoveFromClassList("spectator__card--shown");
                _card.EnableInClassList("spectator__card--hidden", player == null);
                if (player != null)
                {
                    // 생성·표시된 다음 프레임에 클래스를 붙여야 전환이 돈다
                    _card.schedule.Execute(() => _card.AddToClassList("spectator__card--shown"));
                }
            }

            if (player == null)
            {
                return;
            }

            var paint = player.GetComponent<PaintPlayerState>();
            var zone = WorldZones.Instance != null ? WorldZones.Instance.KindAt(player.Feet.position) : ZoneKind.Plaza;
            var inArena = PaintArena.Instance != null && PaintArena.Instance.Contains(player.Feet.position);
            var down = paint != null && paint.IsDown;

            SetText(_name, PlayerLabel(player), ref _lastName);
            SetText(_id, $"#{player.OwnerClientId}", ref _lastId);
            SetText(_zone, zone != ZoneKind.Arena ? WorldZones.Label(zone) : inArena ? "경기장" : down ? "경기장 관전석" : "경기장 로비", ref _lastZone);

            var cardState = down ? 2 : inArena && paint != null ? 1 : 0;
            if (cardState != _lastCardState)
            {
                _lastCardState = cardState;
                _card.EnableInClassList("spectator__card--down", cardState == 2);
                _card.EnableInClassList("spectator__card--outside", cardState == 0);
            }

            // 왼쪽 띠: 경기장 방 안이면 그 사람 물감 색, 밖이면 기본(흰색)
            var stripe = zone == ZoneKind.Arena && paint != null ? ClampColor(paint.ColorIndex) : -1;
            if (stripe != _lastStripe)
            {
                _lastStripe = stripe;
                _stripe.style.backgroundColor = stripe >= 0 ? new StyleColor(PaintPalette.Colors[stripe]) : new StyleColor(StyleKeyword.Null);
            }

            if (cardState != 1)
            {
                return;
            }

            var color = ClampColor(paint.ColorIndex);
            if (SetText(_colorLabel, PaintPalette.Names[color], ref _lastColor))
            {
                _swatch.style.backgroundColor = PaintPalette.Colors[color];
            }

            SetText(_downs, $"다운시킨 수 {paint.Downs}", ref _lastDowns);
            if (paint.Hp != _lastHp)
            {
                _lastHp = paint.Hp;
                _hpFill.style.scale = new Scale(new Vector3(Mathf.Clamp01(paint.Hp / (float)PaintPlayerState.MaxHp), 1f, 1f));
                _hpFill.EnableInClassList("spectator__hp-fill--low", paint.Hp <= LowHp && paint.Hp > CriticalHp);
                _hpFill.EnableInClassList("spectator__hp-fill--critical", paint.Hp <= CriticalHp);
            }
        }

        private void RefreshScore()
        {
            var turf = TurfManager.Instance;
            var current = _shown;
            var arenaView = _director.Mode == SpectatorMode.Arena
                            || (current != null && WorldZones.Instance != null && WorldZones.Instance.KindAt(current.Feet.position) == ZoneKind.Arena);
            _ranking.Clear();
            if (arenaView && turf != null && turf.IsSpawned)
            {
                for (var color = 0; color < PaintPalette.Count; color++)
                {
                    var percent = turf.Percent(color);
                    if (percent > 0f)
                    {
                        _ranking.Add((color, percent));
                    }
                }

                _ranking.Sort((a, b) => b.percent.CompareTo(a.percent));
            }

            // 라운드 남은 시간 (지시서 023)
            var round = arenaView ? ArenaMatch.StatusText(out _) : "";
            var title = round.Length > 0 ? $"경기장 점수 · {round}" : "경기장 점수";
            var players = AllPlayers().ToList();
            var key = title + "|" + string.Join("|", _ranking.Take(ScoreRows).Select(r => $"{r.color}:{r.percent:0}:{NamesFor(players, r.color)}"));
            if (key == _lastScore)
            {
                return;
            }

            _lastScore = key;
            if (_scoreTitle != null) _scoreTitle.text = title;
            _score.EnableInClassList("spectator__score--hidden", _ranking.Count == 0 && round.Length == 0);
            for (var i = 0; i < _scoreRows.Count; i++)
            {
                var row = _scoreRows[i];
                var has = i < _ranking.Count;
                row.Root.EnableInClassList("spectator__score-row--hidden", !has);
                if (!has)
                {
                    continue;
                }

                var (color, percent) = _ranking[i];
                row.Swatch.style.backgroundColor = PaintPalette.Colors[color];
                row.Color.text = PaintPalette.Names[color];
                row.Percent.text = $"{percent:0}%";
                row.Names.text = NamesFor(players, color);
            }
        }

        private void OnDowned(PaintPlayerState attacker, PaintPlayerState victim, PaintWeaponType weapon)
        {
            if (_feed == null || attacker == null || victim == null)
            {
                return;
            }

            // 가장 오래된 줄을 다시 써서 맨 위에 올린다
            var item = _feedItems[_feedItems.Count - 1];
            _feedItems.RemoveAt(_feedItems.Count - 1);
            _feedItems.Insert(0, item);
            item.Hide?.Pause();

            var attackerPlayer = attacker.GetComponent<NetworkPlayer>();
            var victimPlayer = victim.GetComponent<NetworkPlayer>();
            item.Swatch.style.backgroundColor = PaintPalette.Colors[ClampColor(attacker.ColorIndex)];
            item.Attacker.text = attackerPlayer != null ? Tagged(attackerPlayer) : "?";
            item.Victim.text = victimPlayer != null ? Tagged(victimPlayer) : "?";
            item.Weapon.text = PaintWeapons.Get(weapon).Name;

            item.Root.style.display = DisplayStyle.Flex;
            item.Root.RemoveFromClassList("spectator__feed-item--in");
            item.Root.RemoveFromClassList("spectator__feed-item--out");
            item.Root.SendToBack(); // 첫 자식 = 맨 위 줄
            item.Root.schedule.Execute(() => item.Root.AddToClassList("spectator__feed-item--in"));
            item.Hide = item.Root.schedule.Execute(() =>
            {
                item.Root.AddToClassList("spectator__feed-item--out");
                item.Hide = item.Root.schedule.Execute(() => item.Root.style.display = DisplayStyle.None).StartingIn((long)FeedFadeMs);
            }).StartingIn((long)(FeedSeconds * 1000f));
        }

        private static bool SetText(Label label, string text, ref string last)
        {
            if (text == last)
            {
                return false;
            }

            last = text;
            label.text = text;
            return true;
        }

        private static int ClampColor(int index) => Mathf.Clamp(index, 0, PaintPalette.Count - 1);

        /// <summary>"7번 민수" (별명이 없으면 "7번", 캐릭터가 없으면 "플레이어 N").</summary>
        private static string PlayerLabel(NetworkPlayer player)
        {
            var name = player.DisplayName;
            return player.CharacterId > 0 && name != $"{player.CharacterId}번" ? $"{player.CharacterId}번 {name}" : name;
        }

        private static IEnumerable<(NetworkPlayer player, PaintPlayerState paint)> AllPlayers()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                yield break;
            }

            foreach (var client in manager.ConnectedClientsList)
            {
                if (client.PlayerObject != null && client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player)
                                                && client.PlayerObject.TryGetComponent<PaintPlayerState>(out var paint))
                {
                    yield return (player, paint);
                }
            }
        }

        private static string NamesFor(List<(NetworkPlayer player, PaintPlayerState paint)> players, int color) =>
            string.Join(" · ", players.Where(p => p.paint.ColorIndex == color).Select(p => Tagged(p.player)));

        /// <summary>"민수 #3": 별명이 겹칠 수 있어 접속 번호(관제 패널 id)를 붙인다.</summary>
        private static string Tagged(NetworkPlayer player) => $"{player.DisplayName} #{player.OwnerClientId}";
    }
}
