using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace JobExperienceWorld.Config
{
    /// <summary>
    /// config.json 내용. 필드 이름은 JSON 키와 같아야 한다 (JsonUtility).
    /// </summary>
    [Serializable]
    public class AppConfig
    {
        public string serverIp = "192.168.50.100";
        public int gamePort = 7777;
        public int httpPort = 8081;
        public bool debug = false;

        public string HttpBaseUrl => $"http://{serverIp}:{httpPort}";
    }

    /// <summary>
    /// config.json 로더.
    /// 1) persistentDataPath/config.json (adb로 덮어쓰기 가능) 우선
    /// 2) 없으면 StreamingAssets/config.json (Android에서는 APK 내부라 UnityWebRequest로 읽음)
    /// 3) 실행 인수(-serverIp 등)가 있으면 그 값이 최우선 (Windows 빌드 테스트용)
    /// </summary>
    public static class AppConfigLoader
    {
        private const string FileName = "config.json";

        public static AppConfig Current { get; private set; }

        // 이 프로젝트는 Play 진입 시 도메인 리로드가 꺼져 있어(Enter Play Mode Options) 정적 값이 이전 Play에서 남는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null; // config.json을 Play마다 다시 읽는다
        }

        public static IEnumerator Load(Action<AppConfig> onLoaded = null)
        {
            if (Current != null)
            {
                onLoaded?.Invoke(Current);
                yield break;
            }

            string json = null;

            var persistentPath = Path.Combine(Application.persistentDataPath, FileName);
            if (File.Exists(persistentPath))
            {
                json = File.ReadAllText(persistentPath);
                Debug.Log($"[AppConfig] {persistentPath} 사용");
            }
            else
            {
                var streamingPath = Path.Combine(Application.streamingAssetsPath, FileName);
                // Android의 StreamingAssets는 jar:file:// 경로, 그 외 플랫폼은 file:// 경로가 필요하다.
                var url = streamingPath.Contains("://") ? streamingPath : "file://" + streamingPath;

                using (var request = UnityWebRequest.Get(url))
                {
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        json = request.downloadHandler.text;
                        Debug.Log($"[AppConfig] {streamingPath} 사용");
                    }
                    else
                    {
                        Debug.LogWarning($"[AppConfig] config.json 읽기 실패 ({request.error}), 기본값 사용");
                    }
                }
            }

            var config = new AppConfig();
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(json, config);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[AppConfig] config.json 파싱 실패, 기본값 사용: {e.Message}");
                }
            }

            ApplyCommandLine(config, Environment.GetCommandLineArgs());
            // 동시에 여러 곳에서 Load하면 먼저 끝난 쪽 값을 모두가 쓴다
            // (늦게 끝난 쪽이 덮어쓰면 그 사이 고친 값 — 에디터 서버 IP 덮어쓰기 등 — 이 사라진다).
            if (Current == null)
            {
                Current = config;
            }

            onLoaded?.Invoke(Current);
        }

        // Windows 빌드용: -serverIp 127.0.0.1 -httpPort 8081 -gamePort 7777 로 config.json 값을 덮어쓴다.
        private static void ApplyCommandLine(AppConfig config, string[] args)
        {
            if (Array.IndexOf(args, "-debug") >= 0) config.debug = true;
            for (var i = 0; i < args.Length - 1; i++)
            {
                var value = args[i + 1];
                switch (args[i])
                {
                    case "-serverIp":
                        config.serverIp = value;
                        break;
                    case "-httpPort" when int.TryParse(value, out var httpPort):
                        config.httpPort = httpPort;
                        break;
                    case "-gamePort" when int.TryParse(value, out var gamePort):
                        config.gamePort = gamePort;
                        break;
                    default:
                        continue;
                }

                Debug.Log($"[AppConfig] 실행 인수 {args[i]} {value} 적용");
            }
        }
    }
}
