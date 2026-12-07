using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// USB로 연결된 Quest 목록과 설치된 앱을 보고, Builds/Quest/app.apk를 설치한다.
/// 같은 빌드인지는 기기 base.apk와 로컬 APK의 SHA-256으로 본다 (versionCode는 빌드마다 올리지 않으므로).
/// 설치는 tools/deploy.ps1에 맡긴다 (서명 불일치·버전 낮음이면 기기 config.json을 지키며 지우고 다시 설치).
/// </summary>
public class QuestDeviceWindow : EditorWindow
{
    private const string ApkPath = "Builds/Quest/app.apk";
    private const string DeployScript = "tools/deploy.ps1";
    private const string PackageName = "com.jobexperience.world";

    private class ApkInfo
    {
        public string Version;
        public DateTime Time;
        public string Sha;
    }

    private class Device
    {
        public string Serial;
        public string State;
        public string Model;
        public string Version;     // null = 앱 없음
        public string InstallTime;
        public string Sha;
        public string Result;      // 마지막 설치 결과
    }

    private ApkInfo _apk;
    private List<Device> _devices = new List<Device>();
    private string _status = "";
    private bool _refreshing;
    private string _installing; // 설치·삭제 중인 대상 (serial, 모두면 "*"), 대기는 null 또는 빈 문자열(에디터 리로드 후)
    private Vector2 _scroll;

    // 설치 때 기기 persistentDataPath에 넣을 config.json. 비우면 APK 안의 config.json을 꺼내 넣는다
    // (기기에 예전에 push한 config.json이 APK 값보다 우선하므로, 넣지 않으면 새 APK의 서버 주소가 안 먹는다).
    [SerializeField] private string _configPath = "";

