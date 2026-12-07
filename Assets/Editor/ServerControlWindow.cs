using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using JobExperienceWorld.Config;
using JobExperienceWorld.Network;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

/// <summary>
/// 서버 PC용 컨트롤 창: 캐릭터 서버(페인팅 팀 서버, 3D_Paninting/Server/main.py)와 게임 서버(NGO, 에디터 Play를 Server 역할로)를
/// 버튼으로 켜고 끈다. 캐릭터 서버 PID는 SessionState에 두어 스크립트 재컴파일 후에도 다시 잡고, Unity를 끄면 같이 종료한다.
/// </summary>
public class ServerControlWindow : EditorWindow
{
    private const string PidKey = "JobExperience.CharacterServerPid";
    private const string SetupPidKey = "JobExperience.CharacterServerSetupPid";
    private const string ServerDirPrefKey = "JobExperience.CharacterServerDir";
    private const string GameServerRolePrefKey = "JobExperience.GameServerRole";
    private const string ServerDeps = "fastapi uvicorn python-multipart"; // 3D_Paninting/Server/pyproject.toml
    private const int MaxLogLines = 200;
    private const double PollIntervalSeconds = 1.0;

    private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
    private static string DefaultServerDir => Path.GetFullPath(Path.Combine(ProjectRoot, "..", "3D_Paninting", "Server"));

    /// <summary>페인팅 팀 서버 폴더 (main.py가 있는 곳). PC마다 다를 수 있어 EditorPrefs에 둔다.</summary>
    private static string ServerDir
    {
        get => EditorPrefs.GetString(ServerDirPrefKey, DefaultServerDir);
        set => EditorPrefs.SetString(ServerDirPrefKey, value);
    }

    /// <summary>"게임 서버로 Play"의 역할. Host = 개발 PC 한 대로 서버 + VR 플레이어, Server = 행사용 전용 서버.</summary>
    private static NetworkRole GameServerRole
    {
        get => (NetworkRole)EditorPrefs.GetInt(GameServerRolePrefKey, (int)NetworkRole.Host);
        set => EditorPrefs.SetInt(GameServerRolePrefKey, (int)value);
    }

    private static bool IsServerDirValid => File.Exists(Path.Combine(ServerDir, "main.py"));
    private static string VenvPython => Path.Combine(ServerDir, ".venv", "Scripts", "python.exe");
    private static string LogDir => Path.Combine(ProjectRoot, "Library", "CharacterServer");
    private static string ServerLogPath => Path.Combine(LogDir, "server.log");
    private static string SetupLogPath => Path.Combine(LogDir, "setup.log");
    private static string DataDir => Path.Combine(ServerDir, "data");
    private static string SamplesDir => Path.GetFullPath(Path.Combine(ServerDir, "..", "Contract", "samples"));

    [Serializable]
    private class Health
    {
        public string status;
        public int characters;
    }

    private enum HttpStatus { Unknown, Running, NoResponse }

    private AppConfig _config;
    private HttpStatus _httpStatus;
    private int _characterCount;
    private bool _pollInFlight;
    private double _nextPoll;
    private string[] _lanIps = Array.Empty<string>();

    private string _logText = "";
    private string _logSourcePath;
    private long _logLength = -1;
    private Vector2 _logScroll;
    private Vector2 _windowScroll;

    [MenuItem("Tools/Server/Server Control")]
    public static void Open()
    {
        GetWindow<ServerControlWindow>("서버 컨트롤").minSize = new Vector2(420, 520);
    }

