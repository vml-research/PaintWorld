using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>코드로 만든 물감 효과음. 3D 소스는 12개를 재사용하고 내 피드백은 2D로 낸다.</summary>
    public class PaintSfx : MonoBehaviour
    {
        public enum Clip { Fire, Splat, HitConfirm, Hurt, Down, Respawn, InkPack, RailCharge, RailFire, SpecialReady, SpecialStart, Deny, Beep, Whistle }

        private const int SampleRate = 22050;
        private const int PoolSize = 12;
        private const float MinInterval = 0.05f;
        private readonly AudioClip[] _clips = new AudioClip[14];
        private readonly float[] _lastPlayed = new float[14];
        private readonly AudioSource[] _sources = new AudioSource[PoolSize];
        private readonly float[] _started = new float[PoolSize];
        private AudioSource _source2D;

        public static PaintSfx Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            var durations = new[] { 0.08f, 0.15f, 0.1f, 0.15f, 0.5f, 0.35f, 0.2f, 0.1f, 0.25f, 0.35f, 0.5f, 0.12f, 0.15f, 0.8f };
            for (var i = 0; i < _clips.Length; i++)
            {
                _clips[i] = CreateClip((Clip)i, durations[i]);
                _lastPlayed[i] = float.NegativeInfinity;
            }

            for (var i = 0; i < PoolSize; i++)
            {
                _sources[i] = CreateSource($"PaintAudio_{i}", 1f);
                _started[i] = float.NegativeInfinity;
            }

            _source2D = CreateSource("PaintAudio2D", 0f);
        }

        private AudioSource CreateSource(string name, float spatialBlend)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatialBlend;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 20f;
            source.dopplerLevel = 0f;
            return source;
        }

        public void Play(Clip clip, Vector3 position, float volume)
        {
            if (!CanPlay(clip))
            {
                return;
            }

            var index = 0;
            for (var i = 0; i < PoolSize; i++)
            {
                if (!_sources[i].isPlaying)
                {
                    index = i;
                    break;
                }

                if (_started[i] < _started[index])
                {
                    index = i;
                }
            }

            var source = _sources[index];
            source.Stop();
            source.transform.position = position;
            source.clip = _clips[(int)clip];
            source.volume = Mathf.Clamp01(volume);
            _started[index] = Time.time;
            source.Play();
        }

        public void UpdateRailCharge(AudioSource source, Vector3 position, float charge)
        {
            if (source == null) return;
            source.transform.position = position;
            if (source.clip != _clips[(int)Clip.RailCharge]) source.clip = _clips[(int)Clip.RailCharge];
            source.loop = true;
            source.volume = 0.25f;
            source.pitch = Mathf.Lerp(0.5f, 2.5f, charge);
            if (!source.isPlaying) source.Play();
        }

        public void Play2D(Clip clip, float volume)
        {
            if (CanPlay(clip))
            {
                _source2D.PlayOneShot(_clips[(int)clip], Mathf.Clamp01(volume));
            }
        }

        private bool CanPlay(Clip clip)
        {
            var index = (int)clip;
            if (index < 0 || index >= _clips.Length || Time.time - _lastPlayed[index] < MinInterval)
            {
                return false;
            }

            _lastPlayed[index] = Time.time;
            return true;
        }

        private static AudioClip CreateClip(Clip clip, float duration)
        {
            var samples = new float[Mathf.CeilToInt(duration * SampleRate)];
            var random = new System.Random(1701 + (int)clip);
            var phase = 0f;
            var lowNoise = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var time = i / (float)SampleRate;
                var progress = time / duration;
                var noise = (float)random.NextDouble() * 2f - 1f;
                lowNoise += 0.12f * (noise - lowNoise);
                var frequency = 600f;
                switch (clip)
                {
                    case Clip.SpecialReady: frequency = progress < 1f / 3f ? 523.25f : progress < 2f / 3f ? 659.25f : 783.99f; break;
                    case Clip.SpecialStart: frequency = Mathf.Lerp(180f, 1500f, progress * progress); break;
                    case Clip.Deny: frequency = Mathf.Lerp(140f, 75f, progress); break;
                    case Clip.RailCharge: frequency = 200f; break;
                    case Clip.RailFire: frequency = Mathf.Lerp(1500f, 70f, Mathf.Clamp01(progress * 3f)); break;
                    case Clip.Fire: frequency = Mathf.Lerp(600f, 300f, progress); break;
                    case Clip.HitConfirm: frequency = 1200f; break;
                    case Clip.Hurt: frequency = 180f; break;
                    case Clip.Down: frequency = Mathf.Lerp(700f, 200f, progress); break;
                    case Clip.Respawn: frequency = progress < 0.5f ? 523f : 784f; break;
                    case Clip.InkPack: frequency = Mathf.Lerp(300f, 900f, progress); break;
                    case Clip.Beep: frequency = 880f; break;
                    case Clip.Whistle: frequency = 2200f + 180f * Mathf.Sin(2f * Mathf.PI * 28f * time); break; // 호루라기 떨림
                }

                phase += 2f * Mathf.PI * frequency / SampleRate;
                var sine = Mathf.Sin(phase);
                float wave;
                switch (clip)
                {
                    case Clip.SpecialStart: wave = sine * 0.65f + lowNoise * 0.35f; break;
                    case Clip.Deny: wave = sine * 0.85f + lowNoise * 0.15f; break;
                    case Clip.RailCharge: wave = sine * 0.7f + Mathf.Sin(phase * 2f) * 0.3f; break;
                    case Clip.RailFire: wave = sine * 0.6f + noise * 0.4f * (1f - progress); break;
                    case Clip.Fire: wave = sine * 0.8f + noise * 0.2f; break;
                    case Clip.Splat: wave = lowNoise; break;
                    case Clip.HitConfirm: wave = sine * 0.75f + Mathf.Sin(phase * 2f) * 0.25f; break;
                    case Clip.Hurt: wave = sine * 0.7f + noise * 0.3f; break;
                    default: wave = sine; break;
                }

                var fade = Mathf.Clamp01(time / 0.005f) * Mathf.Clamp01((duration - time - 1f / SampleRate) / 0.005f);
                var decay = clip == Clip.RailCharge || clip == Clip.Whistle ? 1f : Mathf.Exp(-progress * (clip == Clip.Fire || clip == Clip.Splat ? 6f : 3f));
                if (clip == Clip.SpecialReady)
                {
                    var note = progress * 3f % 1f;
                    decay = Mathf.Exp(-note * 4f) * Mathf.Clamp01(note / 0.05f);
                }
                samples[i] = Mathf.Clamp(wave * 0.6f * decay * fade, -0.6f, 0.6f);
            }

            var result = AudioClip.Create($"Paint_{clip}", samples.Length, 1, SampleRate, false);
            result.SetData(samples, 0);
            return result;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            foreach (var clip in _clips)
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }
        }
    }
}
