using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JobExperienceWorld.Paint
{
    /// <summary>판정·네트워크를 바꾸지 않고 기존 필살기 상태를 모든 화면에 그린다.</summary>
    public class PaintSpecialFx : MonoBehaviour
    {
        private const int RendererLimit = 12, CloudCount = 7, ParticleLimit = 300;
        private const float ShockTime = 0.45f, AuraFade = 0.15f, CloudGrow = 0.25f, CloudFade = 0.3f;
        private const float FloorOffset = 0.02f, AuraRadius = 0.7f, HeadRadius = 0.3f;
        private const float CloudAlpha = 0.55f, RangeAlpha = 0.6f, TrailLife = 0.25f;
        private const float BodyRate = 14f, MuzzleRate = 20f, MopDropInterval = 0.05f;
        private const float ParticleLife = 0.8f, ParticleMinSize = 0.03f, ParticleMaxSize = 0.05f;
        private const float RingWidth = 0.08f, HeadOffset = 0.3f, ShockMinRadius = 0.3f, ShockMaxRadius = 3f;
        private const float CloudMinRadius = 0.7f, CloudMaxRadius = 1.3f, CloudDepth = 0.8f, CloudBob = 0.05f;
        private const float WarningStartScale = 1.35f, WarningMinAlpha = 0.15f, WarningMaxAlpha = 0.45f;
        private const float TrailWidth = 0.25f, MuzzleRadius = 0.06f;
        private static readonly int ColorId = Shader.PropertyToID("_Color"), ModeId = Shader.PropertyToID("_Mode");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress"), WidthId = Shader.PropertyToID("_Width");
        private static readonly int DashesId = Shader.PropertyToID("_Dashes"), SpinId = Shader.PropertyToID("_Spin");
        private readonly Dictionary<PlayerPaintGun, Visual> _visuals = new Dictionary<PlayerPaintGun, Visual>();
        private readonly List<PlayerPaintGun> _removed = new List<PlayerPaintGun>();
        private readonly ParticleSystem.Particle[] _particleBuffer = new ParticleSystem.Particle[ParticleLimit];
        private readonly List<Vector4> _particleColors = new List<Vector4>(ParticleLimit);
        private MaterialPropertyBlock _properties;
        private PaintArena _arena;
        private Mesh _quad, _sphere;
        private ParticleSystem _sparkles;

        private class Warning
        {
            public Vector3 Point;
            public double Drop, Arrival;
        }

        private class Visual
        {
            public GameObject Root;
            public readonly Renderer[] Parts = new Renderer[RendererLimit];
            public readonly Vector3[] Clouds = new Vector3[CloudCount];
            public readonly float[] CloudRadii = new float[CloudCount];
            public readonly Warning[] Warnings = new Warning[PaintWeapons.SpecialBombCount];
            public PaintWeaponType Weapon;
            public Vector3 Center;
            public double Start, End, VisibleUntil;
            public bool HasStart;
            public bool Initialized;
            public int ColorIndex;
            public float BodyParticles, MuzzleParticles, NextMopDrop;
            public TrailRenderer Trail;
        }

        public static PaintSpecialFx Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            _arena = GetComponent<PaintArena>();
            _properties = new MaterialPropertyBlock();
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            if (_arena.SpecialFxMaterial != null) BuildSparkles();
        }

        private Visual GetVisual(PlayerPaintGun gun)
        {
            if (_visuals.TryGetValue(gun, out var visual)) return visual;
            var root = new GameObject($"SpecialFx_{gun.OwnerClientId}");
            root.transform.SetParent(transform, false);
            visual = new Visual { Root = root };
            _visuals.Add(gun, visual);
            return visual;
        }

        public void OnSpecialStarted(PlayerPaintGun gun, PaintWeaponType weapon, Vector3 point, ushort seed, double startTime)
        {
            if (_arena.SpecialFxMaterial == null) return;
            var visual = GetVisual(gun);
            Hide(visual);
            visual.Weapon = weapon;
            visual.Center = point;
            visual.Start = startTime;
            visual.End = startTime + PaintWeapons.SpecialDuration(weapon);
            visual.VisibleUntil = visual.End + CloudFade;
            visual.HasStart = true;
            visual.Initialized = true;
            visual.ColorIndex = gun.ColorIndex;
            visual.NextMopDrop = 0f;
            visual.BodyParticles = visual.MuzzleParticles = 0f;
            var random = new System.Random(seed);
            for (var i = 0; i < CloudCount; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var distance = (float)random.NextDouble() * (PaintWeapons.SpecialRainRadius - CloudMaxRadius);
                visual.Clouds[i] = new Vector3(Mathf.Cos(angle) * distance, (float)random.NextDouble() * 0.3f, Mathf.Sin(angle) * distance);
                visual.CloudRadii[i] = Mathf.Lerp(CloudMinRadius, CloudMaxRadius, (float)random.NextDouble());
            }
            // 서버 낙하와 같은 난수 순서. 구름용 난수 소비와 분리한다.
            random = new System.Random(seed);
            for (var i = 0; i < visual.Warnings.Length; i++)
            {
                visual.Warnings[i] = null;
                if (weapon != PaintWeaponType.Bomb || !gun.RainLanding(weapon, point, random, out _, out var hit, out var flight)) continue;
                var drop = startTime + i * PaintWeapons.SpecialBombInterval;
                visual.Warnings[i] = new Warning { Point = hit.point, Drop = drop, Arrival = drop + flight };
                visual.VisibleUntil = System.Math.Max(visual.VisibleUntil, drop + flight);
            }
            Emit(point + Vector3.up * FloorOffset, gun.ColorIndex, 24, true);
        }

        private void LateUpdate()
        {
            if (_arena.SpecialFxMaterial == null) return;
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun == null || !gun.IsSpawned || gun.State == null || gun.NetPlayer == null || gun.NetPlayer.Feet == null) continue;
                var state = gun.State;
                if (!gun.isActiveAndEnabled || state.IsDown || !_arena.Contains(gun.NetPlayer.Feet.position))
                {
                    if (_visuals.TryGetValue(gun, out var hidden)) { Hide(hidden); hidden.HasStart = false; hidden.Initialized = false; }
                    continue;
                }
                if (!_visuals.TryGetValue(gun, out var visual))
                {
                    if (!state.SpecialActive) continue;
                    visual = GetVisual(gun);
                }
                if (!visual.Initialized || System.Math.Abs(visual.End - state.SpecialEndTime) > 0.00001 && !gun.IsSpecialVisualSessionValid(visual.End))
                {
                    if (!state.SpecialActive) { Hide(visual); continue; }
                    visual.Weapon = state.Weapon;
                    visual.End = state.SpecialEndTime;
                    visual.VisibleUntil = visual.End + CloudFade;
                    visual.Start = visual.End - PaintWeapons.SpecialDuration(visual.Weapon);
                    visual.Center = gun.NetPlayer.Feet.position;
                    visual.HasStart = false;
                    visual.Initialized = true;
                    visual.ColorIndex = gun.ColorIndex;
                    for (var i = 0; i < CloudCount; i++)
                    {
                        var angle = i * Mathf.PI * 2f / CloudCount;
                        visual.Clouds[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2f;
                        visual.CloudRadii[i] = 1f;
                    }
                }
                if (!gun.IsSpecialVisualSessionValid(visual.End)) { Hide(visual); continue; }
                if (!visual.HasStart || visual.Weapon == PaintWeaponType.Shooter) visual.Center = gun.NetPlayer.Feet.position;
                var now = gun.NetworkManager.ServerTime.Time;
                if (now >= visual.VisibleUntil) { Hide(visual); continue; }
                Draw(gun, visual, now);
            }
            _removed.Clear();
            foreach (var pair in _visuals)
                if (pair.Key == null || !pair.Key.IsSpawned || !PlayerPaintGun.All.Contains(pair.Key)) _removed.Add(pair.Key);
            foreach (var gun in _removed)
            {
                Destroy(_visuals[gun].Root);
                _visuals.Remove(gun);
            }
            UpdateParticleColors();
        }

        private void Draw(PlayerPaintGun gun, Visual visual, double now)
        {
            foreach (var part in visual.Parts) if (part != null && part != visual.Trail) part.enabled = false;
            if (visual.Trail != null && visual.Weapon != PaintWeaponType.Mop)
            {
                visual.Trail.emitting = false;
                visual.Trail.enabled = false;
            }
            var age = (float)(now - visual.Start);
            var remaining = (float)(visual.End - now);
            var fade = 1f - Mathf.Pow(Mathf.Clamp01(-remaining / AuraFade), 3f);
            var color = PaintPalette.Colors[visual.ColorIndex];
            var feet = gun.NetPlayer.Feet.position + Vector3.up * FloorOffset;
            var progress = Mathf.Clamp01(remaining / PaintWeapons.SpecialDuration(visual.Weapon));
            Ring(visual, 0, feet, AuraRadius, color, fade, 8, 90f);
            if (!gun.IsOwner && gun.NetPlayer.Head != null)
                Ring(visual, 1, gun.NetPlayer.Head.position + Vector3.up * HeadOffset, HeadRadius, color, fade, 0, 0f, progress);
            // 마지막 폭탄은 충격파가 끝난 뒤 떨어진다. 걸레 궤적은 10번 슬롯을 쓴다.
            if (visual.HasStart && age >= 0f && age < ShockTime)
                Ring(visual, 11, feet, Mathf.Lerp(ShockMinRadius, ShockMaxRadius, Ease(age / ShockTime)), color, 1f - Ease(age / ShockTime));
            if (remaining > 0f && !gun.IsOwner)
            {
                visual.BodyParticles += Time.deltaTime * BodyRate;
                if (visual.BodyParticles >= 1f)
                {
                    Emit(feet + Vector3.up * Random.Range(0.1f, 1.3f) + Random.insideUnitSphere * 0.3f, visual.ColorIndex, (int)visual.BodyParticles, false);
                    visual.BodyParticles %= 1f;
                }
            }
            switch (visual.Weapon)
            {
                case PaintWeaponType.Shooter:
                    Ring(visual, 2, visual.Center + Vector3.up * FloorOffset, PaintWeapons.SpecialRainRadius, color, fade * RangeAlpha, 24, 30f);
                    var cloudScale = Ease(age / CloudGrow) * (1f - Mathf.Pow(Mathf.Clamp01(-remaining / CloudFade), 3f));
                    for (var i = 0; i < CloudCount; i++)
                    {
                        var position = visual.Center + Vector3.up * PaintWeapons.SpecialRainHeight + visual.Clouds[i];
                        position.y += Mathf.Sin(Time.time * 1.5f + i) * CloudBob;
                        var radius = visual.CloudRadii[i] * cloudScale;
                        Part(visual, i + 3, position, Quaternion.identity, new Vector3(radius * 2f, radius * CloudDepth, radius * 2f), color, CloudAlpha * cloudScale, 1f);
                    }
                    break;
                case PaintWeaponType.Bomb:
                    for (var i = 0; i < visual.Warnings.Length; i++)
                    {
                        var warning = visual.Warnings[i];
                        if (!visual.HasStart || warning == null || now < warning.Drop || now >= warning.Arrival) continue;
                        var t = Mathf.Clamp01((float)((now - warning.Drop) / (warning.Arrival - warning.Drop)));
                        var radius = PaintWeapons.BombRadius * Mathf.Lerp(WarningStartScale, 1f, Ease(t));
                        Ring(visual, i * 2 + 2, warning.Point + Vector3.up * FloorOffset, radius, color, RangeAlpha);
                        Part(visual, i * 2 + 3, warning.Point + Vector3.up * FloorOffset, Quaternion.Euler(90f, 0f, 0f), Vector3.one * (PaintWeapons.BombRadius * 2f), color, Mathf.Lerp(WarningMinAlpha, WarningMaxAlpha, Ease(t)), 2f);
                    }
                    break;
                case PaintWeaponType.Mop:
                    Ring(visual, 2, feet, PaintWeapons.SpecialMopRadius, color, fade * RangeAlpha, 6, 540f);
                    UpdateMop(gun, visual, color, remaining > 0f, fade);
                    break;
                default:
                    if (gun.Muzzle == null) break;
                    Part(visual, 2, gun.Muzzle.position + gun.Muzzle.forward * FloorOffset, gun.Muzzle.rotation, Vector3.one * (MuzzleRadius * 2f), color, fade, 0f, 6, 360f);
                    if (remaining > 0f)
                    {
                        visual.MuzzleParticles += Time.deltaTime * MuzzleRate;
                        if (visual.MuzzleParticles >= 1f)
                        {
                            Emit(gun.Muzzle.position, visual.ColorIndex, (int)visual.MuzzleParticles, false);
                            visual.MuzzleParticles %= 1f;
                        }
                    }
                    break;
            }
        }

        private void UpdateMop(PlayerPaintGun gun, Visual visual, Color color, bool active, float fade)
        {
            if (visual.Trail == null)
            {
                if (visual.Parts[10] != null) Destroy(visual.Parts[10].gameObject);
                var go = new GameObject("MopTrail");
                go.transform.SetParent(visual.Root.transform, false);
                visual.Trail = go.AddComponent<TrailRenderer>();
                visual.Parts[10] = visual.Trail;
                visual.Trail.sharedMaterial = _arena.SpecialFxMaterial;
                visual.Trail.time = TrailLife;
                visual.Trail.widthCurve = AnimationCurve.EaseInOut(0f, TrailWidth, 1f, 0f);
                visual.Trail.minVertexDistance = 0.03f;
                visual.Trail.shadowCastingMode = ShadowCastingMode.Off;
                visual.Trail.receiveShadows = false;
            }
            visual.Trail.transform.position = gun.MopTipPosition;
            visual.Trail.enabled = fade > 0f;
            visual.Trail.emitting = active;
            SetProperties(visual.Trail, color, fade, 2f);
            if (!active || Time.time < visual.NextMopDrop) return;
            visual.NextMopDrop = Time.time + MopDropInterval;
            _arena.EmitDroplets(gun.MopTipPosition, Vector3.up, 0.7f, 2, visual.ColorIndex, 0.04f, 0.35f);
        }

        private void Ring(Visual visual, int index, Vector3 point, float radius, Color color, float alpha, int dashes = 0, float spin = 0f, float progress = 1f)
            => Part(visual, index, point, Quaternion.Euler(90f, 0f, 0f), Vector3.one * (radius * 2f), color, alpha, 0f, dashes, spin, progress);

        private void Part(Visual visual, int index, Vector3 point, Quaternion rotation, Vector3 scale, Color color, float alpha, float mode, int dashes = 0, float spin = 0f, float progress = 1f)
        {
            if (alpha <= 0f) return;
            var renderer = visual.Parts[index];
            if (renderer is TrailRenderer)
            {
                Destroy(renderer.gameObject);
                visual.Trail = null;
                renderer = null;
            }
            if (renderer == null)
            {
                var go = new GameObject($"SpecialPart_{index}");
                go.transform.SetParent(visual.Root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mode == 1f ? _sphere : _quad;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _arena.SpecialFxMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                visual.Parts[index] = renderer;
            }
            renderer.GetComponent<MeshFilter>().sharedMesh = mode == 1f ? _sphere : _quad;
            renderer.enabled = true;
            renderer.transform.SetPositionAndRotation(point, rotation);
            renderer.transform.localScale = scale;
            SetProperties(renderer, color, alpha, mode, dashes, spin, progress);
        }

        private void SetProperties(Renderer renderer, Color color, float alpha, float mode, int dashes = 0, float spin = 0f, float progress = 1f)
        {
            _properties.Clear();
            color.a = alpha;
            _properties.SetColor(ColorId, color);
            _properties.SetFloat(ModeId, mode);
            _properties.SetFloat(ProgressId, progress);
            _properties.SetFloat(WidthId, RingWidth);
            _properties.SetFloat(DashesId, dashes);
            _properties.SetFloat(SpinId, spin);
            renderer.SetPropertyBlock(_properties);
        }

        private static void Hide(Visual visual)
        {
            foreach (var part in visual.Parts) if (part != null) part.enabled = false;
            if (visual.Trail != null) { visual.Trail.emitting = false; visual.Trail.Clear(); visual.Trail.enabled = false; }
        }

        private void BuildSparkles()
        {
            var go = new GameObject("SpecialSparkles");
            go.transform.SetParent(transform, false);
            _sparkles = go.AddComponent<ParticleSystem>();
            _sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _sparkles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = ParticleLimit;
            var emission = _sparkles.emission;
            emission.enabled = false;
            var shape = _sparkles.shape;
            shape.enabled = false;
            var customData = _sparkles.customData;
            customData.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _arena.SpecialFxMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // UV.xy 다음에 Custom1.xyzw가 TEXCOORD0.zw / TEXCOORD1.xy로 이어진다.
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1XYZW
            });
            _properties.Clear();
            _properties.SetFloat(ModeId, 2f);
            _properties.SetFloat("_Particle", 1f);
            renderer.SetPropertyBlock(_properties);
            _sparkles.Play();
        }

        private void Emit(Vector3 point, int color, int count, bool burst)
        {
            if (_sparkles == null) return;
            var emit = new ParticleSystem.EmitParams
            {
                position = point, startColor = PaintPalette.Colors[color], startLifetime = ParticleLife,
                startSize = Random.Range(ParticleMinSize, ParticleMaxSize)
            };
            for (var i = 0; i < count; i++)
            {
                emit.velocity = burst ? Random.insideUnitSphere * 2f + Vector3.up * 2f : Vector3.up * Random.Range(0.6f, 1.2f);
                _sparkles.Emit(emit, 1);
            }
        }

        private void UpdateParticleColors()
        {
            if (_sparkles == null) return;
            var count = _sparkles.GetParticles(_particleBuffer);
            _particleColors.Clear();
            for (var i = 0; i < count; i++)
            {
                var particle = _particleBuffer[i];
                var t = 1f - particle.remainingLifetime / particle.startLifetime;
                var color = Color.Lerp(particle.startColor, Color.white, Ease(t));
                color.a = 1f - Ease(t);
                _particleColors.Add(new Vector4(color.r, color.g, color.b, color.a));
            }
            _sparkles.SetCustomParticleData(_particleColors, ParticleSystemCustomData.Custom1);
        }

        private static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var visual in _visuals.Values) if (visual.Root != null) Destroy(visual.Root);
            _visuals.Clear();
        }
    }
}