    private static string SdkRoot => Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "SDK");

    // deploy.ps1과 같은 adb: Unity에 들어 있는 것, 없으면 PATH의 adb
    private static string AdbPath
    {
        get
        {
            var path = Path.Combine(SdkRoot, "platform-tools", "adb.exe");
            return File.Exists(path) ? path : "adb";
        }
    }

    private static string AaptPath
    {
        get
        {
            var buildTools = Path.Combine(SdkRoot, "build-tools");
            return Directory.Exists(buildTools)
                ? Directory.GetDirectories(buildTools).OrderByDescending(d => d)
                    .Select(d => Path.Combine(d, "aapt2.exe")).FirstOrDefault(File.Exists)
                : null;
        }
    }

    [MenuItem("Tools/Build/Quest Devices")]
    public static void Open() => GetWindow<QuestDeviceWindow>("Quest Devices");

    private void OnEnable() => Refresh();

    private void OnGUI()
    {
        EditorGUILayout.LabelField("APK", EditorStyles.boldLabel);
        if (_apk == null)
        {
            EditorGUILayout.HelpBox($"{ApkPath} 가 없습니다. Tools/Build/Build Quest 로 먼저 빌드하세요.", MessageType.Warning);
        }
        else
        {
            EditorGUILayout.LabelField(ApkPath, $"{_apk.Version ?? "버전 모름"} · 빌드 {_apk.Time:yyyy-MM-dd HH:mm} · {Short(_apk.Sha)}");
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            _configPath = EditorGUILayout.TextField(new GUIContent("config.json", "설치할 때 기기에 넣을 config.json. 비우면 APK에 들어간 config.json을 넣는다 (기기에 남은 예전 설정을 덮어씀)."), _configPath);
            if (GUILayout.Button("선택", GUILayout.Width(50)))
            {
                var picked = EditorUtility.OpenFilePanel("config.json 선택", Path.GetDirectoryName(Path.GetFullPath(ApkPath)), "json");
                if (!string.IsNullOrEmpty(picked))
                {
                    _configPath = picked;
                }
            }
            if (GUILayout.Button("비우기", GUILayout.Width(50)))
            {
                _configPath = "";
                GUI.FocusControl(null);
            }
        }

        if (_configPath.Length > 0 && !File.Exists(_configPath))
        {
            EditorGUILayout.HelpBox("config.json 파일이 없습니다.", MessageType.Error);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(_refreshing || !string.IsNullOrEmpty(_installing)))
            {
                if (GUILayout.Button(_refreshing ? "확인 중..." : "새로고침", GUILayout.Width(100)))
                {
                    Refresh();
                }
            }

            using (new EditorGUI.DisabledScope(!CanInstall || !_devices.Any(d => d.State == "device")))
            {
                if (GUILayout.Button("모두 설치", GUILayout.Width(100)))
                {
                    Install(null);
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(!string.IsNullOrEmpty(_installing) ? "작업 중..." : _status);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"연결된 기기 {_devices.Count}대", EditorStyles.boldLabel);
        if (_devices.Count == 0 && !_refreshing)
        {
            EditorGUILayout.HelpBox("USB로 연결된 기기가 없습니다. 케이블·개발자 모드·USB 디버깅 허용을 확인하세요.", MessageType.Info);
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (var device in _devices)
        {
            DrawDevice(device);
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.HelpBox("앱 이름을 바꾸려면 Player Settings의 Product Name을 변경한 뒤 APK를 새로 빌드해 설치하세요. 완전 삭제 후에도 목록에 이름만 남으면 Quest를 재부팅하세요.", MessageType.Info);
    }

    private void DrawDevice(Device device)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{device.Model ?? "?"}  {device.Serial}", EditorStyles.boldLabel);
                var busy = _installing == device.Serial || _installing == "*";
                using (new EditorGUI.DisabledScope(!CanInstall || device.State != "device"))
                {
                    if (GUILayout.Button(busy ? "진행 중..." : "설치", GUILayout.Width(90)))
                    {
                        Install(device.Serial);
                    }
                }

                using (new EditorGUI.DisabledScope(_refreshing || !string.IsNullOrEmpty(_installing) || device.State != "device" || device.Version == null))
                {
                    if (GUILayout.Button("완전 삭제", GUILayout.Width(90)) &&
                        EditorUtility.DisplayDialog("앱 완전 삭제", $"{device.Model} {device.Serial}에서 {PackageName} 앱과 로컬 데이터를 삭제하고, 패키지가 남아 있는지 확인합니다.\n기기의 config.json도 삭제되며 복원하지 않습니다.", "완전 삭제", "취소"))
                    {
                        Uninstall(device.Serial);
                    }
                }
            }

            if (device.State != "device")
            {
                Colored($"상태 '{device.State}' — 헤드셋 안에서 USB 디버깅을 허용하세요.", Color.yellow);
            }
            else if (device.Version == null)
            {
                Colored("앱 없음", Color.yellow);
            }
            else
            {
                EditorGUILayout.LabelField("설치됨", $"{device.Version} · 설치 {device.InstallTime} · {Short(device.Sha)}");
                if (_apk != null)
                {
                    var same = device.Sha != null && device.Sha == _apk.Sha;
                    Colored(same ? "APK와 같은 빌드" : "APK와 다른 빌드 — 설치하면 바뀝니다", same ? Color.green : Color.yellow);
                }
            }

            if (!string.IsNullOrEmpty(device.Result))
            {
                Colored($"결과: {device.Result}", device.Result.EndsWith("성공") ? Color.green : Color.red);
            }
        }
    }

    private static void Colored(string text, Color color)
    {
        var previous = GUI.contentColor;
        GUI.contentColor = color;
        EditorGUILayout.LabelField(text);
        GUI.contentColor = previous;
    }

    private bool CanInstall => _apk != null && !_refreshing && string.IsNullOrEmpty(_installing) && (_configPath.Length == 0 || File.Exists(_configPath));

    private static string Short(string sha) => string.IsNullOrEmpty(sha) ? "" : sha.Substring(0, Math.Min(8, sha.Length));

    private async void Refresh()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        string adb = AdbPath, aapt = AaptPath, apkPath = Path.GetFullPath(ApkPath);
        try
        {
            var apkTask = Task.Run(() => ReadApk(apkPath, aapt));
            var devices = await Task.Run(() => ReadDevices(adb));
            _apk = await apkTask;
            foreach (var device in devices)
            {
                device.Result = _devices.FirstOrDefault(d => d.Serial == device.Serial)?.Result;
            }
            _devices = devices;
            _status = $"확인 {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception e)
        {
            _status = "확인 실패 (Console 참고)";
            Debug.LogException(e);
        }
        finally
        {
            _refreshing = false;
        }

        if (this != null)
        {
            Repaint();
        }
    }

    // APK의 assets/config.json을 Library/QuestDevices/apk-config.json으로 꺼낸다. 없으면 null (기기 설정 유지).
    private static string ExtractApkConfig()
    {
        try
        {
            using (var zip = new ZipArchive(File.OpenRead(ApkPath), ZipArchiveMode.Read))
            {
                var entry = zip.GetEntry("assets/config.json");
                if (entry == null)
                {
                    Debug.LogWarning("[QuestDevices] APK에 assets/config.json이 없어 기기 config.json을 그대로 둡니다.");
                    return null;
                }

                var path = Path.GetFullPath(Path.Combine("Library", "QuestDevices", "apk-config.json"));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var source = entry.Open())
                using (var target = File.Create(path))
                {
                    source.CopyTo(target);
                }

                Debug.Log($"[QuestDevices] 기기에 APK config.json을 넣습니다: {File.ReadAllText(path).Trim()}");
                return path;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[QuestDevices] APK config.json 꺼내기 실패, 기기 config.json을 그대로 둡니다: {e.Message}");
            return null;
        }
    }

    // serial == null 이면 연결된 모든 기기
    private async void Install(string serial)
    {
        _installing = serial ?? "*";
        var script = Path.GetFullPath(DeployScript);
        var config = _configPath.Length > 0 ? Path.GetFullPath(_configPath) : ExtractApkConfig();
        var command = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " +
                      $"& '{script}' -Apk '{Path.GetFullPath(ApkPath)}' -Adb '{AdbPath}'" +
                      (serial != null ? $" -Serial '{serial}'" : "") +
                      (config != null ? $" -Config '{config}'" : "") + "; exit $LASTEXITCODE";
        var args = $"-NoProfile -ExecutionPolicy Bypass -Command \"{command}\"";

        var (exitCode, output) = await Task.Run(() => Run("powershell.exe", args));
        _installing = null;

        // deploy.ps1 마지막 요약: "<serial>   성공" / "<serial>   실패: ..."
        var summary = output.Split('\n').SkipWhile(l => !l.Contains("배포 결과")).Skip(1);
        foreach (var line in summary)
        {
            var device = _devices.FirstOrDefault(d => line.StartsWith(d.Serial + " "));
            if (device != null)
            {
                device.Result = line.Substring(device.Serial.Length).Trim();
            }
        }

        var message = $"[QuestDeviceWindow] deploy.ps1 종료 코드 {exitCode}\n{output}";
        if (exitCode == 0)
        {
            Debug.Log(message);
        }
        else
        {
            Debug.LogWarning(message);
        }

        if (this != null)
        {
            Refresh();
        }
    }

    private async void Uninstall(string serial)
    {
        _installing = serial;
        var adb = AdbPath;
        Repaint();
        try
        {
            await Task.Run(() => UninstallAndVerify(serial, args => Run(adb, args)));
            var device = _devices.FirstOrDefault(d => d.Serial == serial);
            if (device != null)
            {
                device.Result = "완전 삭제 및 패키지 부재 확인 성공";
                device.Version = null;
                device.InstallTime = null;
                device.Sha = null;
            }
            Debug.Log($"[QuestDeviceWindow] {serial}: {PackageName} 완전 삭제 및 패키지 부재 확인 성공");
        }
        catch (Exception e)
        {
            var device = _devices.FirstOrDefault(d => d.Serial == serial);
            if (device != null)
            {
                device.Result = $"완전 삭제/확인 실패: {e.Message}";
            }
            Debug.LogWarning($"[QuestDeviceWindow] {serial} 앱 완전 삭제/확인 실패: {e.Message}");
        }
        finally
        {
            _installing = null;
            if (this != null)
            {
                Refresh();
            }
        }
    }

    private static void UninstallAndVerify(string serial, Func<string, (int exitCode, string output)> run)
    {
        // -k 및 --user 없이 삭제: 앱 데이터 유지나 특정 사용자만 삭제하지 않는다.
        var removal = run($"-s {serial} uninstall {PackageName}");
        if (removal.exitCode != 0 || !removal.output.Split('\n').Any(line => line.Trim() == "Success"))
        {
            throw new InvalidOperationException($"삭제 명령 실패 (종료 코드 {removal.exitCode}): {removal.output.Trim()}");
        }

        // -u는 데이터가 남은 제거 패키지도 포함한다. 필터는 부분 일치라 전체 이름을 비교한다.
        var verification = run($"-s {serial} shell pm list packages -u {PackageName}");
        var lines = verification.output.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
        if (verification.exitCode != 0 || lines.Any(line => !line.StartsWith("package:", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"삭제 후 확인 실패 (종료 코드 {verification.exitCode}): {verification.output.Trim()}");
        }
        if (lines.Any(line => line == $"package:{PackageName}"))
        {
            throw new InvalidOperationException($"삭제 후에도 {PackageName} 패키지가 남아 있습니다. Quest를 재부팅한 뒤 다시 시도하세요.");
        }
    }

    private static ApkInfo ReadApk(string apkPath, string aapt)
    {
        if (!File.Exists(apkPath))
        {
            return null;
        }

        var info = new ApkInfo { Time = File.GetLastWriteTime(apkPath) };
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(apkPath))
        {
            info.Sha = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        if (aapt != null)
        {
            var badging = Run(aapt, $"dump badging \"{apkPath}\"").output;
            var match = Regex.Match(badging, @"versionCode='(\d+)' versionName='([^']*)'");
            if (match.Success)
            {
                info.Version = $"{match.Groups[2].Value} ({match.Groups[1].Value})";
            }
        }

        return info;
    }

    private static List<Device> ReadDevices(string adb)
    {
        var devices = new List<Device>();
        foreach (var line in Run(adb, "devices -l").output.Split('\n').Skip(1))
        {
            var match = Regex.Match(line, @"^(\S+)\s+(\S+)(?:.*\bmodel:(\S+))?");
            if (!match.Success)
            {
                continue;
            }

            var device = new Device
            {
                Serial = match.Groups[1].Value,
                State = match.Groups[2].Value,
                Model = match.Groups[3].Success ? match.Groups[3].Value.Replace('_', ' ') : null,
            };
            devices.Add(device);
            if (device.State != "device")
            {
                continue;
            }

            var dump = Run(adb, $"-s {device.Serial} shell dumpsys package {PackageName}").output;
            var code = Regex.Match(dump, @"versionCode=(\d+)");
            if (!code.Success)
            {
                continue; // 앱 없음
            }

            device.Version = $"{Regex.Match(dump, @"versionName=(\S+)").Groups[1].Value} ({code.Groups[1].Value})";
            device.InstallTime = Regex.Match(dump, @"lastUpdateTime=([^\r\n]+)").Groups[1].Value.Trim();

            var apkOnDevice = Regex.Match(Run(adb, $"-s {device.Serial} shell pm path {PackageName}").output, @"package:(\S+)").Groups[1].Value;
            if (apkOnDevice.Length > 0)
            {
                var sha = Run(adb, $"-s {device.Serial} shell sha256sum '{apkOnDevice}'").output.Trim().Split(' ')[0];
                device.Sha = Regex.IsMatch(sha, "^[0-9a-f]{64}$") ? sha : null;
            }
        }

        return devices;
    }

    private static (int exitCode, string output) Run(string exe, string args)
    {
        var info = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        using (var process = Process.Start(info))
        {
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output.Replace("\r", "") + error.Result.Replace("\r", ""));
        }
    }
}
