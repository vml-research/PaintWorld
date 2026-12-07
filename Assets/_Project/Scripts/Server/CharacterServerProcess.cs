using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 캐릭터 서버(3D_Paninting/Server/main.py, Python)를 서버 관제 앱에서 켜고 끈다.
    /// 에디터 ServerControlWindow의 프로세스 코드를 런타임용으로 옮긴 것 (에디터에서는 ControlEnabled = false, 상태만).
    /// 운영자가 멈추지 않았는데 끝나면 5초 뒤 다시 켜고, 1분 안에 3번 죽으면 멈춘다. 내가 켠 프로세스만 끈다.
    /// </summary>
    public class CharacterServerProcess
    {
        public const string DirPrefKey = "ServerConsole.CharacterServerDir";
        private const string ServerDeps = "fastapi uvicorn python-multipart"; // 3D_Paninting/Server/pyproject.toml
        private const float PollInterval = 1f, RestartDelay = 5f, CrashWindow = 60f;
        private const int MaxCrashes = 3, LogTailBytes = 64 * 1024, MaxLogLines = 200;

        [Serializable]
        private class Health
        {
            public string status;
            public int characters;
        }

        private readonly int _httpPort;
        private readonly List<float> _crashTimes = new List<float>();
        private Process _process, _setup;
        private bool _stopRequested, _autoStartPending, _pollInFlight;
        private float _nextPoll, _restartAt = -1f;
        private long _logLength = -1;

        public CharacterServerProcess(int httpPort, bool controlEnabled, bool autoStart)
        {
            _httpPort = httpPort;
            ControlEnabled = controlEnabled;
            _autoStartPending = controlEnabled && autoStart;
            ServerDir = FindServerDir();
        }

        /// <summary>false면 상태만 본다 (에디터: Server Control 창이 프로세스를 관리).</summary>
        public bool ControlEnabled { get; }
        public string ServerDir { get; private set; }
        public bool AutoRestart { get; set; } = true;
        public bool HttpRunning { get; private set; }
        public bool Polled { get; private set; }
        public int CharacterCount { get; private set; }
        public string Error { get; private set; }
        public string LogText { get; private set; } = "";

        public bool IsServerDirValid => !string.IsNullOrEmpty(ServerDir) && File.Exists(Path.Combine(ServerDir, "main.py"));
        public bool IsOwnRunning => IsAlive(_process);
        public bool IsSetupRunning => IsAlive(_setup);
        public bool HasVenv => IsServerDirValid && File.Exists(VenvPython);
        /// <summary>내가 켜지 않은 캐릭터 서버가 응답 중 (이 앱에서는 끄지 않는다).</summary>
        public bool IsExternal => HttpRunning && !IsOwnRunning;
        public string DataDir => IsServerDirValid ? Path.Combine(ServerDir, "data") : null;
        public static string LogPath => Path.Combine(ExeDir, "Logs", "character-server.log");

        private string VenvPython => Path.Combine(ServerDir, ".venv", "Scripts", "python.exe");
        // 빌드: <exe>_Data의 부모 = exe 폴더. 에디터: 프로젝트 폴더.
        private static string ExeDir => Path.GetDirectoryName(Application.dataPath);

        private static string FindServerDir()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-characterServerDir", StringComparison.OrdinalIgnoreCase))
                {
                    return Path.GetFullPath(args[i + 1]);
                }
            }

            var saved = PlayerPrefs.GetString(DirPrefKey, "");
            if (File.Exists(Path.Combine(saved, "main.py")))
            {
                return saved;
            }

            // 저장소 안 Builds/Server/에서 실행 → 세 단계 위가 두 저장소를 나란히 둔 폴더
            foreach (var relative in new[] { "../../../3D_Paninting/Server", "../../3D_Paninting/Server", "../3D_Paninting/Server", "3D_Paninting/Server" })
            {
                var dir = Path.GetFullPath(Path.Combine(ExeDir, relative));
                if (File.Exists(Path.Combine(dir, "main.py")))
                {
                    return dir;
                }
            }

            return saved;
        }

        public bool TrySetServerDir(string dir)
        {
            dir = dir?.Trim().Trim('"') ?? "";
            if (!File.Exists(Path.Combine(dir, "main.py")))
            {
                return false;
            }

            ServerDir = Path.GetFullPath(dir);
            PlayerPrefs.SetString(DirPrefKey, ServerDir);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>ServerConsole.Update에서 매 프레임 부른다.</summary>
        public void Tick()
        {
            var now = Time.unscaledTime;
            if (ControlEnabled)
            {
                WatchProcess(now);
            }

            if (now < _nextPoll)
            {
                return;
            }

            _nextPoll = now + PollInterval;
            PollHealth();
            RefreshLog();
        }

        private void WatchProcess(float now)
        {
            if (_process != null && !IsAlive(_process))
            {
                _process.Dispose();
                _process = null;
                if (!_stopRequested && AutoRestart)
                {
                    _crashTimes.Add(now);
                    _crashTimes.RemoveAll(t => now - t > CrashWindow);
                    if (_crashTimes.Count >= MaxCrashes)
                    {
                        Error = $"캐릭터 서버가 1분 안에 {MaxCrashes}번 꺼져서 자동 재시작을 멈췄어요. 로그를 확인하고 [시작]을 누르세요.";
                        Debug.LogError("[CharacterServer] " + Error);
                    }
                    else
                    {
                        Debug.LogWarning($"[CharacterServer] 캐릭터 서버가 꺼짐, {RestartDelay}초 뒤 다시 켬");
                        _restartAt = now + RestartDelay;
                    }
                }
            }

            if (_restartAt >= 0f && now >= _restartAt)
            {
                _restartAt = -1f;
                if (!IsOwnRunning && !_stopRequested)
                {
                    Start();
                }
            }

            if (_setup != null && !IsAlive(_setup))
            {
                _setup.Dispose();
                _setup = null;
                Debug.Log("[CharacterServer] 최초 설치 끝");
                if (HasVenv && !HttpRunning)
                {
                    Start();
                }
            }
        }

        public void Start()
        {
            if (!ControlEnabled || IsOwnRunning || !IsServerDirValid)
            {
                return;
            }

            string command;
            if (HasVenv)
            {
                command = $"\"{VenvPython}\" -u main.py --port {_httpPort}";
            }
            else if (HasCommand("uv"))
            {
                command = $"uv run main.py --port {_httpPort}";
            }
            else
            {
                Error = "Python 가상환경(.venv)도 uv도 없어요. [최초 설치]를 누르세요.";
                return;
            }

            _stopRequested = false;
            _restartAt = -1f;
            Error = null;
            // main.py는 로그를 콘솔에만 쓰므로 cmd로 파일에 이어 쓴다 (PID = cmd, 중지는 프로세스 트리째).
            _process = Launch(command);
            if (_process != null)
            {
                Debug.Log($"[CharacterServer] 시작 (PID {_process.Id}, port {_httpPort}, {ServerDir})");
            }
        }

        public void Stop()
        {
            _stopRequested = true;
            _restartAt = -1f;
            _crashTimes.Clear();
            Kill(ref _process);
            Kill(ref _setup);
        }

        /// <summary>uv가 있으면 uv sync, 없으면 py 런처 → PATH python으로 venv + pip (Server Control 창과 같은 명령).</summary>
        public void RunSetup()
        {
            if (!ControlEnabled || IsSetupRunning || !IsServerDirValid)
            {
                return;
            }

            var script = HasCommand("uv")
                ? "uv sync"
                : "(py -3 -m venv .venv || python -m venv .venv) && .venv\\Scripts\\python.exe -m pip install " + ServerDeps;
            Error = null;
            _setup = Launch(script);
        }

        /// <summary>앱 종료 때: 내가 켠 프로세스만 끈다.</summary>
        public void Dispose()
        {
            _stopRequested = true;
            Kill(ref _process);
            Kill(ref _setup);
        }

        private Process Launch(string command)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            var info = new ProcessStartInfo("cmd.exe", $"/c \"chcp 65001 >nul & ({command}) >> \"{LogPath}\" 2>&1\"")
            {
                WorkingDirectory = ServerDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            info.EnvironmentVariables["PYTHONUTF8"] = "1"; // 로그 파일을 UTF-8로

            try
            {
                _logLength = -1;
                _nextPoll = 0f;
                return Process.Start(info);
            }
            catch (Exception e)
            {
                Error = "실행 실패: " + e.Message;
                Debug.LogError("[CharacterServer] " + Error);
                return null;
            }
        }

        private static void Kill(ref Process process)
        {
            if (process == null)
            {
                return;
            }

            if (IsAlive(process))
            {
                // venv의 python.exe는 실제 인터프리터를 자식으로 띄우므로 트리째 끈다.
                RunHidden("taskkill", $"/PID {process.Id} /T /F", 5000);
                Debug.Log($"[CharacterServer] 중지 (PID {process.Id})");
            }

            process.Dispose();
            process = null;
        }

        private static bool IsAlive(Process process)
        {
            try
            {
                return process != null && !process.HasExited;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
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
                using (var process = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }))
                {
                    process.WaitForExit(waitMs);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[CharacterServer] {exe} 실행 실패: {e.Message}");
            }
        }

        private void PollHealth()
        {
            if (_pollInFlight)
            {
                return;
            }

            _pollInFlight = true;
            var request = UnityWebRequest.Get($"http://127.0.0.1:{_httpPort}/api/health");
            request.timeout = 2;
            request.SendWebRequest().completed += _ =>
            {
                HttpRunning = request.result == UnityWebRequest.Result.Success;
                if (HttpRunning)
                {
                    try
                    {
                        CharacterCount = JsonUtility.FromJson<Health>(request.downloadHandler.text)?.characters ?? 0;
                    }
                    catch (Exception)
                    {
                        CharacterCount = 0;
                    }
                }

                request.Dispose();
                _pollInFlight = false;
                Polled = true;

                // 처음 확인했을 때 이미 누가 켜 둔 서버가 응답하면 새로 켜지 않는다 (8081 충돌).
                if (_autoStartPending)
                {
                    _autoStartPending = false;
                    if (!HttpRunning)
                    {
                        if (HasVenv || HasCommand("uv"))
                        {
                            Start();
                        }
                        else
                        {
                            Error = "캐릭터 서버 설치가 필요해요. [최초 설치]를 누르세요.";
                        }
                    }
                }
            };
        }

        private void RefreshLog()
        {
            var path = LogPath;
            if (!File.Exists(path))
            {
                LogText = ControlEnabled ? "(로그 없음)" : "(에디터: 캐릭터 서버 로그는 Server Control 창에서 봅니다)";
                return;
            }

            try
            {
                // 서버가 쓰는 중인 파일이라 공유 모드로 열고, 끝 64KB만 읽는다.
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length == _logLength)
                    {
                        return;
                    }

                    _logLength = stream.Length;
                    var start = Math.Max(0, stream.Length - LogTailBytes);
                    stream.Seek(start, SeekOrigin.Begin);
                    var bytes = new byte[stream.Length - start];
                    var read = stream.Read(bytes, 0, bytes.Length);
                    var lines = Encoding.UTF8.GetString(bytes, 0, read).Replace("\r", "").Split('\n');
                    var from = Math.Max(start > 0 ? 1 : 0, lines.Length - MaxLogLines); // 잘린 첫 줄은 버림
                    LogText = string.Join("\n", lines, from, lines.Length - from).TrimEnd();
                }
            }
            catch (IOException)
            {
                // 다음 폴링에서 다시 읽는다.
            }
        }
    }
}
