using System.Collections;
using JobExperienceWorld.Config;
using JobExperienceWorld.Network;
using JobExperienceWorld.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace JobExperienceWorld.DebugTools
{
    public class DebugPanel : MonoBehaviour
    {
        public static DebugPanel Instance { get; private set; }
        public DebugStats Stats { get; private set; }
        public static DebugCheats LocalCheats => NetworkPlayer.Local != null ? NetworkPlayer.Local.GetComponent<DebugCheats>() : null;
        private bool _open;
        private bool _showStats;
        private int _tab;
        private int _filter;
        private Rect _window = new Rect(10, 40, 420, 480);
        private Vector2 _scroll;
        private static bool Desktop => PlayerLocomotion.Local != null ? PlayerLocomotion.Local.IsDesktopMode : !XRSettings.isDeviceActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            // Android 설정은 비동기로 읽는다. debug 값을 읽은 뒤 생성 여부를 정한다.
            var go = new GameObject("DebugPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugPanel>();
        }

        private IEnumerator Start()
        {
            yield return AppConfigLoader.Load();
            if (!DebugFlags.Enabled || Instance != null) { Destroy(gameObject); yield break; }
            Instance = this;
            Stats = gameObject.AddComponent<DebugStats>();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        public static void ToggleFly()
        {
            var movement = PlayerLocomotion.Local;
            if (DebugFlags.Enabled && movement != null) movement.DebugFly = !movement.DebugFly;
        }

        public static void CycleSpeed()
        {
            var movement = PlayerLocomotion.Local;
            if (DebugFlags.Enabled && movement != null)
                movement.DebugSpeedMultiplier = movement.DebugSpeedMultiplier >= 4f ? 1f : movement.DebugSpeedMultiplier * 2f;
        }

        public static string Connection
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsListening) return "미연결";
                return nm.IsHost ? "Host" : nm.IsServer ? "Server" : nm.IsConnectedClient ? $"Client {nm.LocalClientId}" : "연결 중";
            }
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        private void Update()
        {
            if (Instance != this || !DebugFlags.Enabled || !Desktop) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame) _open = !_open;
            if (keyboard.f2Key.wasPressedThisFrame) _showStats = !_showStats;
            if (keyboard.f3Key.wasPressedThisFrame) ToggleFly();
            if (keyboard.f4Key.wasPressedThisFrame) CycleSpeed();
            var cheats = LocalCheats;
            if (cheats == null || !cheats.IsSpawned) return;
            if (keyboard.f5Key.wasPressedThisFrame) cheats.RequestGod(!cheats.God);
            if (keyboard.f6Key.wasPressedThisFrame) cheats.RequestInfiniteInk(!cheats.InfiniteInk);
            if (keyboard.f7Key.wasPressedThisFrame) cheats.RequestSelfDown();
            if (keyboard.f8Key.wasPressedThisFrame) cheats.RequestInstantRespawn();
        }

        private void OnGUI()
        {
            if (Instance != this || !DebugFlags.Enabled || !Desktop) return;
            if (_showStats && Stats != null) GUI.Label(new Rect(Mathf.Max(0, Screen.width - 760), 10, 750, 25), Stats.Line);
            if (_open) _window = GUI.Window(GetInstanceID(), _window, DrawWindow, "디버그 · F1 닫기");
        }

        private void DrawWindow(int id)
        {
            _tab = GUILayout.Toolbar(_tab, new[] { "이동", "치트", "성능", "로그" });
            _scroll = GUILayout.BeginScrollView(_scroll);
            if (_tab == 0)
            {
                for (var i = 0; i < DebugTeleports.All.Length; i++)
                    if (GUILayout.Button(DebugTeleports.All[i].Name)) DebugTeleports.TryTeleport(i);
                var movement = PlayerLocomotion.Local;
                GUI.enabled = movement != null;
                if (GUILayout.Button($"날기: {(movement != null && movement.DebugFly ? "켜짐" : "꺼짐")} · F3")) ToggleFly();
                if (GUILayout.Button($"속도 ×{(movement != null ? movement.DebugSpeedMultiplier : 1f)} · F4")) CycleSpeed();
                GUI.enabled = true;
            }
            else if (_tab == 1)
            {
                var cheats = LocalCheats;
                GUI.enabled = cheats != null && cheats.IsSpawned;
                if (GUILayout.Button($"무적: {(cheats != null && cheats.God ? "켜짐" : "꺼짐")} · F5")) cheats.RequestGod(!cheats.God);
                if (GUILayout.Button($"무한 잉크: {(cheats != null && cheats.InfiniteInk ? "켜짐" : "꺼짐")} · F6")) cheats.RequestInfiniteInk(!cheats.InfiniteInk);
                if (GUILayout.Button("스스로 다운 · F7")) cheats.RequestSelfDown();
                if (GUILayout.Button("즉시 부활 · F8")) cheats.RequestInstantRespawn();
                if (GUILayout.Button("필살기 가득")) cheats.RequestFillSpecial();
                GUI.enabled = true;
            }
            else if (_tab == 2)
            {
                GUILayout.Label(Stats != null ? Stats.Line : "측정 중");
                GUILayout.Label(Connection);
            }
            else
            {
                _filter = GUILayout.Toolbar(_filter, new[] { "All", "Warning", "Error" });
                GUILayout.Label(LogShipper.Status);
                foreach (var line in LogShipper.Recent)
                {
                    var error = line.Level == LogType.Error || line.Level == LogType.Exception || line.Level == LogType.Assert;
                    if (_filter == 1 && line.Level != LogType.Warning) continue;
                    if (_filter == 2 && !error) continue;
                    GUILayout.Label(line.ToString());
                }
            }
            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0, 0, 420, 20));
        }
#endif
    }
}
