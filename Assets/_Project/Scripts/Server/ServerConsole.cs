using JobExperienceWorld.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace JobExperienceWorld.Server
{
    /// <summary>창 모드 서버의 관제 패널. Tab을 누르면 관전 자막만 보인다.</summary>
    public partial class ServerConsole : MonoBehaviour
    {
        private const float RowRefresh = 0.5f, HiddenHintSeconds = 3f;
        private const int MaxLogLines = 200, MaxLogChars = 12000, RecentAnnouncements = 3;

        private struct Row
        {
            public ulong ClientId;
            public NetworkPlayer Player;
            public PaintPlayerState Paint;
            public string Zone;
            public ulong Rtt;
            public bool InArena;
            public bool InArenaRoom;
            public ZoneKind Kind;
            public bool CanMove => Player != null && Player.IsSpawned && Paint != null && Paint.IsSpawned && !Paint.IsDown;
        }

        private readonly struct LogLine
        {
            public readonly string Text;
            public readonly LogType Type;
            public LogLine(string text, LogType type) { Text = text; Type = type; }
        }

        private ServerObserverCamera _camera;
        private SpectatorDirector _director;
        private SpectatorView _view;
        private float _hintUntil;
        private CharacterServerProcess _characterServer;
        private int _httpPort;
        private bool _visible = true;

        private readonly List<Row> _rows = new List<Row>();
        private float _nextRows;
        private int _frames;
        private float _fpsStart, _fps;
        private long _memory;
        private System.Diagnostics.Process _self;
        private string _lanIps = "";

        private readonly object _logLock = new object();
        private readonly Queue<LogLine> _pendingLogs = new Queue<LogLine>();
        private readonly List<LogLine> _logs = new List<LogLine>();
        private string _gameLogText = "";

        private UIDocument _document;
        private PanelSettings _settings;
        private Camera _observer;
        private VisualElement _root, _panel, _nav, _pages, _hint;
        private int _page;
        private Action _confirmAction;
        private bool _characterLog, _autoScroll = true;
        private string _shownLog;
        private ScrollView _logScroll;
        private TextField _announcement, _directory;

        public static ServerConsole Create(int httpPort)
        {
            var console = new GameObject("ServerConsole").AddComponent<ServerConsole>();
            console._httpPort = httpPort;
            console._camera = ServerObserverCamera.Create();
            console._director = SpectatorDirector.Create(console.gameObject, console._camera);
            console._view = SpectatorView.Create(console.transform, console._director, console._camera);
            var control = !Application.isEditor; // 에디터는 Server Control 창이 프로세스를 관리한다 (8081 충돌 방지)
            var autoStart = !Environment.GetCommandLineArgs().Any(a => string.Equals(a, "-noCharacterServer", StringComparison.OrdinalIgnoreCase));
            console._characterServer = new CharacterServerProcess(httpPort, control, autoStart);
            console._observer = console._camera.GetComponent<Camera>();
            console.CreatePanel();
            return console;
        }

        private void OnEnable() => Application.logMessageReceivedThreaded += OnLog;

        private void OnDisable() => Application.logMessageReceivedThreaded -= OnLog;

        private void Start()
        {
            Application.targetFrameRate = 60;
            _fpsStart = Time.unscaledTime;
            _self = System.Diagnostics.Process.GetCurrentProcess();
            _lanIps = string.Join(", ", GetLanIps());
            Debug.Log($"[ServerConsole] 관제 시작 · 캐릭터 서버 폴더 {(_characterServer.IsServerDirValid ? _characterServer.ServerDir : "(못 찾음)")}");
        }

        private void OnApplicationQuit() => _characterServer?.Dispose();

        private void OnDestroy()
        {
            _characterServer?.Dispose();
            _self?.Dispose();
            if (_settings != null) Destroy(_settings);
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            // 다른 스레드에서도 불린다: 큐에만 넣고 그리기는 메인 스레드에서
            lock (_logLock)
            {
                _pendingLogs.Enqueue(new LogLine(message, type));
                while (_pendingLogs.Count > MaxLogLines)
                {
                    _pendingLogs.Dequeue();
                }
            }
        }

        private void CreatePanel()
        {
            // 관전 해상도 설정을 복제해 입력 필드와 스크롤바의 기본 테마를 이 창에만 적용한다.
            _settings = Instantiate(Resources.Load<PanelSettings>("Spectator/SpectatorPanelSettings"));
            // 와이드 모니터에서도 공지 이력과 접속자 목록이 함께 들어갈 높이를 확보한다.
            _settings.match = 1f;
            _settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("ServerConsole/ConsoleTheme");
            _settings.sortingOrder++;
            var host = new GameObject("ConsolePanel");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            _document = host.AddComponent<UIDocument>();
            _document.panelSettings = _settings;
            _document.visualTreeAsset = Resources.Load<VisualTreeAsset>("ServerConsole/ServerConsole");
            host.SetActive(true);

            // World에 VR 입력 모듈이 남아 있다면 서버에서만 마우스·키보드 입력을 사용한다.
            var events = FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (events != null)
            {
                foreach (var module in events.GetComponents<UnityEngine.EventSystems.BaseInputModule>())
                    module.enabled = false;
                if (!events.TryGetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(out var input))
                    input = events.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                input.enabled = true;
                // WASD는 관찰 카메라에만 전달하고, 공지 Enter는 입력창에서 한 번만 처리한다.
                events.sendNavigationEvents = false;
            }
        }

        private T Find<T>(string name) where T : VisualElement => _root.Q<T>(name);
        private Label Text(string name) => Find<Label>(name);
        private Button Btn(string name) => Find<Button>(name);
        private static void Show(VisualElement element, bool show) => element.EnableInClassList("hidden", !show);
        private static void Select(VisualElement element, bool selected) => element.EnableInClassList("selected", selected);

        private void BindPanel()
        {
            _root = _document.rootVisualElement;
            _root.AddToClassList("console-host");
            _root.pickingMode = PickingMode.Ignore;
            _panel = _root.Q("panel");
            _hint = Text("hint");
            _nav = _root.Q("nav");
            _pages = _root.Q("pages");
            // 별명·페이로드·파일 경로에 들어 있는 태그는 일반 텍스트로 표시한다.
            _root.Query<Label>().ForEach(label => label.enableRichText = false);
            _root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Tab) evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            for (var i = 0; i < _nav.childCount; i++)
            {
                var index = i;
                ((Button)_nav[i]).clicked += () => SetPage(index);
            }

            Btn("watch").clicked += TogglePanel;
            Btn("cancel").clicked += CancelConfirm;
            Btn("confirm").clicked += () =>
            {
                var action = _confirmAction;
                CancelConfirm();
                action?.Invoke();
                _nextRows = 0;
            };
            BindPlayers();
            BindMatches();
            BindServer();
            BindUpdate();
            BindQuest();
            BindLogs();
            CancelConfirm();
            SetPage(_page);
            Show(_panel, _visible);
        }

        private void SetPage(int index)
        {
            _page = index;
            for (var i = 0; i < _nav.childCount; i++)
            {
                Select(_nav[i], i == index);
                Show(_pages[i], i == index);
            }
            _nextRows = 0;
        }

        private void TogglePanel()
        {
            if (_confirmAction != null) return;
            Blur();
            _visible = !_visible;
            Show(_panel, _visible);
            if (_view != null) _view.Visible = !_visible;
            _hintUntil = _visible ? 0f : Time.unscaledTime + HiddenHintSeconds;
            _nextRows = 0;
            UpdateViewport();
        }

        private void Blur() => _root.focusController?.focusedElement?.Blur();

        private void UpdateViewport()
        {
            // 패널 옆에 남은 영역 한가운데 관전 대상이 오도록 한다.
            var width = _root.worldBound.width;
            var fraction = _visible && width > 0 ? Mathf.Clamp01(_panel.worldBound.width / width) : 0f;
            var viewport = fraction < 1f ? new Rect(fraction, 0, 1 - fraction, 1) : new Rect(0, 0, 1, 1);
            if (_observer.rect != viewport) _observer.rect = viewport;
            _camera.BlockedArea = new Rect(0, 0, _confirmAction != null ? Screen.width : Screen.width * fraction, Screen.height);
        }

        private void Update()
        {
            if (_root != _document.rootVisualElement) BindPanel();
            var keys = Keyboard.current;
            if (keys != null && keys.tabKey.wasPressedThisFrame) TogglePanel();
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                if (_confirmAction != null) CancelConfirm();
                else Blur();
            }
            var focused = _root.focusController?.focusedElement as VisualElement;
            var typing = _visible && focused != null && (_announcement.Contains(focused) || _directory.Contains(focused)
                || focused == _announcement || focused == _directory);
            _camera.KeyboardBlocked = _director.KeyboardBlocked = typing || _confirmAction != null;
            UpdateViewport();
            Show(_hint, !_visible && Time.unscaledTime < _hintUntil);
            _characterServer.Tick();
            TickUpdate();
            TickQuest();
            DrainLogs();

            _frames++;
            var now = Time.unscaledTime;
            if (now - _fpsStart >= 0.5f)
            {
                _fps = _frames / (now - _fpsStart);
                _frames = 0;
                _fpsStart = now;
                _self.Refresh();
                _memory = _self.WorkingSet64;
                if (_memory <= 0)
                {
                    _memory = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong(); // 에디터 Mono는 WorkingSet이 0일 수 있음
                }
            }

            if (now >= _nextRows)
            {
                _nextRows = now + RowRefresh;
                RefreshRows();
                if (_visible) RefreshPanel();
            }
        }

        private void RefreshPanel()
        {
            var manager = NetworkManager.Singleton;
            var online = manager != null && manager.IsServer && manager.IsListening;
            Status(Text("game"), online ? "실행 중" : "꺼짐", online, false);
            var p = _characterServer;
            var pending = p.IsSetupRunning || p.IsOwnRunning || !p.Polled;
            var state = p.IsSetupRunning ? "설치 중" : p.IsExternal ? "외부 실행 중" : p.HttpRunning ? "실행 중"
                : p.IsOwnRunning ? "시작 중" : p.Polled ? "꺼짐" : "확인 중";
            Status(Text("http"), state, p.HttpRunning, pending);
            Text("characters").text = p.HttpRunning ? $"{p.CharacterCount}명" : "—";
            Text("count").text = $"{_rows.Count}명";
            var uptime = TimeSpan.FromSeconds(Time.realtimeSinceStartup);
            Text("performance").text = $"{_fps:0} FPS      메모리  {_memory / (1024f * 1024f * 1024f):0.00} GB";
            Text("uptime").text = $"가동 시간   {(int)uptime.TotalHours:00}:{uptime.Minutes:00}:{uptime.Seconds:00}";
            switch (_page)
            {
                case 0: RefreshPlayers(); break;
                case 1: RefreshMatches(); break;
                case 2: RefreshServer(state, pending); RefreshUpdate(); break;
                case 3: RefreshLog(); break;
            }
        }

        private static void Status(Label label, string state, bool running, bool pending)
        {
            label.text = "●  " + state;
            label.EnableInClassList("ok", running);
            label.EnableInClassList("pending", !running && pending);
            label.EnableInClassList("danger", !running && !pending);
        }

        private void Confirm(string title, string details, string verb, Action action, bool destructive = true)
        {
            if (_confirmAction != null) return;
            _confirmAction = action;
            Text("question").text = title;
            Text("details").text = details;
            Btn("confirm").text = verb;
            Btn("confirm").EnableInClassList("destructive", destructive);
            Btn("confirm").EnableInClassList("primary", !destructive);
            _panel.SetEnabled(false);
            Show(_root.Q("overlay"), true);
            Btn("cancel").Focus();
        }

        private void CancelConfirm()
        {
            _confirmAction = null;
            Show(_root.Q("overlay"), false);
            _panel.SetEnabled(true);
        }

        private void DrainLogs()
        {
            lock (_logLock)
            {
                if (_pendingLogs.Count == 0)
                {
                    return;
                }

                while (_pendingLogs.Count > 0)
                {
                    _logs.Add(_pendingLogs.Dequeue());
                }
            }

            if (_logs.Count > MaxLogLines)
            {
                _logs.RemoveRange(0, _logs.Count - MaxLogLines);
            }

            var builder = new StringBuilder();
            for (var i = _logs.Count - 1; i >= 0 && builder.Length < MaxLogChars; i--)
            {
                var line = _logs[i];
                var text = line.Text.Replace("<", "‹").Replace("\n", " ");
                if (text.Length > 300)
                {
                    text = text.Substring(0, 300) + "…";
                }

                var prefix = line.Type == LogType.Warning ? "[경고] " : line.Type == LogType.Log ? "" : "[오류] ";
                var color = UiPalette.Hex(line.Type == LogType.Warning ? UiPalette.Warning : line.Type == LogType.Log ? UiPalette.Text : UiPalette.Danger);
                builder.Insert(0, $"<color={color}>{prefix}{text}</color>\n");
            }

            _gameLogText = builder.ToString().TrimEnd();
        }

        private void RefreshRows()
        {
            _rows.Clear();
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                return;
            }

            var transport = manager.NetworkConfig.NetworkTransport;
            foreach (var id in manager.ConnectedClientsIds)
            {
                if (id == NetworkManager.ServerClientId)
                {
                    continue;
                }

                var row = new Row { ClientId = id, Rtt = transport != null ? transport.GetCurrentRtt(id) : 0 };
                if (manager.ConnectedClients.TryGetValue(id, out var client) && client.PlayerObject != null)
                {
                    row.Player = client.PlayerObject.GetComponent<NetworkPlayer>();
                    row.Paint = client.PlayerObject.GetComponent<PaintPlayerState>();
                }

                var feet = row.Player != null ? row.Player.Feet : null;
                if (feet != null)
                {
                    row.Kind = WorldZones.Instance != null ? WorldZones.Instance.KindAt(feet.position) : ZoneKind.Plaza;
                    row.Zone = WorldZones.Label(row.Kind);
                    row.InArenaRoom = row.Kind == ZoneKind.Arena;
                    row.InArena = PaintArena.Instance != null && PaintArena.Instance.Contains(feet.position);
                    if (row.InArena)
                    {
                        row.Zone = "경기 중";
                    }
                }
                else
                {
                    row.Zone = "-";
                }

                _rows.Add(row);
            }
        }

        private void BindServer()
        {
            var p = _characterServer;
            _directory = Find<TextField>("directory");
            Show(Text("editor"), !p.ControlEnabled);
            Show(_root.Q("controls"), p.ControlEnabled);
            Show(Btn("edit"), p.ControlEnabled);
            Btn("start").clicked += () => { p.Start(); _nextRows = 0; };
            Btn("stop").clicked += () => Confirm("캐릭터 서버를 중지할까요?",
                "중지하는 동안 캐릭터를 불러오거나 업로드할 수 없습니다.", "중지하기", p.Stop);
            Btn("setup").clicked += () => { p.RunSetup(); _nextRows = 0; };
            Btn("restart").clicked += () =>
            {
                p.AutoRestart = !p.AutoRestart;
                _nextRows = 0;
            };
            Btn("edit").clicked += () => EditDirectory(true);
            Btn("cancel-edit").clicked += () => EditDirectory(false);
            Btn("save").clicked += () =>
            {
                if (p.TrySetServerDir(_directory.value)) EditDirectory(false);
                else Show(Text("invalid"), true);
            };
            Text("addresses").text = $"LAN    {(_lanIps.Length == 0 ? "주소 없음" : _lanIps)}\nHTTP 포트    {_httpPort}";
            Btn("manage").clicked += () => OpenPage("/manage");
            Btn("cards").clicked += () => OpenPage("/photos/cards");
            Btn("download").clicked += () => OpenPage("/download");
            Btn("list").clicked += () => OpenPage("/api/characters");
            Btn("scan").clicked += () => OpenPage("/scan");
            Btn("data").clicked += () => OpenFolder(p.DataDir);
            Btn("devices").clicked += () => OpenFolder(p.DataDir == null ? null : Path.Combine(p.DataDir, "logs"));
            Btn("photos").clicked += () => OpenFolder(p.DataDir == null ? null : Path.Combine(p.DataDir, "photos"));
        }

        private void OpenPage(string path) => Application.OpenURL($"http://127.0.0.1:{_httpPort}{path}");

        private void EditDirectory(bool edit)
        {
            Show(_root.Q("path-row"), !edit);
            Show(_root.Q("edit-row"), edit);
            Show(Text("invalid"), false);
            _directory.value = _characterServer.ServerDir ?? "";
            if (edit) _directory.Focus();
            _nextRows = 0;
        }

        private void RefreshServer(string state, bool pending)
        {
            var p = _characterServer;
            Status(Text("server-status"), state, p.HttpRunning, pending);
            var valid = p.IsServerDirValid;
            var busy = p.IsOwnRunning || p.IsSetupRunning;
            Btn("start").SetEnabled(valid && !busy && !p.HttpRunning);
            Btn("stop").SetEnabled(busy);
            Btn("setup").SetEnabled(valid && !busy && !p.HttpRunning && !p.HasVenv);
            Btn("restart").text = p.AutoRestart ? "자동 재시작 켜짐" : "자동 재시작 꺼짐";
            Select(Btn("restart"), p.AutoRestart);
            Text("error").text = p.Error ?? "";
            Show(Text("error"), !string.IsNullOrEmpty(p.Error));
            Text("path").text = valid ? p.ServerDir : "main.py가 있는 서버 폴더를 찾을 수 없습니다.";
            Text("path").EnableInClassList("danger", !valid);
            Btn("data").SetEnabled(valid);
            Btn("devices").SetEnabled(valid);
            Btn("photos").SetEnabled(valid);
        }

        private static void OpenFolder(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Directory.CreateDirectory(path);
            Application.OpenURL("file:///" + path.Replace('\\', '/'));
        }

        private void BindLogs()
        {
            _logScroll = Find<ScrollView>("log-scroll");
            Btn("game-log").clicked += () => SetLog(false);
            Btn("http-log").clicked += () => SetLog(true);
            Btn("tail").clicked += () =>
            {
                _autoScroll = !_autoScroll;
                RefreshLog();
                if (_autoScroll) ScrollToEnd();
            };
            SetLog(_characterLog);
        }

        private void SetLog(bool character)
        {
            _characterLog = character;
            _shownLog = null;
            _autoScroll = true;
            Select(Btn("game-log"), !character);
            Select(Btn("http-log"), character);
            RefreshLog();
        }

        private void RefreshLog()
        {
            Btn("tail").text = _autoScroll ? "자동 스크롤 켜짐" : "자동 스크롤 꺼짐";
            Select(Btn("tail"), _autoScroll);
            var value = _characterLog ? _characterServer.LogText : _gameLogText;
            if (value == _shownLog) return;
            _shownLog = value;
            var label = Text("log-text");
            label.enableRichText = !_characterLog;
            label.text = string.IsNullOrEmpty(value) ? "아직 로그가 없습니다." : value;
            ScrollToEnd();
        }

        private void ScrollToEnd() => _logScroll.schedule.Execute(() =>
        {
            if (_autoScroll) _logScroll.verticalScroller.value = _logScroll.verticalScroller.highValue;
        }).ExecuteLater(32);

        private static IEnumerable<string> GetLanIps()
        {
            var result = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    result.AddRange(nic.GetIPProperties().UnicastAddresses
                        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                        .Select(a => a.Address.ToString()));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ServerConsole] 네트워크 정보 읽기 실패: {e.Message}");
            }

            return result.Distinct();
        }
    }
}