    [InitializeOnLoadMethod]
    private static void RegisterGlobalHooks()
    {
        EditorApplication.quitting += StopCharacterServer;
        EditorApplication.playModeStateChanged += state =>
        {
            // "게임 서버로 Play"의 강제 역할은 그 Play 한 번에만 쓴다.
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(NetworkBootstrap.EditorForcedRoleKey);
            }
        };
    }

    private void OnEnable()
    {
        _config = LoadConfig();
        _lanIps = GetLanIps();
        EditorApplication.update += OnEditorUpdate;
    }

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
    }

    private void OnEditorUpdate()
    {
        if (EditorApplication.timeSinceStartup < _nextPoll)
        {
            return;
        }

        _nextPoll = EditorApplication.timeSinceStartup + PollIntervalSeconds;
        PollHttp();
        RefreshLog();
        Repaint();
    }

    // ───────────────────────────── GUI ─────────────────────────────

    private void OnGUI()
    {
        _windowScroll = EditorGUILayout.BeginScrollView(_windowScroll);

        DrawAllButtons();
        EditorGUILayout.Space(8);
        DrawCharacterServer();
        EditorGUILayout.Space(8);
        DrawGameServer();
        EditorGUILayout.Space(8);
        DrawAddresses();
        EditorGUILayout.Space(8);
        DrawLog();

        EditorGUILayout.EndScrollView();
    }

    private void DrawAllButtons()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!IsVenvReady || IsSetupRunning))
            {
                if (GUILayout.Button("▶ 모두 시작", GUILayout.Height(32)))
                {
                    if (!IsCharacterServerRunning)
                    {
                        StartCharacterServer();
                    }

                    PlayAsGameServer();
                }
            }

            if (GUILayout.Button("■ 모두 중지", GUILayout.Height(32)))
            {
                if (EditorApplication.isPlaying)
                {
                    EditorApplication.ExitPlaymode();
                }

                StopCharacterServer();
            }
        }
    }

    private void DrawCharacterServer()
    {
        EditorGUILayout.LabelField("캐릭터 서버 (페인팅 서버, TCP " + _config.httpPort + ")", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("서버 폴더", ServerDir, EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("변경", GUILayout.Width(60)))
            {
                var picked = EditorUtility.OpenFolderPanel("3D_Paninting/Server 폴더 선택", ServerDir, "");
                if (!string.IsNullOrEmpty(picked))
                {
                    ServerDir = Path.GetFullPath(picked);
                    _logLength = -1;
                }
            }
        }

        if (!IsServerDirValid)
        {
            EditorGUILayout.HelpBox("서버 폴더에 main.py가 없습니다. 페인팅 툴 저장소(3D_Paninting)를 받고 그 안의 Server 폴더를 지정하세요.", MessageType.Error);
            return;
        }

        if (IsSetupRunning)
        {
            EditorGUILayout.HelpBox("최초 설치 중... (아래 로그 참고)", MessageType.Info);
            return;
        }

        if (!IsVenvReady)
        {
            EditorGUILayout.HelpBox("서버 폴더에 Python 가상환경(.venv)이 없습니다. uv가 있으면 uv로, 없으면 Python 3.12 이상(py 런처)으로 설치합니다.", MessageType.Warning);
            if (GUILayout.Button("최초 설치 (venv + 패키지)"))
            {
                RunSetup();
            }

            return;
        }

        var running = IsCharacterServerRunning;
        string status;
        var type = MessageType.Info;
        if (running && _httpStatus == HttpStatus.Running)
        {
            status = $"실행 중 · 캐릭터 {_characterCount}명";
        }
        else if (running)
        {
            status = "시작 중... (응답 대기)";
        }
        else if (_httpStatus == HttpStatus.Running)
        {
            status = $"이 창 밖에서 실행된 서버가 응답 중 · 캐릭터 {_characterCount}명 (이 창에서는 중지할 수 없음)";
            type = MessageType.Warning;
        }
        else
        {
            status = "중지됨";
            type = MessageType.None;
        }

        EditorGUILayout.HelpBox(status, type);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(running || _httpStatus == HttpStatus.Running))
            {
                if (GUILayout.Button("시작"))
                {
                    StartCharacterServer();
                }
            }

            using (new EditorGUI.DisabledScope(!running))
            {
                if (GUILayout.Button("중지"))
                {
                    StopCharacterServer();
                }
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("캐릭터 목록 보기"))
            {
                Application.OpenURL($"http://127.0.0.1:{_config.httpPort}/api/characters");
            }

            if (GUILayout.Button("iPad 스캔 페이지"))
            {
                Application.OpenURL($"http://127.0.0.1:{_config.httpPort}/scan");
            }

            if (GUILayout.Button("데이터 폴더 열기"))
            {
                Directory.CreateDirectory(DataDir);
                EditorUtility.RevealInFinder(DataDir);
            }

            if (GUILayout.Button("기기 로그 폴더 열기"))
            {
                var logsDir = Path.Combine(DataDir, "logs");
                Directory.CreateDirectory(logsDir);
                EditorUtility.RevealInFinder(logsDir);
            }

            if (GUILayout.Button("사진 폴더 열기"))
            {
                var photosDir = Path.Combine(DataDir, "photos");
                Directory.CreateDirectory(photosDir);
                EditorUtility.RevealInFinder(photosDir);
            }

            using (new EditorGUI.DisabledScope(_httpStatus != HttpStatus.Running))
            {
                if (GUILayout.Button("샘플 캐릭터 넣기"))
                {
                    SeedTestCharacters();
                }
            }
        }
    }

    private void DrawGameServer()
    {
        EditorGUILayout.LabelField("게임 서버 (NGO, UDP " + _config.gamePort + ")", EditorStyles.boldLabel);

        if (EditorApplication.isPlaying)
        {
            var manager = NetworkManager.Singleton;
            string status;
            if (manager == null || !manager.IsListening)
            {
                status = "Play 중 · 네트워크 시작 전";
            }
            else if (manager.IsServer)
            {
                var role = manager.IsHost ? "Host" : "Server";
                status = $"{role} 실행 중 · 접속 {manager.ConnectedClientsIds.Count}명";
            }
            else
            {
                status = "Play 중 · Client 역할 (게임 서버 아님)";
            }

            EditorGUILayout.HelpBox(status, MessageType.Info);
            var turf = JobExperienceWorld.Paint.TurfManager.Instance;
            using (new EditorGUI.DisabledScope(manager == null || !manager.IsServer || turf == null || !turf.IsSpawned))
            {
                // 물감 아레나 바닥·물체 물감을 모두 지우고 점수(색별 %)를 0으로 (모든 기기에 반영). Host는 F9로도 가능.
                if (GUILayout.Button("물감 아레나 초기화") &&
                    EditorUtility.DisplayDialog("물감 초기화", "아레나에 칠해진 물감과 점수를 모두 지울까요?", "지우기", "취소"))
                {
                    turf.ServerReset();
                }
            }

            if (GUILayout.Button("Play 중지"))
            {
                EditorApplication.ExitPlaymode();
            }

            return;
        }

        var hasBootstrap = FindAnyObjectByType<NetworkBootstrap>() != null;
        if (!hasBootstrap)
        {
            EditorGUILayout.HelpBox("열린 씬에 NetworkManager(NetworkBootstrap)가 없습니다. 월드 씬을 여세요.", MessageType.Warning);
        }

        var hostIndex = GameServerRole == NetworkRole.Host ? 0 : 1;
        var picked = GUILayout.Toolbar(hostIndex, new[] { "Host (이 PC에서도 참가)", "Server (전용)" });
        if (picked != hostIndex)
        {
            GameServerRole = picked == 0 ? NetworkRole.Host : NetworkRole.Server;
        }

        using (new EditorGUI.DisabledScope(!hasBootstrap))
        {
            if (GUILayout.Button("게임 서버로 Play"))
            {
                PlayAsGameServer();
            }
        }

        var hint = GameServerRole == NetworkRole.Host
            ? "개발용: 서버 + 이 PC의 VR 플레이어. XR 시뮬레이터/Link로 바로 플레이할 수 있습니다."
            : "행사용 전용 서버: VR 화면 없음. Game 뷰에 위에서 본 관찰 카메라가 나옵니다.";
        EditorGUILayout.LabelField(hint + " (씬의 Editor Role과 관계없이 이번 Play만 적용)", EditorStyles.wordWrappedMiniLabel);
    }

    private void DrawAddresses()
    {
        EditorGUILayout.LabelField("접속 주소", EditorStyles.boldLabel);

        var ips = _lanIps.Length > 0 ? string.Join(", ", _lanIps) : "(네트워크 연결 없음)";
        EditorGUILayout.LabelField("이 PC의 IP", ips);
        EditorGUILayout.LabelField("config.json serverIp", _config.serverIp);

        if (BuildServerIp.IsEnabled)
        {
            EditorGUILayout.HelpBox(
                $"빌드(Quest·Windows)에는 서버 주소로 이 PC IP({BuildServerIp.FindLanIp() ?? "찾지 못함"})가 들어갑니다. " +
                "끄려면 Tools/Build/Use This PC IP As Server.",
                MessageType.Info);
        }
        else if (!_lanIps.Contains(_config.serverIp))
        {
            EditorGUILayout.HelpBox(
                $"이 PC의 IP가 config.json의 serverIp({_config.serverIp})와 다릅니다. " +
                "공유기에서 이 PC에 IP를 예약하거나, Quest의 config.json을 이 PC IP로 바꾸세요.",
                MessageType.Warning);
        }

        EditorGUILayout.LabelField("방화벽: TCP " + _config.httpPort + ", UDP " + _config.gamePort + " 인바운드 허용 필요", EditorStyles.miniLabel);

        if (GUILayout.Button("IP / config 다시 읽기"))
        {
            _config = LoadConfig();
            _lanIps = GetLanIps();
        }
    }

    private void DrawLog()
    {
        var title = IsSetupRunning || (IsServerDirValid && !IsVenvReady) ? "설치 로그" : "캐릭터 서버 로그";
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        _logScroll = EditorGUILayout.BeginScrollView(_logScroll, GUILayout.MinHeight(180), GUILayout.ExpandHeight(true));
        EditorGUILayout.SelectableLabel(_logText, EditorStyles.wordWrappedMiniLabel, GUILayout.ExpandHeight(true),
            GUILayout.MinHeight(EditorStyles.wordWrappedMiniLabel.CalcHeight(new GUIContent(_logText), position.width - 40)));
        EditorGUILayout.EndScrollView();
    }

    // ─────────────────────── 캐릭터 서버 프로세스 ───────────────────────

    private static bool IsVenvReady => File.Exists(VenvPython);

    private static bool IsSetupRunning => IsAlive(SessionState.GetInt(SetupPidKey, 0));

    private static bool IsCharacterServerRunning => IsAlive(SessionState.GetInt(PidKey, 0));

    private static bool IsAlive(int pid)
    {
        if (pid <= 0)
        {
            return false;
        }

        try
        {
            using (var process = Process.GetProcessById(pid))
            {
                return !process.HasExited;
            }
        }
        catch (ArgumentException)
        {
            return false; // 이미 종료된 PID
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void StartCharacterServer()
    {
        Directory.CreateDirectory(LogDir);
        // main.py는 로그를 콘솔에만 쓰므로 cmd로 파일에 리다이렉트한다 (PID = cmd, 중지는 프로세스 트리째).
        var info = new ProcessStartInfo("cmd.exe",
            $"/c \"\"{VenvPython}\" -u main.py --port {_config.httpPort} > \"{ServerLogPath}\" 2>&1\"")
        {
            WorkingDirectory = ServerDir,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.EnvironmentVariables["PYTHONUTF8"] = "1"; // 로그 파일을 UTF-8로

        try
        {
            using (var process = Process.Start(info))
            {
                SessionState.SetInt(PidKey, process.Id);
                Debug.Log($"[ServerControl] 캐릭터 서버 시작 (PID {process.Id}, port {_config.httpPort})");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[ServerControl] 캐릭터 서버 시작 실패: {e.Message}");
        }

        _logLength = -1;
        _nextPoll = 0;
    }

    private static void StopCharacterServer()
    {
        var pid = SessionState.GetInt(PidKey, 0);
        SessionState.EraseInt(PidKey);
        if (!IsAlive(pid))
        {
            return;
        }

        // venv의 python.exe는 실제 인터프리터를 자식 프로세스로 띄우므로 프로세스 트리째 종료한다.
        RunHidden("taskkill", $"/PID {pid} /T /F", waitMs: 5000);
        Debug.Log($"[ServerControl] 캐릭터 서버 중지 (PID {pid})");
    }

    private void RunSetup()
    {
        Directory.CreateDirectory(LogDir);
        // uv가 있으면 uv sync(페인팅 팀 README 방식), 없으면 py 런처 → PATH의 python으로 venv + pip. 출력은 setup.log로.
        var script = HasCommand("uv")
            ? "uv sync"
            : "(py -3 -m venv .venv || python -m venv .venv) && .venv\\Scripts\\python.exe -m pip install " + ServerDeps;
        var info = new ProcessStartInfo("cmd.exe", $"/c \"({script}) > \"{SetupLogPath}\" 2>&1\"")
        {
            WorkingDirectory = ServerDir,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        try
        {
            using (var process = Process.Start(info))
            {
                SessionState.SetInt(SetupPidKey, process.Id);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[ServerControl] 설치 실행 실패: {e.Message}");
        }

        _logLength = -1;
    }

    private void SeedTestCharacters()
    {
        var info = new ProcessStartInfo(VenvPython,
            $"-I tools/seed_test_characters.py --url http://127.0.0.1:{_config.httpPort} --samples \"{SamplesDir}\"")
        {
            WorkingDirectory = ProjectRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

        try
        {
            using (var process = Process.Start(info))
            {
                var output = process.StandardOutput.ReadToEnd(); // 4건 업로드라 금방 끝난다
                process.WaitForExit(10000);
                Debug.Log($"[ServerControl] 샘플 캐릭터 업로드 ({SamplesDir})\n{output}");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[ServerControl] 테스트 캐릭터 업로드 실패: {e.Message}");
        }

        _nextPoll = 0;
    }

    private static bool HasCommand(string name)
    {
        try
        {
            using (var process = Process.Start(new ProcessStartInfo("where", name)
                   {
                       UseShellExecute = false,
                       CreateNoWindow = true,
                       RedirectStandardOutput = true,
                   }))
            {
                process.StandardOutput.ReadToEnd();
                process.WaitForExit(3000);
                return process.ExitCode == 0;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void RunHidden(string exe, string args, int waitMs)
    {
        try
        {
            using (var process = Process.Start(new ProcessStartInfo(exe, args)
                   {
                       UseShellExecute = false,
                       CreateNoWindow = true,
                   }))
            {
                process.WaitForExit(waitMs);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[ServerControl] {exe} 실행 실패: {e.Message}");
        }
    }

    // ───────────────────────────── 게임 서버 ─────────────────────────────

    private static void PlayAsGameServer()
    {
        if (EditorApplication.isPlaying)
        {
            return;
        }

        SessionState.SetInt(NetworkBootstrap.EditorForcedRoleKey, (int)GameServerRole);
        EditorApplication.EnterPlaymode();
    }

    // ───────────────────────────── 상태/로그 ─────────────────────────────

    private void PollHttp()
    {
        if (_pollInFlight || !IsServerDirValid || !IsVenvReady)
        {
            return;
        }

        _pollInFlight = true;
        var request = UnityWebRequest.Get($"http://127.0.0.1:{_config.httpPort}/api/health");
        request.timeout = 1;
        request.SendWebRequest().completed += _ =>
        {
            if (request.result == UnityWebRequest.Result.Success)
            {
                _httpStatus = HttpStatus.Running;
                try
                {
                    _characterCount = JsonUtility.FromJson<Health>(request.downloadHandler.text)?.characters ?? 0;
                }
                catch (Exception)
                {
                    _characterCount = 0;
                }
            }
            else
            {
                _httpStatus = HttpStatus.NoResponse;
            }

            request.Dispose();
            _pollInFlight = false;
        };
    }

    private void RefreshLog()
    {
        var path = IsSetupRunning || (IsServerDirValid && !IsVenvReady) ? SetupLogPath : ServerLogPath;
        if (path != _logSourcePath)
        {
            _logSourcePath = path;
            _logLength = -1;
        }

        if (!File.Exists(path))
        {
            _logText = "(로그 없음)";
            return;
        }

        try
        {
            // 서버가 쓰는 중인 파일이므로 공유 모드로 연다.
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length == _logLength)
                {
                    return;
                }

                _logLength = stream.Length;
                using (var reader = new StreamReader(stream, DetectEncoding(path)))
                {
                    var lines = reader.ReadToEnd().Split('\n');
                    _logText = string.Join("\n", lines.Skip(Math.Max(0, lines.Length - MaxLogLines))).TrimEnd();
                }
            }

            _logScroll.y = float.MaxValue; // 새 줄이 오면 맨 아래로
        }
        catch (IOException)
        {
            // 다음 폴링에서 다시 읽는다.
        }
    }

    // 서버 로그는 UTF-8로 쓰지만, 설치 로그(cmd 리다이렉트)는 시스템 코드페이지(한국어 Windows: CP949)다.
    private static Encoding DetectEncoding(string path)
    {
        if (path == ServerLogPath)
        {
            return Encoding.UTF8;
        }

        try
        {
            return Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
        }
        catch (Exception)
        {
            return Encoding.UTF8;
        }
    }

    private static AppConfig LoadConfig()
    {
        var config = new AppConfig();
        var path = Path.Combine(Application.streamingAssetsPath, "config.json");
        try
        {
            if (File.Exists(path))
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), config);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ServerControl] config.json 읽기 실패, 기본값 사용: {e.Message}");
        }

        return config;
    }

    private static string[] GetLanIps()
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
            Debug.LogWarning($"[ServerControl] 네트워크 정보 읽기 실패: {e.Message}");
        }

        return result.Distinct().ToArray();
    }
}
