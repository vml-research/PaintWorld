using System.Collections.Generic;
using JobExperienceWorld.World;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 소리 (지시서 025, 화면 있는 기기만). 오디오 파일 없이 AudioClip.Create로 합성한다 (PaintSfx와 같은 방식).
    /// 귀신마다 3D 숨소리(반복, 1~12 m)·발소리(움직인 거리 0.8 m마다), 2D 심장(가장 가까운 귀신 10 m → 2 m: 60 → 140 bpm, 크기 0 → 0.8),
    /// 2D 바람(미로 안에서만), 잡혔을 때 2D 효과음. 무서운 비명 대신 낮게 떨어지는 소리를 쓴다 (중학생용).
    /// </summary>
    public class MazeAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const float StepStride = 0.8f;
        private const float HeartFar = 10f, HeartNear = 2f;

        public static MazeAudio Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private class GhostSound
        {
            public AudioSource Breath, Step;
            public Vector3 LastPosition;
            public float Walked;
        }

        private readonly Dictionary<MazeGhost, GhostSound> _ghosts = new Dictionary<MazeGhost, GhostSound>();
        private readonly List<MazeGhost> _stale = new List<MazeGhost>();
        private AudioClip _step, _breath, _heart, _wind, _caught;
        private AudioSource _wind2D, _oneShot2D;
        private AudioListener _listener;
        private float _nextBeat;

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                enabled = false;
                return;
            }

            Instance = this;
            _step = Make("Maze_Step", 0.35f, StepSample);
            _breath = Make("Maze_Breath", 2.6f, BreathSample);
            _heart = Make("Maze_Heart", 0.45f, HeartSample);
            _wind = Make("Maze_Wind", 6f, WindSample, loop: true);
            _caught = Make("Maze_Caught", 0.9f, CaughtSample);
            _wind2D = Source(transform, "MazeWind", 0f);
            _wind2D.clip = _wind;
            _wind2D.loop = true;
            _wind2D.volume = 0.35f;
            _oneShot2D = Source(transform, "Maze2D", 0f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var clip in new[] { _step, _breath, _heart, _wind, _caught })
            {
                if (clip != null) Destroy(clip);
            }
        }

        public void PlayCaught() => _oneShot2D.PlayOneShot(_caught, 0.9f);

        private void Update()
        {
            var zones = WorldZones.Instance;
            var inMaze = zones != null && zones.CurrentKind == ZoneKind.Maze;
            if (inMaze != _wind2D.isPlaying)
            {
                if (inMaze) _wind2D.Play();
                else _wind2D.Stop();
            }

            if (_listener == null || !_listener.isActiveAndEnabled) _listener = FindAnyObjectByType<AudioListener>();
            var ear = _listener != null ? _listener.transform.position : Vector3.zero;
            var nearest = float.MaxValue;
            foreach (var ghost in MazeGhost.All)
            {
                if (!_ghosts.TryGetValue(ghost, out var sound))
                {
                    sound = new GhostSound
                    {
                        Breath = Source(ghost.transform, "GhostBreath", 1f, 12f),
                        Step = Source(ghost.transform, "GhostStep", 1f, 15f),
                        LastPosition = ghost.transform.position,
                    };
                    sound.Breath.clip = _breath;
                    sound.Breath.loop = true;
                    sound.Breath.transform.localPosition = Vector3.up * 1.4f;
                    _ghosts[ghost] = sound;
                }

                var audible = inMaze && ghost.Active;
                var position = ghost.transform.position;
                var moved = Vector3.Distance(position, sound.LastPosition);
                sound.LastPosition = position;
                var speed = Time.deltaTime > 0f ? moved / Time.deltaTime : 0f;
                if (audible != sound.Breath.isPlaying)
                {
                    if (audible) sound.Breath.Play();
                    else sound.Breath.Stop();
                }

                if (!audible || moved > 3f) // 나타날 때 순간이동한 거리는 걸음으로 세지 않는다
                {
                    sound.Walked = 0f;
                    continue;
                }

                sound.Breath.pitch = speed > 1.8f ? 1.15f : 0.9f;
                sound.Breath.volume = speed > 1.8f ? 1f : 0.7f;
                sound.Walked += moved;
                if (sound.Walked >= StepStride)
                {
                    sound.Walked -= StepStride;
                    sound.Step.pitch = Random.Range(0.9f, 1.05f);
                    sound.Step.PlayOneShot(_step, Mathf.Lerp(0.5f, 1f, speed / MazeDirector.ChaseSpeed));
                }

                nearest = Mathf.Min(nearest, Vector3.Distance(ear, position));
            }

            // 나간 귀신 정리
            _stale.Clear();
            foreach (var ghost in _ghosts.Keys)
            {
                if (ghost == null) _stale.Add(ghost);
            }

            foreach (var ghost in _stale) _ghosts.Remove(ghost);

            // 심장: 가까울수록 빠르고 크게
            var closeness = inMaze ? Mathf.Clamp01((HeartFar - nearest) / (HeartFar - HeartNear)) : 0f;
            if (closeness > 0f && Time.time >= _nextBeat)
            {
                _oneShot2D.PlayOneShot(_heart, 0.8f * closeness);
                _nextBeat = Time.time + 60f / Mathf.Lerp(60f, 140f, closeness);
            }
        }

        private static AudioSource Source(Transform parent, string name, float spatialBlend, float maxDistance = 20f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatialBlend;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        // ───────── 합성 ─────────

        private delegate float Sample(float time, float duration, float noise, ref float state);

        // loop: 끝 0.3초를 앞에 겹쳐 이어 붙여 반복할 때 딸깍 소리가 나지 않게 한다
        private static AudioClip Make(string name, float duration, Sample sample, bool loop = false)
        {
            var length = Mathf.CeilToInt(duration * SampleRate);
            var overlap = loop ? Mathf.CeilToInt(0.3f * SampleRate) : 0;
            var data = new float[length + overlap];
            var random = new System.Random(name.GetHashCode());
            var state = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var noise = (float)random.NextDouble() * 2f - 1f;
                data[i] = sample(i / (float)SampleRate, duration, noise, ref state);
            }

            for (var i = 0; i < overlap; i++)
            {
                var w = i / (float)overlap;
                data[i] = data[i] * w + data[length + i] * (1f - w);
            }

            var samples = new float[length];
            for (var i = 0; i < length; i++)
            {
                var fade = loop ? 1f : Mathf.Clamp01(i / (0.005f * SampleRate)) * Mathf.Clamp01((length - 1 - i) / (0.005f * SampleRate));
                samples[i] = Mathf.Clamp(data[i] * fade, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // 낮은 쿵 + 끌리는 소리
        private static float StepSample(float t, float duration, float noise, ref float low)
        {
            low += 0.08f * (noise - low);
            var thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(75f, 45f, t / duration) * t) * Mathf.Exp(-t * 28f);
            var scrape = low * 2.5f * Mathf.Exp(-Mathf.Abs(t - 0.12f) * 18f);
            return thud * 0.8f + scrape * 0.35f;
        }

        // 들숨(짧고 약함) · 날숨(길고 셈), 걸러낸 숨결 소리
        private static float BreathSample(float t, float duration, float noise, ref float low)
        {
            low += 0.18f * (noise - low);
            var inhale = t < 0.9f ? Mathf.Sin(Mathf.PI * t / 0.9f) * 0.5f : 0f;
            var exhale = t > 1.1f && t < 2.5f ? Mathf.Sin(Mathf.PI * (t - 1.1f) / 1.4f) : 0f;
            var rasp = 1f + 0.25f * Mathf.Sin(2f * Mathf.PI * 38f * t);
            return low * 1.8f * (inhale + exhale) * rasp;
        }

        // 두근 (lub-dub)
        private static float HeartSample(float t, float duration, float noise, ref float state)
        {
            float Beat(float start, float gain) => t < start ? 0f
                : Mathf.Sin(2f * Mathf.PI * 52f * (t - start)) * Mathf.Exp(-(t - start) * 22f) * gain;
            return Beat(0f, 0.9f) + Beat(0.17f, 0.65f);
        }

        // 아주 낮게 걸러낸 바람, 천천히 커졌다 작아짐
        private static float WindSample(float t, float duration, float noise, ref float low)
        {
            low += 0.02f * (noise - low);
            var swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / duration);
            return low * 6f * swell;
        }

        // 잡힘: 어긋난 두 음이 낮게 떨어지는 소리 + 짧은 바람
        private static float CaughtSample(float t, float duration, float noise, ref float state)
        {
            var p = t / duration;
            var f = Mathf.Lerp(700f, 120f, p * p);
            var tone = Mathf.Sin(2f * Mathf.PI * f * t) + Mathf.Sin(2f * Mathf.PI * f * 1.06f * t);
            return (tone * 0.35f + noise * 0.25f * Mathf.Exp(-t * 8f)) * Mathf.Exp(-p * 2.5f);
        }
    }
}
