using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using JobExperienceWorld.Config;
using JobExperienceWorld.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Networking;

namespace JobExperienceWorld.DebugTools
{
    public static class LogShipper
    {
        public readonly struct RecentLine
        {
            public readonly LogType Level;
            public readonly string Message;
            public RecentLine(LogType level, string message) { Level = level; Message = message; }
            public override string ToString() => $"[{Level}] {Message}";
        }

        private readonly struct Raw
        {
            public readonly string Time;
            public readonly LogType Level;
            public readonly string Message;
            public readonly string Stack;
            public Raw(string time, LogType level, string message, string stack) { Time = time; Level = level; Message = message; Stack = stack; }
        }

        [Serializable]
        public class LogEntry
        {
            public string t, level, msg, stack;
            public int count = 1;
        }

        [Serializable]
        public class LogBatch
        {
            public string device, platform, role, appVersion;
            public long clientId;
            public int characterId, dropped;
            public LogEntry[] entries;
        }

        private static readonly ConcurrentQueue<Raw> _queue = new ConcurrentQueue<Raw>();
        private static readonly List<RecentLine> _recent = new List<RecentLine>();
        private static readonly List<LogEntry> _pending = new List<LogEntry>();
        private static LogShipperRunner _runner;
        public static IReadOnlyList<RecentLine> Recent => _recent;
        public static int Sent { get; private set; }
        public static int Failures { get; private set; }
        public static int Dropped { get; private set; }
        public static int ErrorCount { get; private set; }
        public static string Status => $"보냄 {Sent} · 실패 {Failures} · 버림 {Dropped}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            Application.quitting -= OnQuitting;
            _runner = null;
            while (_queue.TryDequeue(out _)) { }
            _recent.Clear();
            _pending.Clear();
            Sent = Failures = Dropped = ErrorCount = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (_runner != null) return;
            Application.logMessageReceivedThreaded += OnLog;
            Application.quitting += OnQuitting;
            var go = new GameObject("LogShipper") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<LogShipperRunner>();
            _pending.Add(new LogEntry { t = UtcNow(), level = "Log", msg = $"start {Application.version} {Application.platform} {Role()} {SystemInfo.deviceModel}", stack = "" });
        }

        private static string UtcNow() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
        private static string Cut(string value, int size) => string.IsNullOrEmpty(value) ? "" : value.Length > size ? value.Substring(0, size) : value;
        private static void OnLog(string message, string stack, LogType level) => _queue.Enqueue(new Raw(UtcNow(), level, message, stack));
        private static void OnQuitting() { if (_runner != null) _runner.Flush(); }

        private static string Role()
        {
            var nm = NetworkManager.Singleton;
            return nm == null || !nm.IsListening ? "?" : nm.IsHost ? "Host" : nm.IsServer ? "Server" : "Client";
        }

        /// <summary>서버에 보내는 기기 이름 (quest-1a2b3c4d 형식, 사진 업로드도 같은 이름)</summary>
        public static string Device()
        {
            var id = SystemInfo.deviceUniqueIdentifier ?? "";
            var hex = new StringBuilder();
            foreach (var c in id.ToLowerInvariant())
            {
                if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')) hex.Append(c);
                if (hex.Length == 8) break;
            }
            if (hex.Length == 0) hex.Append(id.GetHashCode().ToString("x8"));
            return (Application.isEditor ? "editor" : Application.platform == RuntimePlatform.Android ? "quest" : "win") + "-" + hex;
        }

        private static void Drain()
        {
            while (_queue.TryDequeue(out var raw))
            {
                var message = Cut(raw.Message, 2000);
                _recent.Add(new RecentLine(raw.Level, message));
                if (_recent.Count > 50) _recent.RemoveAt(0);
                if (raw.Level == LogType.Error || raw.Level == LogType.Exception) ErrorCount++;
                if (raw.Level == LogType.Log) continue;
                var level = raw.Level.ToString();
                var existing = _pending.Find(entry => entry.level == level && entry.msg == message);
                if (existing != null)
                {
                    if (existing.count < int.MaxValue) existing.count++;
                }
                else
                {
                    _pending.Add(new LogEntry { t = raw.Time, level = level, msg = message,
                        stack = raw.Level == LogType.Error || raw.Level == LogType.Exception ? Cut(raw.Stack, 4000) : "" });
                    Trim();
                }
            }
            Trim();
        }

        private static void Trim()
        {
            if (_pending.Count <= 500) return;
            var count = _pending.Count - 500;
            _pending.RemoveRange(0, count);
            Dropped += count;
        }

        // 전송 실패를 Debug.Log로 알리면 자신의 로그가 다시 전송 큐에 쌓인다. 상태 값만 갱신한다.
        public class LogShipperRunner : MonoBehaviour
        {
            private UnityWebRequest _request;
            private List<LogEntry> _sending;
            private int _sendingDropped;
            private float _nextSend;

            private void Update()
            {
                Drain();
                if (_request != null && _request.isDone) Complete();
                if (Time.realtimeSinceStartup < _nextSend) return;
                _nextSend = Time.realtimeSinceStartup + 5f;
                Flush();
            }

            public void Flush()
            {
                Drain();
                if (_request != null && _request.isDone) Complete();
                if (_request != null || AppConfigLoader.Current == null || _pending.Count == 0) return;
                _sending = _pending.GetRange(0, Math.Min(200, _pending.Count));
                var nm = NetworkManager.Singleton;
                var batch = new LogBatch { device = Device(), platform = Application.platform.ToString(), role = Role(),
                    appVersion = Application.version, clientId = nm != null && (nm.IsConnectedClient || nm.IsServer) ? (long)nm.LocalClientId : -1,
                    characterId = NetworkPlayer.Local != null ? NetworkPlayer.Local.CharacterId : -1, dropped = Dropped };
                byte[] body;
                do
                {
                    batch.entries = _sending.ToArray();
                    body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(batch));
                    if (body.Length <= 256 * 1024) break;
                    _sending.RemoveAt(_sending.Count - 1);
                } while (_sending.Count > 0);
                if (_sending.Count == 0) { _sending = null; return; }
                _sendingDropped = Dropped;
                _pending.RemoveRange(0, _sending.Count);
                try
                {
                    _request = new UnityWebRequest(AppConfigLoader.Current.HttpBaseUrl + "/api/logs", "POST");
                    _request.uploadHandler = new UploadHandlerRaw(body);
                    _request.downloadHandler = new DownloadHandlerBuffer();
                    _request.SetRequestHeader("Content-Type", "application/json");
                    _request.timeout = 5;
                    _request.SendWebRequest();
                }
                catch (Exception)
                {
                    Restore();
                    _request?.Dispose();
                    _request = null;
                }
            }

            private void Restore()
            {
                _pending.InsertRange(0, _sending);
                _sending = null;
                Failures++;
                Trim();
            }

            private void Complete()
            {
                if (_request.result == UnityWebRequest.Result.Success && _request.responseCode >= 200 && _request.responseCode < 300)
                {
                    Sent += _sending.Count;
                    Dropped = Math.Max(0, Dropped - _sendingDropped);
                    _sending = null;
                }
                else Restore();
                _request.Dispose();
                _request = null;
            }

            private void OnApplicationPause(bool paused) { if (paused) Flush(); }
            private void OnDestroy()
            {
                _request?.Dispose();
                if (_runner != this) return;
                Application.logMessageReceivedThreaded -= OnLog;
                Application.quitting -= OnQuitting;
                _runner = null;
            }
        }
    }
}
