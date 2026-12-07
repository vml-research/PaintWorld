using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace JobExperienceWorld.DebugTools
{
    public class DebugStats : MonoBehaviour
    {
        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _triangles;
        private float _elapsed;
        private float _worst;
        private int _frames;
        public string Line { get; private set; } = "성능 측정 중";

        private void OnEnable()
        {
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
            _elapsed = _worst = 0f;
            _frames = 0;
        }

        private void OnDisable()
        {
            _drawCalls.Dispose();
            _triangles.Dispose();
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
            _frames++;
            if (_elapsed < 0.5f) return;
            var nm = NetworkManager.Singleton;
            var transport = nm != null ? nm.NetworkConfig.NetworkTransport as UnityTransport : null;
            var rtt = nm != null && nm.IsConnectedClient && !nm.IsServer && transport != null
                ? $"{transport.GetCurrentRtt(NetworkManager.ServerClientId)} ms" : "-";
            var dc = _drawCalls.Valid ? _drawCalls.LastValue.ToString() : "-";
            var tri = _triangles.Valid ? $"{_triangles.LastValue / 1000f:0.#}k" : "-";
            Line = $"{_frames / _elapsed:0} fps · 최악 {_worst * 1000f:0.0} ms · DC {dc} · {tri} tri · {Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)} MB · RTT {rtt}";
            _elapsed = _worst = 0f;
            _frames = 0;
        }
    }
}
