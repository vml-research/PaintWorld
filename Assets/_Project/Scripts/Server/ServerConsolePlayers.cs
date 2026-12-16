using System;
using System.Collections.Generic;
using System.Linq;
using JobExperienceWorld.Paint;
using JobExperienceWorld.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace JobExperienceWorld.Server
{
    public partial class ServerConsole
    {
        private sealed class PlayerLine
        {
            public Row Row;
            public VisualElement Root, Details;
            public Label Id, Name, Zone, Ping, Hp, Reason;
            public Button Follow, Manage;
            public readonly Dictionary<ZoneKind, Button> Destinations = new Dictionary<ZoneKind, Button>();
        }

        // 접속 순서/필터가 달라져도 명령은 같은 접속 ID에만 보낸다.
        private readonly Dictionary<ulong, PlayerLine> _lines = new Dictionary<ulong, PlayerLine>();
        private readonly List<Button> _filters = new List<Button>();
        private readonly List<Button> _modes = new List<Button>();
        private ScrollView _players;
        private ulong? _expanded;
        private int _filter;
        private bool _showHistory;

        private static Button AddButton(VisualElement parent, string text, Action click, string style = "action")
        {
            var button = new Button(click) { text = text, enableRichText = false };
            button.AddToClassList(style);
            parent.Add(button);
            return button;
        }

        private static Label AddLabel(VisualElement parent, string style)
        {
            var label = new Label { enableRichText = false };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        private void BindPlayers()
        {
            _players = Find<ScrollView>("players");
            _lines.Clear();
            _filters.Clear();
            _modes.Clear();
            var zones = WorldZones.Instance?.Zones;
            for (var i = 0; i <= (zones?.Count ?? 0); i++)
            {
                var index = i;
                _filters.Add(AddButton(_root.Q("filters"), "", () => Filter(index), "choice"));
            }
            Btn("empty-action").clicked += () =>
            {
                if (_rows.Count == 0) SetPage(2);
                else Filter(0);
            };
            Btn("move-all").clicked += MoveAll;
            foreach (SpectatorMode mode in SpectatorDirector.Modes)
            {
                _modes.Add(AddButton(_root.Q("modes"), SpectatorDirector.ModeName(mode), () =>
                {
                    _director.SetMode(mode);
                    _nextRows = 0;
                }, "choice"));
            }
            Btn("next").clicked += _director.Next;
            _announcement = Find<TextField>("announcement");
            _announcement.maxLength = ServerMessages.MaxAnnouncementLength;
            _announcement.textEdition.placeholder = "모두에게 보낼 공지를 입력하세요";
            _announcement.RegisterValueChangedCallback(_ => UpdateSend());
            _announcement.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                evt.StopPropagation();
                Send();
            }, TrickleDown.TrickleDown);
            Btn("send").clicked += Send;
            Btn("history").clicked += () =>
            {
                _showHistory = !_showHistory;
                Show(_root.Q("sent"), _showHistory);
                Select(Btn("history"), _showHistory);
            };
            _showHistory = false;
            Btn("history").SetEnabled(false);
        }

        private void UpdateSend()
        {
            Text("length").text = $"{_announcement.value.Length} / {_announcement.maxLength}";
            Btn("send").SetEnabled(_rows.Count > 0 && !string.IsNullOrWhiteSpace(_announcement.value));
        }

        private void Send()
        {
            var message = _announcement.value.Trim();
            if (message.Length == 0 || _rows.Count == 0 || _confirmAction != null) return;
            // 마지막 접속자가 목록 갱신 사이에 나가면 전송하지 않고 입력 내용을 남긴다.
            RefreshRows();
            if (_rows.Count == 0)
            {
                RefreshPanel();
                return;
            }
            ServerMessages.SendAnnouncement(message);
            _announcement.value = "";
            Blur();
            var history = _root.Q("sent");
            if (history.childCount >= RecentAnnouncements) history.RemoveAt(history.childCount - 1);
            var line = new Label($"{DateTime.Now:HH:mm}    {message}") { enableRichText = false };
            line.AddToClassList("caption");
            line.AddToClassList("wrap");
            line.AddToClassList("space");
            history.Insert(0, line);
            Btn("history").SetEnabled(true);
            Btn("history").text = $"최근 공지  {history.childCount}";
        }

        private void Filter(int index)
        {
            _filter = index;
            _expanded = null;
            _players.scrollOffset = Vector2.zero;
            RefreshPlayers();
        }

        private void MoveAll()
        {
            RefreshRows();
            var targets = _rows.Where(r => r.CanMove && !r.InArenaRoom).Select(r => r.ClientId).ToArray();
            if (targets.Length == 0) return;
            var waiting = _rows.Count(r => !r.CanMove && !r.InArenaRoom);
            Confirm($"경기장 로비로 {targets.Length}명을 옮길까요?",
                $"목록 필터와 관계없이 전체 접속자가 대상입니다.\n이미 경기장에 있는 {_rows.Count(r => r.InArenaRoom)}명과 입장·부활 대기 중인 {waiting}명은 제외합니다.",
                $"{targets.Length}명 이동", () =>
                {
                    RefreshRows();
                    foreach (var row in _rows)
                        if (row.CanMove && !row.InArenaRoom && targets.Contains(row.ClientId))
                            ServerMessages.SendToArena(row.ClientId);
                }, false);
        }

        private PlayerLine CreateLine(ulong id)
        {
            var line = new PlayerLine { Root = new VisualElement() };
            _players.Add(line.Root);
            var summary = new VisualElement();
            summary.AddToClassList("line");
            summary.AddToClassList("player");
            line.Root.Add(summary);
            line.Id = AddLabel(summary, "id");
            line.Id.text = $"#{id}";
            line.Name = AddLabel(summary, "who");
            line.Zone = AddLabel(summary, "zone");
            line.Ping = AddLabel(summary, "ping");
            line.Hp = AddLabel(summary, "hp");
            line.Follow = AddButton(summary, "보기", () =>
            {
                if (line.Row.Player == null || !line.Row.Player.IsSpawned) return;
                _director.SetMode(SpectatorMode.Off);
                _camera.Follow(line.Row.Player);
                _nextRows = 0;
            });
            line.Manage = AddButton(summary, "관리", () =>
            {
                _expanded = _expanded == id ? null : (ulong?)id;
                RefreshPlayers();
                if (_expanded == id) _players.schedule.Execute(() => _players.ScrollTo(line.Root)).ExecuteLater(32);
            });

            line.Details = new VisualElement();
            line.Details.AddToClassList("expanded");
            line.Root.Add(line.Details);
            var actions = new VisualElement();
            actions.AddToClassList("line");
            line.Details.Add(actions);
            AddLabel(actions, "soft").text = "이동";
            var zones = WorldZones.Instance?.Zones;
            for (var i = 0; i < (zones?.Count ?? 0); i++)
            {
                var kind = zones[i].Kind;
                line.Destinations[kind] = AddButton(actions, WorldZones.Label(kind), () =>
                {
                    if (!line.Row.CanMove) return;
                    if (kind == ZoneKind.Plaza) ServerMessages.SendToPlaza(id);
                    else ServerMessages.SendToZone(id, kind);
                });
            }
            var gap = new VisualElement();
            gap.AddToClassList("grow");
            actions.Add(gap);
            AddButton(actions, "퇴장", () =>
            {
                var name = line.Row.Player != null ? line.Row.Player.DisplayName : "입장 중";
                Confirm($"접속자 #{id} 퇴장", $"{name} 님의 연결을 끊을까요?\n다시 입장하려면 해당 기기에서 앱을 다시 켜야 합니다.",
                    "퇴장시키기", () =>
                    {
                        var manager = NetworkManager.Singleton;
                        if (manager != null && manager.IsServer && manager.ConnectedClients.ContainsKey(id))
                            ServerMessages.Kick(id);
                    });
            }).AddToClassList("danger");
            line.Reason = AddLabel(line.Details, "caption");
            line.Reason.AddToClassList("space");
            return line;
        }

        private void RefreshPlayers()
        {
            var zones = WorldZones.Instance?.Zones;
            var counts = new int[_filters.Count];
            foreach (var id in _lines.Keys.Where(id => !_rows.Any(r => r.ClientId == id)).ToArray())
            {
                _lines[id].Root.RemoveFromHierarchy();
                _lines.Remove(id);
                if (_expanded == id) _expanded = null;
            }

            counts[0] = _rows.Count;
            foreach (var row in _rows)
            {
                if (!_lines.TryGetValue(row.ClientId, out var line))
                    _lines.Add(row.ClientId, line = CreateLine(row.ClientId));
                line.Row = row;
                var matches = _filter == 0;
                for (var i = 1; i < counts.Length; i++)
                {
                    if (row.Zone == "-" || row.Kind != zones[i - 1].Kind) continue;
                    counts[i]++;
                    if (_filter == i) matches = true;
                }
                Show(line.Root, matches);
                if (matches) UpdateLine(line);
            }
            for (var i = 0; i < counts.Length; i++)
            {
                var name = i == 0 ? "전체" : WorldZones.Label(zones[i - 1].Kind);
                _filters[i].text = $"{name}   {counts[i]}";
                Select(_filters[i], i == _filter);
            }

            var empty = counts[_filter] == 0;
            Show(_players, !empty);
            Show(_root.Q("empty"), empty);
            if (empty)
            {
                var none = _rows.Count == 0;
                Text("empty-title").text = none ? "아직 접속한 사람이 없습니다" : "이 구역에 접속자가 없습니다";
                Text("empty-note").text = none ? "참가자가 월드에 들어오면 여기에 표시됩니다." : "다른 구역을 선택하거나 전체 명단을 확인하세요.";
                Btn("empty-action").text = none ? "서버 관리 열기" : "전체 보기";
            }
            var total = _rows.Count(r => r.CanMove && !r.InArenaRoom);
            Btn("move-all").text = $"모두 경기장으로   {total}명";
            Btn("move-all").SetEnabled(total > 0);
            for (var i = 0; i < _modes.Count; i++) Select(_modes[i], SpectatorDirector.Modes[i] == _director.Mode);
            Btn("next").SetEnabled(_director.Mode != SpectatorMode.Off && _director.CandidateCount > 0);
            var target = _camera.Target;
            Text("target").text = target != null ? $"관전 중    #{target.OwnerClientId}   {target.DisplayName}"
                : _director.Mode == SpectatorMode.Off ? "자유 카메라    오른쪽 드래그로 회전   ·   WASD 이동   ·   Q / E 높이"
                : "관전할 사람이 없어 전경을 보여주고 있습니다.";
            UpdateSend();
        }

        private void UpdateLine(PlayerLine line)
        {
            var row = line.Row;
            var p = row.Player;
            var number = p != null && p.CharacterId > 0 ? $"{p.CharacterId}번" : "—";
            line.Name.text = p == null ? "입장 중" : p.DisplayName == number ? number : $"{number}  {p.DisplayName}";
            line.Zone.text = row.Zone;
            line.Ping.text = $"{row.Rtt} ms";
            var paint = row.Paint;
            line.Hp.enableRichText = true;
            line.Hp.text = "—";
            if (row.InArena && paint != null)
            {
                var color = PaintPalette.Colors[Mathf.Clamp(paint.ColorIndex, 0, PaintPalette.Count - 1)];
                line.Hp.text = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>●</color> {(paint.IsDown ? "다운" : paint.Hp.ToString())}";
            }
            var watching = p != null && _camera.Target == p;
            line.Follow.SetEnabled(p != null && p.IsSpawned);
            line.Follow.text = watching ? "관전 중" : "보기";
            Select(line.Follow, watching);
            var expanded = row.ClientId == _expanded;
            Show(line.Details, expanded);
            Select(line.Manage, expanded);
            line.Manage.text = expanded ? "닫기" : "관리";
            if (!expanded) return;
            foreach (var pair in line.Destinations)
                pair.Value.SetEnabled(row.CanMove && (pair.Key == ZoneKind.Plaza || pair.Key != row.Kind));
            Show(line.Reason, !row.CanMove);
            line.Reason.text = paint != null && paint.IsDown ? "부활 후 이동할 수 있습니다." : "입장 후 이동할 수 있습니다.";
        }
    }
}
