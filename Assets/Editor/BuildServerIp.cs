using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using JobExperienceWorld.Config;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 빌드할 때 StreamingAssets/config.json의 serverIp를 "빌드하는 PC의 LAN IP"로 바꿔 넣고, 빌드가 끝나면 원래대로 되돌린다.
/// Quest(Android)·Windows 빌드 모두, 메뉴 빌드(BuildScript)와 File > Build 모두에 적용된다.
/// 끄려면 메뉴 Tools/Build/Use This PC IP As Server 체크 해제 (그러면 config.json 값 그대로).
/// 행사 때 Quest에 adb로 넣은 persistentDataPath/config.json은 여전히 이 값보다 우선한다.
/// </summary>
[InitializeOnLoad]
public class BuildServerIp : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    private const string MenuPath = "Tools/Build/Use This PC IP As Server";
    private const string PrefKey = "JobExperience.BuildUseThisPcIp";
    private const string ConfigPath = "Assets/StreamingAssets/config.json";
    private static readonly string BackupPath = Path.Combine("Library", "BuildServerIp", "config.json.bak");

    public int callbackOrder => 0;

    public static bool IsEnabled => Enabled;

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    // 빌드가 실패해 후처리가 불리지 않았으면, 다음 스크립트 로드 때 원본을 되돌린다.
    static BuildServerIp()
    {
        EditorApplication.delayCall += () =>
        {
            if (!BuildPipeline.isBuildingPlayer)
            {
                Restore();
            }
        };
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        Debug.Log(Enabled
            ? $"[BuildServerIp] 빌드 시 서버 IP = 이 PC IP ({FindLanIp() ?? "찾지 못함"})"
            : "[BuildServerIp] 빌드 시 config.json의 serverIp를 그대로 사용");
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!Enabled || !File.Exists(ConfigPath))
        {
            return;
        }

        var ip = FindLanIp();
        if (ip == null)
        {
            Debug.LogWarning("[BuildServerIp] 이 PC의 LAN IP를 찾지 못해 config.json의 serverIp를 그대로 씁니다.");
            return;
        }

        var original = File.ReadAllText(ConfigPath);
        var config = new AppConfig();
        JsonUtility.FromJsonOverwrite(original, config);

        Directory.CreateDirectory(Path.GetDirectoryName(BackupPath));
        File.WriteAllText(BackupPath, original);

        var previous = config.serverIp;
        config.serverIp = ip;
        File.WriteAllText(ConfigPath, JsonUtility.ToJson(config));
        Debug.Log($"[BuildServerIp] {report.summary.platform} 빌드의 서버 주소: {previous} → {ip} " +
                  $"(게임 UDP {config.gamePort}, 캐릭터 HTTP {config.httpPort})");
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        Restore();
    }

    private static void Restore()
    {
        if (!File.Exists(BackupPath))
        {
            return;
        }

        File.WriteAllText(ConfigPath, File.ReadAllText(BackupPath));
        File.Delete(BackupPath);
    }

    /// <summary>
    /// 기본 게이트웨이가 있는(=공유기에 연결된) 활성 네트워크의 IPv4. 가상 어댑터(Hyper-V 등)와 루프백은 뺀다.
    /// </summary>
    public static string FindLanIp()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(nic => nic.OperationalStatus == OperationalStatus.Up &&
                              nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                              nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .Select(nic => nic.GetIPProperties())
                .Where(props => props.GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any)))
                .SelectMany(props => props.UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString())
                .FirstOrDefault();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[BuildServerIp] 네트워크 정보 읽기 실패: {e.Message}");
            return null;
        }
    }
}
