using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;

/// <summary>
/// 에디터 메뉴와 커맨드라인 양쪽에서 쓰는 빌드 진입점.
/// 커맨드라인: Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildQuest -logFile -
/// </summary>
public static class BuildScript
{
    private const string QuestOutputPath = "Builds/Quest/app.apk";
    private const string ServerOutputPath = "Builds/Server/JobExperienceServer.exe";
    private const string ClientOutputPath = "Builds/WindowsClient/JobExperienceClient.exe";

    // 릴리스 서명 키: 저장소 밖(두 저장소와 나란히) 둔다. 잃어버리면 Meta에 같은 앱 업데이트를 올릴 수 없다.
    private const string ReleaseKeystorePath = "../Keystore/jobexperience.keystore";
    private const string ReleasePasswordPath = "../Keystore/password.txt";
    private const string ReleaseKeyAlias = "jobexperience";

    [MenuItem("Tools/Build/Build Quest")]
    public static void BuildQuest()
    {
        var scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Fail("Build Settings에 활성화된 씬이 없습니다.");
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(QuestOutputPath));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = QuestOutputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };

        // 릴리스 키는 빌드 동안만 지정한다 (경로·비밀번호가 ProjectSettings에 남지 않게).
        var previousUseKeystore = PlayerSettings.Android.useCustomKeystore;
        var previousKeystoreName = PlayerSettings.Android.keystoreName;
        var previousAliasName = PlayerSettings.Android.keyaliasName;
        BuildReport report;
        try
        {
            if (File.Exists(ReleaseKeystorePath) && File.Exists(ReleasePasswordPath))
            {
                var password = File.ReadAllText(ReleasePasswordPath).Trim();
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(ReleaseKeystorePath);
                PlayerSettings.Android.keystorePass = password;
                PlayerSettings.Android.keyaliasName = ReleaseKeyAlias;
                PlayerSettings.Android.keyaliasPass = password;
                Debug.Log($"[BuildScript] 릴리스 키로 서명: {PlayerSettings.Android.keystoreName}");
            }
            else
            {
                Debug.LogWarning($"[BuildScript] 릴리스 키스토어가 없어 디버그 키로 서명합니다 (Meta 업로드 불가): {Path.GetFullPath(ReleaseKeystorePath)}");
            }

            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            PlayerSettings.Android.useCustomKeystore = previousUseKeystore;
            PlayerSettings.Android.keystoreName = previousKeystoreName;
            PlayerSettings.Android.keyaliasName = previousAliasName;
            PlayerSettings.Android.keystorePass = string.Empty;
            PlayerSettings.Android.keyaliasPass = string.Empty;
            AssetDatabase.SaveAssets(); // 빌드 시작 때 저장된 키 경로를 원래 값으로 다시 저장
        }

        var summary = report.summary;

        if (summary.result != BuildResult.Succeeded)
        {
            Fail($"빌드 실패: {summary.result}, 에러 {summary.totalErrors}개");
            return;
        }

        Debug.Log($"[BuildScript] 빌드 성공: {QuestOutputPath} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime})");
    }

    /// <summary>
    /// 서버 PC용 Windows 빌드. Dedicated Server 모듈 없이 일반 플레이어를 헤드리스로 실행한다:
    /// JobExperienceServer.exe -batchmode -nographics -server -logFile server.log
    /// 서버_관제.bat은 같은 exe를 창 모드로 띄워 관찰 카메라 + 운영 패널(ServerConsole)을 보여 준다.
    /// </summary>
    [MenuItem("Tools/Build/Build Server (Windows)")]
    public static void BuildServer()
    {
        if (BuildWindows(ServerOutputPath, "서버"))
        {
            WriteLauncher(ServerOutputPath, "서버_실행.bat",
                "-batchmode -nographics -server -logFile server.log");
            // 관제 앱 (지시서 017): 창 모드 서버 + 운영 패널, 캐릭터 서버(Python)도 켜고 끈다.
            WriteLauncher(ServerOutputPath, "서버_관제.bat",
                "-server -serverIp 127.0.0.1 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile server.log");
            // 지시서 058: 관제 앱 [업데이트 적용]이 실행하는 업데이트 스크립트
            File.Copy("tools/server_update.ps1", Path.Combine(Path.GetDirectoryName(ServerOutputPath), "server_update.ps1"), true);
            CopyAdb(Path.Combine(Path.GetDirectoryName(ServerOutputPath), "adb"));
        }
    }

    // 관제 앱 [Quest 모두 실행]용: 서버 PC에는 Unity가 없으므로 Unity SDK의 adb를 함께 넣는다.
    private static void CopyAdb(string target)
    {
        var source = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "SDK", "platform-tools");
        if (!File.Exists(Path.Combine(source, "adb.exe")))
        {
            Debug.LogWarning($"[BuildScript] adb를 찾지 못해 서버 빌드에 넣지 않았습니다: {source}");
            return;
        }

        Directory.CreateDirectory(target);
        foreach (var name in new[] { "adb.exe", "AdbWinApi.dll", "AdbWinUsbApi.dll", "libwinpthread-1.dll", "NOTICE.txt" })
        {
            var file = Path.Combine(source, name);
            if (File.Exists(file)) File.Copy(file, Path.Combine(target, name), true);
        }
    }

    /// <summary>
    /// 헤드셋 없이 PC에서 접속하는 데스크톱 클라이언트 (테스트용). 서버 빌드와 같은 Windows 플레이어이며,
    /// XR이 없으면 키보드·마우스 조작(PlayerLocomotion 데스크톱 모드)으로 동작한다.
    /// JobExperienceClient.exe -client -serverIp 127.0.0.1 -screen-fullscreen 0
    /// </summary>
    [MenuItem("Tools/Build/Build Windows Client")]
    public static void BuildWindowsClient()
    {
        if (BuildWindows(ClientOutputPath, "Windows 클라이언트"))
        {
            WriteLauncher(ClientOutputPath, "클라이언트_이PC서버.bat",
                "-client -serverIp 127.0.0.1 -screen-fullscreen 0 -screen-width 1280 -screen-height 720");
            WriteLauncher(ClientOutputPath, "클라이언트_config서버.bat",
                "-client -screen-fullscreen 0 -screen-width 1280 -screen-height 720");
        }
    }

    // StandaloneWindows64 빌드. 빌드 동안만 XR 자동 초기화를 꺼서 OpenXR(SteamVR/Link)이 뜨지 않게 한다.
    private static bool BuildWindows(string outputPath, string label)
    {
        var scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Fail("Build Settings에 활성화된 씬이 없습니다.");
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

        // Meta XR SDK(OVRDumpBuildInfo)가 빌드 후 이 파일을 덮어쓰기 없이 복사하므로, 같은 폴더에 다시 빌드하면 IOException이 난다.
        var metaBindings = Path.Combine(Path.GetDirectoryName(outputPath), "RuntimeActionBindings.json");
        if (File.Exists(metaBindings))
        {
            File.Delete(metaBindings);
        }

        var xrSettings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        var previousInitOnStart = xrSettings != null && xrSettings.InitManagerOnStart;
        if (xrSettings != null)
        {
            xrSettings.InitManagerOnStart = false;
        }

        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
        }
        finally
        {
            if (xrSettings != null)
            {
                xrSettings.InitManagerOnStart = previousInitOnStart;
                EditorUtility.SetDirty(xrSettings);
            }

            // 평소 작업 타겟(Quest)으로 복귀
            if (!Application.isBatchMode && EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }
        }

        var summary = report.summary;
        if (summary.result != BuildResult.Succeeded)
        {
            Fail($"{label} 빌드 실패: {summary.result}, 에러 {summary.totalErrors}개");
            return false;
        }

        Debug.Log($"[BuildScript] {label} 빌드 성공: {outputPath}");
        return true;
    }

    // 빌드 폴더에 실행 인수를 담은 .bat을 만든다 (더블클릭 실행용, 내용은 ASCII만 사용).
    private static void WriteLauncher(string exePath, string batName, string arguments)
    {
        var folder = Path.GetDirectoryName(exePath);
        var content = $"@echo off\r\ncd /d \"%~dp0\"\r\nstart \"\" \"{Path.GetFileName(exePath)}\" {arguments}\r\n";
        File.WriteAllText(Path.Combine(folder, batName), content, System.Text.Encoding.ASCII);
    }

    private static void Fail(string message)
    {
        Debug.LogError($"[BuildScript] {message}");
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
    }
}
