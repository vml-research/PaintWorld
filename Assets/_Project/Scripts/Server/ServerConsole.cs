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

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 서버 관제 앱 (지시서 017): 화면 있는 게임 서버(서버_관제.bat, 에디터 "게임 서버로 Play" Server)에서
    /// 관찰 카메라 위에 운영 패널(OnGUI)을 띄운다. 상태 줄, 접속자(보기·광장으로·퇴장), 경기장 점수·초기화, 공지,
    /// 캐릭터 서버 켜기·끄기, 로그. Tab = 패널 숨기기. 1600×900 기준, 창이 크면 비율대로 키운다.
    /// 지시서 018: 패널을 숨기면 관전 화면(SpectatorView, UI Toolkit)이 보인다. 자동 관전(SpectatorDirector) 모드·다음 사람,
    /// 접속자 [경기장] / [모두 경기장으로].
    /// </summary>
    public class ServerConsole : MonoBehaviour
    {
        private const float BaseHeight = 900f, PanelWidth = 600f, RowRefresh = 0.5f, HiddenHintSeconds = 3f;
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
        private static readonly string[] ModeLabels = { "끔", "경기장", "광장", "전체" };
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

        private string _announcement = "";
        private readonly List<string> _sent = new List<string>();

        private string _confirmText;
        private Action _confirmAction;

        private bool _editingDir;
        private string _dirInput = "";

        private readonly object _logLock = new object();
        private readonly Queue<LogLine> _pendingLogs = new Queue<LogLine>();
        private readonly List<LogLine> _logs = new List<LogLine>();
        private string _gameLogText = "";
        private int _logTab;
        private Vector2 _logScroll, _rowScroll;

        private GUIStyle _box, _title, _label, _small, _logStyle, _plainLogStyle, _confirmStyle;
        private Texture2D _background;
        // OnGUI 이벤트 중에 레이아웃을 바꾸면 Layout/Repaint 컨트롤 수가 어긋나므로 버튼 동작은 다음 Update에서 한다.
        private Action _later;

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
            console._dirInput = console._characterServer.ServerDir ?? "";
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
            if (_background != null)
            {
                Destroy(_background);
            }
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

        private void Update()
        {
            var later = _later;
            _later = null;
            later?.Invoke();
            _characterServer.Tick();
            DrainLogs();

            var typing = GUIUtility.keyboardControl != 0;
            if (_view != null)
            {
                _view.Visible = !_visible;
            }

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
            }

            var scale = Scale;
            _camera.KeyboardBlocked = typing || _confirmText != null;
            _director.KeyboardBlocked = typing || _confirmText != null;
            _camera.BlockedArea = _confirmText != null ? new Rect(0f, 0f, Screen.width, Screen.height)
                : _visible ? new Rect(0f, 0f, PanelWidth * scale, Screen.height) : Rect.zero;
        }

        private static float Scale => Mathf.Max(1f, Screen.height / BaseHeight);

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

                var color = line.Type == LogType.Warning ? "#ffd84a" : line.Type == LogType.Log ? "#dddddd" : "#ff6a6a";
                builder.Insert(0, $"<color={color}>{text}</color>\n");
            }

            _gameLogText = builder.ToString().TrimEnd();
            if (_logTab == 0)
            {
                _logScroll.y = float.MaxValue;
            }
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

        // ───────────────────────────── GUI ─────────────────────────────

        private void OnGUI()
        {
            EnsureStyles();
            var scale = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var height = Screen.height / scale;
            HandlePanelKeys();

            if (!_visible)
            {
                if (Time.unscaledTime < _hintUntil)
                {
                    GUI.Label(new Rect(8f, 4f, 400f, 22f), "Tab: 관제 패널 보이기", _small);
                }

                return;
            }

            GUI.enabled = _confirmText == null;
            GUILayout.BeginArea(new Rect(0f, 0f, PanelWidth, height), _box);
            DrawStatus();
            Section("접속자");
            DrawPlayers();
            Section("관전");
            DrawSpectator();
            Section("경기장");
            DrawArena();
            Section("장애물 레이스");
            DrawRace();
            Section("공포 미로");
            DrawMaze();
            Section("공지");
            DrawAnnouncement();
            Section("캐릭터 서버");
            DrawCharacterServer();
            Section("로그");
            DrawLog();
            GUILayout.EndArea();
            GUI.enabled = true;

            if (_confirmText != null)
            {
                DrawConfirm(height);
            }
        }

        // Tab은 IMGUI가 입력창으로 포커스를 옮기는 데 먼저 써 버리므로(그 뒤 O·N이 입력창에 들어감) 여기서 가로챈다.
        // Tab = 패널 보이기/숨기기, Esc = 입력창에서 빠져나오기. 둘 다 입력 포커스를 비워 관전 키가 다시 듣게 한다.
        private void HandlePanelKeys()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown)
            {
                return;
            }

            if (e.keyCode == KeyCode.Tab || e.character == '	')
            {
                if (e.keyCode == KeyCode.Tab)
                {
                    _later += () =>
                    {
                        _visible = !_visible;
                        _hintUntil = _visible ? 0f : Time.unscaledTime + HiddenHintSeconds; // 관전 화면에는 안내를 잠깐만
                    };
                }

                GUIUtility.keyboardControl = 0;
                e.Use();
            }
            else if (e.keyCode == KeyCode.Escape && GUIUtility.keyboardControl != 0)
            {
                GUIUtility.keyboardControl = 0;
                e.Use();
            }
        }

        private void EnsureStyles()
        {
            if (_box != null)
            {
                return;
            }

            _background = new Texture2D(1, 1);
            _background.SetPixel(0, 0, new Color(0.06f, 0.07f, 0.09f, 0.88f));
            _background.Apply();
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
            _box.normal.background = _background;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 8, 2) };
            _title.normal.textColor = new Color(0.55f, 0.85f, 1f);
            _label = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            _small = new GUIStyle(_label) { fontSize = 12, wordWrap = true };
            _logStyle = new GUIStyle(_label) { fontSize = 11, wordWrap = true, richText = true };
            _plainLogStyle = new GUIStyle(_logStyle) { richText = false };
            _confirmStyle = new GUIStyle(_label) { fontSize = 15, wordWrap = true };
        }

        private void Section(string title) => GUILayout.Label(title, _title);

        private void DrawStatus()
        {
            var manager = NetworkManager.Singleton;
            var players = manager != null && manager.IsServer ? _rows.Count : 0;
            var uptime = TimeSpan.FromSeconds(Time.realtimeSinceStartup);
            GUILayout.Label($"캐릭터 서버 {Dot(CharacterServerColor)} {CharacterServerStatus}    게임 서버 {Dot(manager != null && manager.IsListening ? "#4cd964" : "#ff5a5a")} 접속 {players}명", _label);
            GUILayout.Label($"FPS {_fps:0}   메모리 {_memory / (1024f * 1024f * 1024f):0.00} GB   가동 {(int)uptime.TotalHours:00}:{uptime.Minutes:00}:{uptime.Seconds:00}   주소 {_lanIps}", _small);
        }

        private static string Dot(string color) => $"<color={color}>●</color>";

        private string CharacterServerColor => _characterServer.HttpRunning ? "#4cd964"
            : _characterServer.IsOwnRunning || _characterServer.IsSetupRunning ? "#ffd84a" : "#ff5a5a";

        private string CharacterServerStatus
        {
            get
            {
                var p = _characterServer;
                if (p.IsSetupRunning) return "설치 중...";
                if (p.IsExternal) return $"외부에서 실행 중 (캐릭터 {p.CharacterCount}명)";
                if (p.HttpRunning) return $"실행 중 (캐릭터 {p.CharacterCount}명)";
                if (p.IsOwnRunning) return "시작 중...";
                return p.Polled ? "꺼짐" : "확인 중...";
            }
        }

        private void DrawPlayers()
        {
            if (_rows.Count == 0)
            {
                GUILayout.Label("접속한 사람 없음", _small);
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>id  캐릭터  별명</b>", _label, GUILayout.Width(165));
            GUILayout.Label("<b>구역</b>", _label, GUILayout.Width(60));
            GUILayout.Label("<b>핑</b>", _label, GUILayout.Width(50));
            GUILayout.Label("<b>HP</b>", _label, GUILayout.Width(50));
            GUILayout.EndHorizontal();

            _rowScroll = GUILayout.BeginScrollView(_rowScroll, GUILayout.MaxHeight(200));
            foreach (var row in _rows)
            {
                GUILayout.BeginHorizontal();
                var characterId = row.Player != null && row.Player.CharacterId > 0 ? row.Player.CharacterId.ToString() : "-";
                var name = row.Player != null ? row.Player.DisplayName : "(입장 중)";
                if (name.Length > 8) name = name.Substring(0, 8);
                GUILayout.Label($"{row.ClientId,-3} {characterId,-4} {name}", _label, GUILayout.Width(165));
                GUILayout.Label(row.Zone, _label, GUILayout.Width(60));
                GUILayout.Label($"{row.Rtt}ms", _label, GUILayout.Width(50));
                var hp = "-";
                if (row.InArena && row.Paint != null)
                {
                    var color = "#" + ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[Mathf.Clamp(row.Paint.ColorIndex, 0, PaintPalette.Count - 1)]);
                    hp = $"{Dot(color)}{(row.Paint.IsDown ? "다운" : row.Paint.Hp.ToString())}";
                }

                GUILayout.Label(hp, _label, GUILayout.Width(50));
                var target = row;
                if (GUILayout.Button(_camera.Target == row.Player && row.Player != null ? "보는 중" : "보기", GUILayout.Width(52)) && row.Player != null)
                {
                    _director.SetMode(SpectatorMode.Off); // 직접 고르면 자동 관전은 끈다
                    _camera.Follow(row.Player);
                }

                var enabled = GUI.enabled;
                GUI.enabled = enabled && row.CanMove;
                if (GUILayout.Button("광장", GUILayout.Width(46)))
                {
                    ServerMessages.SendToPlaza(target.ClientId);
                }

                // 광장 말고 구역마다 버튼 (지금 그 구역이면 회색, 지시서 024)
                var zones = WorldZones.Instance != null ? WorldZones.Instance.Zones : null;
                for (var z = 0; zones != null && z < zones.Count; z++)
                {
                    var kind = zones[z].Kind;
                    if (kind == ZoneKind.Plaza)
                    {
                        continue;
                    }

                    GUI.enabled = enabled && row.CanMove && row.Kind != kind;
                    if (GUILayout.Button(WorldZones.Label(kind), GUILayout.Width(56)))
                    {
                        ServerMessages.SendToZone(target.ClientId, kind);
                    }
                }

                GUI.enabled = enabled;

                if (GUILayout.Button("퇴장", GUILayout.Width(42)))
                {
                    Confirm($"{name}(id {target.ClientId})의 연결을 끊을까요?\n그 기기는 앱을 다시 켜야 들어올 수 있어요.", () => ServerMessages.Kick(target.ClientId));
                }

                GUILayout.EndHorizontal();
                if (!row.CanMove)
                    GUILayout.Label(row.Paint != null && row.Paint.IsDown ? "부활 후 이동 가능" : "입장 후 이동 가능", _small);
            }

            GUILayout.EndScrollView();
        }

        private void DrawSpectator()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("자동 관전", _label, GUILayout.Width(70));
            var mode = GUILayout.Toolbar((int)_director.Mode, ModeLabels, GUILayout.Width(280));
            if (mode != (int)_director.Mode)
            {
                _later += () => _director.SetMode((SpectatorMode)mode);
            }

            GUI.enabled = _confirmText == null && _director.Mode != SpectatorMode.Off;
            if (GUILayout.Button("다음 사람", GUILayout.Width(80)))
            {
                _later += _director.Next;
            }

            GUI.enabled = _confirmText == null;
            GUILayout.EndHorizontal();

            var current = _director.Current;
            var status = _director.Mode == SpectatorMode.Off ? "꺼짐"
                : current != null ? $"보는 중: {current.DisplayName} (id {current.OwnerClientId})"
                : "대상 없음 — 전경을 돌아요";
            GUILayout.Label($"{status}    O 모드 바꾸기 · N 다음 사람 · Tab 관전 화면", _small);

            var targets = _rows.Where(r => r.CanMove && !r.InArenaRoom).Select(r => r.ClientId).ToArray();
            var excluded = _rows.Count(r => !r.CanMove);
            if (excluded > 0) GUILayout.Label($"입장·부활 대기 {excluded}명 제외", _small);
            GUI.enabled = _confirmText == null && targets.Length > 0;
            if (GUILayout.Button($"모두 경기장으로 ({targets.Length}명)", GUILayout.Width(180)))
            {
                Confirm($"경기장 밖 {targets.Length}명을 경기장 로비로 옮길까요? (입장·부활 대기 {excluded}명 제외)", () =>
                {
                    foreach (var id in targets)
                    {
                        ServerMessages.SendToArena(id);
                    }
                });
            }

            GUI.enabled = _confirmText == null;
        }

        private void DrawArena()
        {
            var turf = TurfManager.Instance;
            if (turf == null || !turf.IsSpawned)
            {
                GUILayout.Label("경기장 없음", _small);
                return;
            }

            var any = false;
            for (var color = 0; color < PaintPalette.Count; color++)
            {
                var percent = turf.Percent(color);
                var users = _rows.Where(r => r.Paint != null && r.Paint.ColorIndex == color)
                    .Select(r => $"{(r.Player != null ? r.Player.DisplayName : r.ClientId.ToString())}({r.Paint.Downs})").ToArray();
                if (percent <= 0f && users.Length == 0)
                {
                    continue;
                }

                any = true;
                var hex = "#" + ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[color]);
                GUILayout.Label($"{Dot(hex)} {PaintPalette.Names[color]} {percent:0.0}%  {string.Join(", ", users)}", _label);
            }

            if (!any)
            {
                GUILayout.Label("아직 칠한 사람 없음", _small);
            }

            // 라운드 (지시서 023): 자유/라운드 전환, 진행 중이면 바로 끝내기
            var match = ArenaMatch.Instance;
            if (match != null && match.IsSpawned)
            {
                GUILayout.BeginHorizontal();
                var status = ArenaMatch.StatusText(out _);
                GUILayout.Label(match.RoundMode ? $"라운드 모드 · {(status.Length > 0 ? status : "사람 기다리는 중")}" : "자유 모드 (시간 제한 없음)", _label);
                if (GUILayout.Button(match.RoundMode ? "자유 모드로" : "라운드 모드로", GUILayout.Width(120)))
                {
                    match.ServerSetRoundMode(!match.RoundMode);
                }

                var wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && match.CurrentPhase == ArenaMatch.Phase.Playing;
                if (GUILayout.Button("지금 끝내기", GUILayout.Width(120)))
                {
                    match.ServerEndNow();
                }

                GUI.enabled = wasEnabled;
                GUILayout.EndHorizontal();
            }

            if (GUILayout.Button("물감 초기화", GUILayout.Width(120)))
            {
                Confirm("경기장에 칠해진 물감과 점수를 모두 지울까요?", () =>
                {
                    if (TurfManager.Instance != null && TurfManager.Instance.IsSpawned)
                    {
                        TurfManager.Instance.ServerReset();
                    }
                });
            }

            // 장식 포인트 (지시서 026): 오전·오후 조가 같은 PC 번호를 쓰므로 조가 바뀔 때 지운다
            GUI.enabled = _confirmText == null && PointsReporter.Instance != null;
            if (GUILayout.Button("코인 초기화", GUILayout.Width(120)))
            {
                Confirm("모든 PC 번호의 코인을 0으로 되돌릴까요?\n오전·오후 조가 바뀔 때만 누르세요.", () =>
                    PointsReporter.Instance?.ResetAll(ok =>
                    {
                        if (ok) Debug.Log("[ServerConsole] 장식 포인트 초기화");
                        else Debug.LogWarning("[ServerConsole] 장식 포인트 초기화 실패 (캐릭터 서버 확인)");
                    }));
            }
            GUI.enabled = _confirmText == null;
        }

        // 지시서 024: 레이스 최고 기록 상위 3개 + 초기화
        private void DrawRace() => DrawRecords(ZoneKind.Race, "레이스 방 없음", "장애물 레이스 기록을 모두 지울까요?");

        // 지시서 025: 귀신 켜기·끄기, 보통·느리게 + 탈출 기록
        private void DrawMaze()
        {
            var director = JobExperienceWorld.Maze.MazeDirector.Instance;
            if (director == null)
            {
                GUILayout.Label("미로 방 없음", _small);
                return;
            }

            var ghosts = 0;
            foreach (var ghost in JobExperienceWorld.Maze.MazeGhost.All)
            {
                if (ghost.Active) ghosts++;
            }

            GUILayout.Label($"미로 안 {director.PlayersInMaze}명 · 귀신 {ghosts}마리 · {(director.Enabled ? "켜짐" : "꺼짐")} · {(director.Slow ? "느리게" : "보통")}", _small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(director.Enabled ? "귀신 끄기" : "귀신 켜기", GUILayout.Width(120)))
            {
                director.Enabled = !director.Enabled;
                Debug.Log($"[ServerConsole] 미로 귀신 {(director.Enabled ? "켬" : "끔")}");
            }

            if (GUILayout.Button(director.Slow ? "보통 속도로" : "느리게", GUILayout.Width(120)))
            {
                director.Slow = !director.Slow;
                Debug.Log($"[ServerConsole] 미로 귀신 {(director.Slow ? "느리게" : "보통")}");
            }

            GUILayout.EndHorizontal();
            DrawRecords(ZoneKind.Maze, "미로 기록판 없음", "공포 미로 탈출 기록을 모두 지울까요?");
        }

        private void DrawRecords(ZoneKind kind, string missing, string resetQuestion)
        {
            var records = JobExperienceWorld.Race.RaceRecords.For(kind);
            if (records == null || !records.IsSpawned)
            {
                GUILayout.Label(missing, _small);
                return;
            }

            var rank = 0;
            foreach (var record in records.Top)
            {
                if (++rank > 3) break;
                GUILayout.Label($"{rank}. {record.Name}  {JobExperienceWorld.Race.RaceRecords.Format(record.Seconds)}", _label);
            }

            if (rank == 0)
            {
                GUILayout.Label("아직 완주한 사람 없음", _small);
            }

            if (GUILayout.Button("기록 초기화", GUILayout.Width(120)))
            {
                Confirm(resetQuestion, () => JobExperienceWorld.Race.RaceRecords.For(kind)?.ServerReset());
            }
        }

        private void DrawAnnouncement()
        {
            GUILayout.BeginHorizontal();
            var send = Event.current.type == EventType.KeyDown
                       && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                       && GUI.GetNameOfFocusedControl() == "announce";
            GUI.SetNextControlName("announce");
            _announcement = GUILayout.TextField(_announcement, ServerMessages.MaxAnnouncementLength, GUILayout.ExpandWidth(true));
            send |= GUILayout.Button("보내기", GUILayout.Width(70));
            GUILayout.EndHorizontal();

            if (send && !string.IsNullOrWhiteSpace(_announcement))
            {
                var text = _announcement.Trim();
                _announcement = "";
                GUI.FocusControl(null);
                _later += () =>
                {
                    ServerMessages.SendAnnouncement(text);
                    _sent.Insert(0, $"{DateTime.Now:HH:mm} {text}");
                    if (_sent.Count > RecentAnnouncements)
                    {
                        _sent.RemoveAt(_sent.Count - 1);
                    }
                };
            }

            foreach (var line in _sent)
            {
                GUILayout.Label(line, _small);
            }
        }

        private void DrawCharacterServer()
        {
            var p = _characterServer;
            if (!p.ControlEnabled)
            {
                GUILayout.Label("에디터에서는 상태만 봅니다 (켜고 끄기는 Tools/Server/Server Control 창).", _small);
            }

            GUILayout.BeginHorizontal();
            if (_editingDir)
            {
                _dirInput = GUILayout.TextField(_dirInput, GUILayout.ExpandWidth(true));
                if (GUILayout.Button("저장", GUILayout.Width(50)))
                {
                    if (p.TrySetServerDir(_dirInput))
                    {
                        _later += () => _editingDir = false;
                    }
                    else
                    {
                        Debug.LogWarning($"[ServerConsole] main.py가 없는 폴더: {_dirInput}");
                    }
                }

                if (GUILayout.Button("취소", GUILayout.Width(50)))
                {
                    _later += () => _editingDir = false;
                }
            }
            else
            {
                GUILayout.Label("폴더 " + (p.IsServerDirValid ? p.ServerDir : "<color=#ff6a6a>(main.py 있는 3D_Paninting/Server 폴더를 못 찾음)</color>"), _small);
                if (p.ControlEnabled && GUILayout.Button("변경", GUILayout.Width(50)))
                {
                    _dirInput = p.ServerDir ?? "";
                    _later += () => _editingDir = true;
                }
            }

            GUILayout.EndHorizontal();

            if (p.ControlEnabled)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = _confirmText == null && p.IsServerDirValid && !p.HttpRunning && !p.IsOwnRunning && !p.IsSetupRunning;
                if (GUILayout.Button("시작", GUILayout.Width(60))) p.Start();
                GUI.enabled = _confirmText == null && (p.IsOwnRunning || p.IsSetupRunning);
                if (GUILayout.Button("중지", GUILayout.Width(60)))
                {
                    Confirm("캐릭터 서버를 끌까요? 끄는 동안 Quest가 캐릭터를 받지 못해요.", p.Stop);
                }

                GUI.enabled = _confirmText == null && p.IsServerDirValid && !p.HasVenv && !p.IsSetupRunning && !p.IsOwnRunning;
                if (GUILayout.Button("최초 설치", GUILayout.Width(80))) p.RunSetup();
                GUI.enabled = _confirmText == null;
                p.AutoRestart = GUILayout.Toggle(p.AutoRestart, "자동 재시작");
                GUILayout.EndHorizontal();
            }

            if (!string.IsNullOrEmpty(p.Error))
            {
                GUILayout.Label($"<color=#ff6a6a>{p.Error}</color>", _small);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("데이터")) OpenFolder(p.DataDir);
            if (GUILayout.Button("기기 로그")) OpenFolder(p.DataDir == null ? null : Path.Combine(p.DataDir, "logs"));
            if (GUILayout.Button("사진")) OpenFolder(p.DataDir == null ? null : Path.Combine(p.DataDir, "photos"));
            if (GUILayout.Button("캐릭터 목록")) Application.OpenURL($"http://127.0.0.1:{_httpPort}/api/characters");
            if (GUILayout.Button("스캔")) Application.OpenURL($"http://127.0.0.1:{_httpPort}/scan");
            if (GUILayout.Button("다운로드")) Application.OpenURL($"http://127.0.0.1:{_httpPort}/download");
            // 지시서 021: 자리마다 놓을 QR 카드 (A4 인쇄, Wi-Fi + 사진 페이지)
            if (GUILayout.Button("사진 카드")) Application.OpenURL($"http://127.0.0.1:{_httpPort}/photos/cards");
            GUILayout.EndHorizontal();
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

        private void DrawLog()
        {
            var tab = GUILayout.Toolbar(_logTab, new[] { "게임 서버", "캐릭터 서버" });
            if (tab != _logTab)
            {
                _logTab = tab;
                _logScroll.y = float.MaxValue;
            }

            _logScroll = GUILayout.BeginScrollView(_logScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(_logTab == 0 ? _gameLogText : _characterServer.LogText, _logTab == 0 ? _logStyle : _plainLogStyle);
            GUILayout.EndScrollView();
        }

        private void Confirm(string text, Action action) => _later += () =>
        {
            _confirmText = text;
            _confirmAction = action;
        };

        private void DrawConfirm(float height)
        {
            var width = Screen.width / Scale;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var rect = new Rect((width - 420f) * 0.5f, (height - 150f) * 0.5f, 420f, 150f);
            GUILayout.BeginArea(rect, _box);
            GUILayout.Label(_confirmText, _confirmStyle);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("예", GUILayout.Width(100), GUILayout.Height(30)))
            {
                var action = _confirmAction;
                _later += () =>
                {
                    _confirmText = null;
                    _confirmAction = null;
                    action?.Invoke();
                };
            }

            if (GUILayout.Button("아니요", GUILayout.Width(100), GUILayout.Height(30)))
            {
                _later += () =>
                {
                    _confirmText = null;
                    _confirmAction = null;
                };
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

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
