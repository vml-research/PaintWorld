using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감총 아레나: 영역(이 안에서만 총이 나옴) + 물감 효과(날아가는 공, 벽·바닥 자국, 아바타에 묻은 물감, 맞았을 때 화면 물감).
    /// 효과는 각 기기에서만 그리는 표시용이다. 누가 맞았는지는 서버(PlayerPaintGun)가 정한다.
    /// 색마다 머티리얼을 하나씩만 만들어 공유한다 (드로우콜·메모리 절약).
    /// </summary>
    public class PaintArena : MonoBehaviour
    {
        [Tooltip("이 오브젝트 기준 영역 크기 (바닥 중심)")]
        [SerializeField] private Vector3 _size = new Vector3(30f, 10f, 30f);
        [Tooltip("물감 자국 (JobExperience/PaintSplatLiquid, 색·모양은 자국마다 MaterialPropertyBlock)")]
        [SerializeField] private Material _splatMaterial;
        [Tooltip("내가 맞았을 때 눈앞 물감 (JobExperience/ScreenPaintSplat)")]
        [SerializeField] private Material _screenSplatMaterial;
        [Tooltip("물감 공·총 (URP Unlit 불투명, 흰색)")]
        [SerializeField] private Material _ballMaterial;
        [Tooltip("아바타 물감 레이어를 캐릭터 위에 그리는 머티리얼 (JobExperience/PaintLayerOverlay)")]
        [SerializeField] private Material _avatarOverlayMaterial;
        [Tooltip("아바타 물감 레이어에 한 방울 찍는 머티리얼 (Hidden/JobExperience/PaintStamp)")]
        [SerializeField] private Material _avatarStampMaterial;
        [SerializeField] private int _maxWorldSplats = 250;
        [Tooltip("다운된 플레이어가 부활하는 곳 (월드 좌표, 바닥 위). 다른 사람과 먼 곳을 고른다")]
        [SerializeField] private Vector3[] _respawnPoints = System.Array.Empty<Vector3>();
        [SerializeField] private Vector3[] _spectatorPoints = System.Array.Empty<Vector3>();
        [SerializeField] private Vector3 _exitPoint;
        [SerializeField] private float _exitYaw;
        [Tooltip("아바타에 묻는 물감 한 방울의 반지름 (m)")]
        [SerializeField] private float _avatarSplatRadius = 0.22f;

        [SerializeField] private Material _trajectoryDotMaterial;
        [SerializeField] private Material _streamMaterial;
        [SerializeField] private Material _specialFxMaterial;
        public Material SpecialFxMaterial => _specialFxMaterial;
        public Material TrajectoryDotMaterial => _trajectoryDotMaterial;
        public Material StreamMaterial => _streamMaterial;
        private ParticleSystem _droplets;
        private Material _dropletMaterial;
        private Material _whiteMaterial;
        private Material[] _beamMaterials;
        private readonly RailBeam[] _beams = new RailBeam[4];
        private readonly Swipe[] _swipes = new Swipe[8];
        private int _nextBeam, _nextSwipe;
        private class RailBeam
        {
            public Transform Core, Shell, Flash;
            public readonly Transform[] Spiral = new Transform[30];
            public Vector3 From, To;
            public float Start = -10f, Charge;
            public bool Special;
        }
        private class Swipe
        {
            public Transform Transform;
            public float Start = -10f, Length;
        }

        private const float BallRadius = 0.06f;
        private const float OverlayDuration = 2.6f; // ScreenPaintSplat의 _Life와 같다
        private const int MaxOverlays = 8;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int SplatsId = Shader.PropertyToID("_Splats");
        private static readonly int SplatColorsId = Shader.PropertyToID("_SplatColors");
        private static readonly int PlaneHalfId = Shader.PropertyToID("_PlaneHalf");
        private static readonly int BirthTimeId = Shader.PropertyToID("_BirthTime");
        private static readonly int DirId = Shader.PropertyToID("_Dir");
        private static readonly int StretchId = Shader.PropertyToID("_Stretch");
        private static readonly int DownId = Shader.PropertyToID("_Down");
        private static readonly int ClipMatrixId = Shader.PropertyToID("_ClipMatrix");
        private static readonly int ClipAxesId = Shader.PropertyToID("_ClipAxes");

        private MaterialPropertyBlock _splatProperties;
        private Material[] _ballMaterials;
        private Mesh _quadMesh;
        private Mesh _sphereMesh;
        private readonly Queue<GameObject> _worldSplats = new Queue<GameObject>();
        private readonly List<Projectile> _projectiles = new List<Projectile>();
        private readonly Dictionary<ulong, (ushort shot, float time)> _lastStreamEnd = new Dictionary<ulong, (ushort, float)>();
        private readonly Stack<GameObject> _ballPool = new Stack<GameObject>();
        private int _splatOrder;

        // 내가 맞았을 때 화면 물감: 눈앞 판 하나에 최대 8방을 셰이더가 함께 그려 가까운 덩어리끼리 녹아 이어진다
        private Renderer _overlayRenderer;
        private Material _overlayMaterial;
        private readonly Vector4[] _overlaySplats = new Vector4[MaxOverlays]; // xy 중심(시야 반높이 = 1), z 크기, w 시드
        private readonly Vector4[] _overlayColors = new Vector4[MaxOverlays]; // rgb 색, a 나이(초, 음수 = 비어 있음)
        private readonly float[] _overlayStarts = { -10f, -10f, -10f, -10f, -10f, -10f, -10f, -10f };
        private int _overlayNext; // 다음에 쓸 칸 = 가장 오래된 칸
        private float _lastBodyAngle, _lastBodyRadius, _lastBodyTime = -10f;

        private class Projectile
        {
            public ulong Shooter;
            public ushort ShotId;
            public byte Pellet;
            public Vector3 Origin;
            public float Gravity;
            public Vector3 Velocity;
            public float StartTime;
            public float EndTime; // 비행 시간 기준
            public bool Pierce, Stream;
            public bool Cut;          // 서버가 플레이어를 맞혔다고 알려옴 → 자국 없이 끝
            public float Elapsed;
            public float Travelled, PendingTime;
            public int Bounces;
            public PlayerPaintGun SpecialSource;
            public double SpecialEndTime;
            public float Stretch;
            public int Color;
            public GameObject Ball;
            public AvatarHitboxes Ignore; // 쏜 사람 몸 (자기 몸에는 안 맞음)
        }

        public static PaintArena Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public Material BallMaterial(int colorIndex) => _ballMaterials[colorIndex];
        public Material AvatarOverlayMaterial => _avatarOverlayMaterial;
        public Material AvatarStampMaterial => _avatarStampMaterial;
        public Vector3 Size => _size;
        public Vector3 ExitPoint => _exitPoint;
        public Quaternion ExitRotation => Quaternion.Euler(0f, _exitYaw, 0f);

        private void Awake()
        {
            Instance = this;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && GetComponent<PaintSfx>() == null)
            {
                gameObject.AddComponent<PaintSfx>();
            }
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && GetComponent<PaintDamageNumbers>() == null)
                gameObject.AddComponent<PaintDamageNumbers>();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && GetComponent<PaintSpecialFx>() == null)
                gameObject.AddComponent<PaintSpecialFx>();

            _splatProperties = new MaterialPropertyBlock();
            _ballMaterials = CreateColored(_ballMaterial);
            _beamMaterials = CreateColored(_ballMaterial);
            foreach (var material in _beamMaterials)
            {
                if (material == null) continue;
                var color = material.GetColor(BaseColorId);
                color.a = 0.35f;
                material.SetColor(BaseColorId, color);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            _quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _sphereMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            if (_ballMaterial != null)
            {
                _whiteMaterial = new Material(_ballMaterial);
                _whiteMaterial.SetColor(BaseColorId, Color.white);
            }
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && _ballMaterial != null)
                BuildDroplets();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyAll(_ballMaterials);
            DestroyAll(_beamMaterials);
            if (_whiteMaterial != null) Destroy(_whiteMaterial);
            if (_dropletMaterial != null) Destroy(_dropletMaterial);
            if (_overlayMaterial != null) Destroy(_overlayMaterial);
        }

        /// <summary>서버: 부활 위치. 다른 플레이어에게서 가장 먼 3곳 중 하나 (아레나 가운데를 바라봄).</summary>
        public bool TryGetRespawnPoint(out Vector3 position, out Quaternion rotation)
            => TryGetRespawnPoint(0, out position, out rotation);

        public bool TryGetRespawnPoint(int area, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (_respawnPoints.Length == 0)
            {
                return false;
            }

            var scored = new List<(float distance, Vector3 point)>();
            foreach (var point in _respawnPoints)
            {
                if ((area == 1 && point.z <= transform.position.z) || (area == 2 && point.z >= transform.position.z))
                {
                    continue;
                }

                var nearest = float.MaxValue;
                foreach (var gun in PlayerPaintGun.All)
                {
                    var feet = gun.NetPlayer != null ? gun.NetPlayer.Feet : null;
                    if (feet != null && Contains(feet.position))
                    {
                        nearest = Mathf.Min(nearest, (feet.position - point).sqrMagnitude);
                    }
                }

                scored.Add((nearest, point));
            }

            if (scored.Count == 0)
            {
                return TryGetRespawnPoint(0, out position, out rotation);
            }

            scored.Sort((a, b) => b.distance.CompareTo(a.distance));
            position = scored[Random.Range(0, Mathf.Min(3, scored.Count))].point;
            var toCenter = transform.position - position;
            toCenter.y = 0f;
            rotation = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter) : Quaternion.identity;
            return true;
        }

        public bool TryGetSpectatorPoint(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (_spectatorPoints.Length == 0)
            {
                return false;
            }

            position = _spectatorPoints[Random.Range(0, _spectatorPoints.Length)];
            var toCenter = transform.position - position;
            toCenter.y = 0f;
            rotation = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter) : Quaternion.identity;
            return true;
        }

        public bool Contains(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            return Mathf.Abs(local.x) <= _size.x / 2f && Mathf.Abs(local.z) <= _size.z / 2f && local.y >= -1f && local.y <= _size.y;
        }

        // ───────────── 날아가는 공 ─────────────

        public void SpawnProjectile(ulong shooter, ushort shotId, byte pellet, Vector3 origin, Vector3 velocity, PaintWeaponSpec spec, int colorIndex, AvatarHitboxes ignore, float maxFlight = -1f, bool pierce = false, bool allowBounce = true, float initialAge = 0f, PlayerPaintGun specialSource = null, double specialEndTime = 0, float stretch = 1f)
        {
            var stream = spec == PaintWeapons.Get(PaintWeaponType.Hose) || spec == PaintWeapons.Get(PaintWeaponType.Hose, true);
            var ball = _ballPool.Count > 0 ? _ballPool.Pop() : CreateBall();
            ball.GetComponent<Renderer>().sharedMaterial = _ballMaterials[colorIndex];
            ball.GetComponent<Renderer>().enabled = !stream;
            ball.transform.position = origin;
            ball.transform.rotation = Quaternion.identity;
            ball.transform.localScale = new Vector3(1f, 1f, stretch) * (spec.BallRadius * 2f);
            ball.SetActive(true);
            _projectiles.Add(new Projectile
            {
                Shooter = shooter, ShotId = shotId, Pellet = pellet, Origin = origin, Velocity = velocity, Gravity = spec.Gravity, EndTime = maxFlight < 0f ? spec.MaxFlight : maxFlight,
                Pierce = pierce, Stream = stream,
                Bounces = allowBounce && (spec == PaintWeapons.Get(PaintWeaponType.Bomb) || spec == PaintWeapons.Get(PaintWeaponType.Bomb, true)) ? 1 : 0,
                PendingTime = initialAge,
                SpecialSource = specialSource, SpecialEndTime = specialEndTime,
                Stretch = stretch,
                StartTime = Time.time, Color = colorIndex, Ball = ball, Ignore = ignore,
            });
        }

        /// <summary>서버 판정: 이 공은 flightTime에 플레이어를 맞힌다 → 거기서 멈추고 벽 자국을 남기지 않는다.</summary>
        public void CutProjectile(ulong shooter, ushort shotId, byte pellet, float flightTime)
        {
            foreach (var p in _projectiles)
            {
                if (p.Shooter == shooter && p.ShotId == shotId && p.Pellet == pellet)
                {
                    p.EndTime = Mathf.Min(p.EndTime, flightTime);
                    p.Cut = true;
                }
            }
        }

        private void Update()
        {
            for (var i = _projectiles.Count - 1; i >= 0; i--)
            {
                if (StepProjectile(_projectiles[i], Time.deltaTime))
                {
                    continue;
                }

                var ended = _projectiles[i];
                if (ended.Stream && (!_lastStreamEnd.TryGetValue(ended.Shooter, out var lastEnd) ||
                    Time.time - lastEnd.time > 2f || unchecked((short)(ended.ShotId - lastEnd.shot)) > 0))
                    _lastStreamEnd[ended.Shooter] = (ended.ShotId, Time.time);
                var ball = ended.Ball;
                ball.SetActive(false);
                _ballPool.Push(ball);
                _projectiles.RemoveAt(i);
            }

            UpdateOverlay();
            UpdateWeaponEffects();
        }

        // 반환: 계속 날아가면 true
        private bool StepProjectile(Projectile p, float dt)
        {
            if (p.SpecialEndTime > 0 && (p.SpecialSource == null || !p.SpecialSource.IsSpecialVisualSessionValid(p.SpecialEndTime))) return false;
            p.PendingTime += dt;
            // 서버 Trace와 같은 1/60초 구간. 렌더 프레임 간격과 무관하게 튕김 시각을 구한다.
            while (p.Travelled + p.Elapsed < p.EndTime)
            {
                var step = Mathf.Min(PaintBallistics.StepTime, p.EndTime - p.Travelled - p.Elapsed);
                if (p.PendingTime < step) break;
                var from = PaintBallistics.PositionAt(p.Origin, p.Velocity, p.Gravity, p.Elapsed);
                var to = PaintBallistics.PositionAt(p.Origin, p.Velocity, p.Gravity, p.Elapsed + step);
                RaycastHit hit = default;
                var delta = to - from;
                var collided = p.SpecialEndTime <= 0 && (p.Pierce
                    ? Physics.Raycast(from, delta.normalized, out hit, delta.magnitude, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore)
                    : PaintBallistics.RaycastWorldOrBody(from, to, p.Ignore, out hit));
                if (!p.Cut && collided && p.Bounces > 0 && !PaintBallistics.IsBody(hit.collider) && hit.normal.y < PaintWeapons.BombBounceWallMaxNormalY)
                {
                    var consumed = step * Mathf.Clamp01(hit.distance / Mathf.Max(0.00001f, delta.magnitude));
                    var hitTime = p.Elapsed + consumed;
                    p.Origin = hit.point + hit.normal * 0.05f;
                    p.Velocity = Vector3.Reflect(PaintBallistics.VelocityAt(p.Velocity, p.Gravity, hitTime), hit.normal) * PaintWeapons.BombBounceDamping;
                    p.Travelled += hitTime;
                    p.Elapsed = 0f;
                    p.PendingTime -= consumed;
                    p.Bounces--;
                    PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, hit.point, 0.2f);
                    continue;
                }
                p.PendingTime -= step;
                p.Elapsed += step;
                if (p.Stream && collided)
                    EmitDroplets(hit.point, hit.normal * 2f, 1.2f, 4, p.Color, Random.Range(0.02f, 0.035f), 0.3f);
                if (!p.Cut && collided)
                {
                    if (!PaintBallistics.IsBody(hit.collider) && !hit.collider.TryGetComponent<PaintableSurface>(out _))
                        AddWorldSplat(hit, delta, p.Color);
                    else if (!PaintBallistics.IsBody(hit.collider))
                        PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, hit.point, 0.4f);
                    return false;
                }
            }
            p.Ball.transform.position = PaintBallistics.PositionAt(p.Origin, p.Velocity, p.Gravity,
                Mathf.Min(p.Elapsed + p.PendingTime, p.EndTime - p.Travelled));
            if (p.Stretch > 1f)
            {
                var velocity = PaintBallistics.VelocityAt(p.Velocity, p.Gravity, p.Elapsed + p.PendingTime);
                if (velocity.sqrMagnitude > 0.0001f) p.Ball.transform.rotation = Quaternion.LookRotation(velocity);
            }
            return p.Travelled + p.Elapsed < p.EndTime;
        }

        public int CollectStream(ulong shooter, ushort fromShotId, List<Vector3> points)
        {
            points.Clear();
            var expected = fromShotId;
            for (var i = 0; i < 16; i++)
            {
                Projectile found = null;
                // 번호는 ushort로 순환한다. 최대 두 샷까지의 네트워크 간격만 잇는다.
                for (var gap = 0; gap <= 2 && found == null; gap++)
                {
                    var id = unchecked((ushort)(expected - gap));
                    if (_lastStreamEnd.TryGetValue(shooter, out var end) && Time.time - end.time < 2f && unchecked((short)(id - end.shot)) <= 0)
                        return points.Count;
                    foreach (var p in _projectiles)
                    {
                        if (p.Shooter != shooter || !p.Stream || p.ShotId != id) continue;
                        if (p.Cut || p.Elapsed >= p.EndTime) return points.Count;
                        found = p;
                        break;
                    }
                }
                if (found == null) break;
                points.Add(found.Ball.transform.position);
                expected = unchecked((ushort)(found.ShotId - 1));
            }
            return points.Count;
        }

        private Transform CreateEffect(PrimitiveType type, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        public void ShowRailBeam(Vector3 from, Vector3 to, int color, float charge, bool special = false)
        {
            if ((to - from).sqrMagnitude < 0.0001f) return;
            // 첫 사용 때 네 발분을 준비하고 이후에는 순환 재사용한다.
            for (var i = 0; i < _beams.Length; i++)
            {
                if (_beams[i] != null) continue;
                var item = new RailBeam
                {
                    Core = CreateEffect(PrimitiveType.Cube, "RailCore"),
                    Shell = CreateEffect(PrimitiveType.Cube, "RailShell"),
                    Flash = CreateEffect(PrimitiveType.Sphere, "RailFlash"),
                };
                for (var j = 0; j < item.Spiral.Length; j++) item.Spiral[j] = CreateEffect(PrimitiveType.Sphere, "RailSpiral");
                _beams[i] = item;
            }
            var beam = _beams[_nextBeam++ % _beams.Length];
            beam.From = from;
            beam.To = to;
            beam.Charge = charge;
            beam.Special = special;
            beam.Start = Time.time;
            beam.Core.GetComponent<Renderer>().sharedMaterial = _whiteMaterial;
            beam.Shell.GetComponent<Renderer>().sharedMaterial = _beamMaterials[color];
            beam.Flash.GetComponent<Renderer>().sharedMaterial = _whiteMaterial;
            foreach (var dot in beam.Spiral) dot.GetComponent<Renderer>().sharedMaterial = _ballMaterials[color];
            UpdateWeaponEffects();
        }

        public void ShowSwipe(Vector3 from, Vector3 to, int color)
        {
            for (var i = 0; i < _swipes.Length; i++)
                if (_swipes[i] == null) _swipes[i] = new Swipe { Transform = CreateEffect(PrimitiveType.Cube, "MopSwipe") };
            var swipe = _swipes[_nextSwipe++ % _swipes.Length];
            var delta = to - from;
            swipe.Length = delta.magnitude;
            swipe.Start = Time.time;
            swipe.Transform.SetPositionAndRotation((from + to) / 2f,
                Quaternion.LookRotation(delta.sqrMagnitude > 0.0001f ? delta : Vector3.forward));
            swipe.Transform.GetComponent<Renderer>().sharedMaterial = _ballMaterials[color];
            swipe.Transform.gameObject.SetActive(true);
        }

        private void UpdateWeaponEffects()
        {
            foreach (var beam in _beams)
            {
                if (beam == null) continue;
                var age = Time.time - beam.Start;
                if (age >= 0.6f)
                {
                    // 끝난 빔(또는 한 번도 안 쓴 빔: From == To)은 끄기만 한다
                    if (!beam.Core.gameObject.activeSelf) continue;
                    beam.Core.gameObject.SetActive(false);
                    beam.Shell.gameObject.SetActive(false);
                    beam.Flash.gameObject.SetActive(false);
                    foreach (var dot in beam.Spiral) dot.gameObject.SetActive(false);
                    continue;
                }
                beam.Core.gameObject.SetActive(true);
                beam.Shell.gameObject.SetActive(true);
                beam.Flash.gameObject.SetActive(age < 0.15f);
                var rotation = Quaternion.LookRotation(beam.To - beam.From);
                var length = Vector3.Distance(beam.From, beam.To);
                var remaining = 1f - Mathf.Clamp01(age / 0.6f);
                beam.Core.SetPositionAndRotation((beam.From + beam.To) / 2f, rotation);
                beam.Shell.SetPositionAndRotation((beam.From + beam.To) / 2f, rotation);
                // 흰 심은 빠르게, 반투명 색 외피는 천천히 가늘어진다.
                var width = beam.Special ? 1.3f : 1f;
                var shellWidth = Mathf.Lerp(0.06f, 0.14f, beam.Charge) * remaining * width;
                beam.Core.localScale = new Vector3(0.03f * remaining * remaining * width, 0.03f * remaining * remaining * width, length);
                beam.Shell.localScale = new Vector3(shellWidth, shellWidth, length);
                beam.Flash.position = beam.From;
                beam.Flash.localScale = Vector3.one * (0.25f * (1f - Mathf.Clamp01(age / 0.15f)));
                for (var j = 0; j < beam.Spiral.Length; j++)
                {
                    var dot = beam.Spiral[j];
                    dot.gameObject.SetActive(age < 0.5f);
                    if (age >= 0.5f) continue;
                    var fraction = j / (float)(beam.Spiral.Length - 1);
                    var angle = fraction * Mathf.PI * 10f + age * 12f;
                    dot.position = Vector3.Lerp(beam.From, beam.To, fraction) + rotation * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.12f;
                    dot.localScale = Vector3.one * (0.05f * (1f - age / 0.5f));
                }
            }
            foreach (var swipe in _swipes)
            {
                if (swipe == null) continue;
                var remaining = 1f - Mathf.Clamp01((Time.time - swipe.Start) / 0.2f);
                swipe.Transform.gameObject.SetActive(remaining > 0f);
                swipe.Transform.localScale = new Vector3(0.16f * remaining, 0.02f * remaining, swipe.Length);
            }
        }

        private GameObject CreateBall()
        {
            var go = new GameObject("PaintBall");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * (BallRadius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = _sphereMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        // ───────────── 자국 ─────────────

        /// <summary>
        /// 면에 물감 자국 하나 (자국마다 모양이 다르고, 퍼지고, 기운 면이면 흘러내린다). travel = 공이 날아온 방향 (비스듬하면 그쪽으로 길게).
        /// 상자 충돌이면 셰이더가 그 면 밖을 잘라 모서리에서 허공에 걸치지 않고, 그 밖의 충돌은 아래에 면이 없는 만큼 작게 찍는다.
        /// </summary>
        /// <summary>벽·바닥 물감 자국을 모두 지운다 (물감 초기화·라운드 시작).</summary>
        public void ClearWorldSplats()
        {
            foreach (var projectile in _projectiles)
            {
                projectile.Ball.SetActive(false);
                _ballPool.Push(projectile.Ball);
            }
            _projectiles.Clear();
            if (TryGetComponent<PaintFootsteps>(out var footsteps)) footsteps.ClearPaint();
            _lastStreamEnd.Clear();
            System.Array.Fill(_overlayStarts, -10f);
            if (_overlayRenderer != null) _overlayRenderer.enabled = false;
            foreach (var splat in _worldSplats)
            {
                if (splat != null) Destroy(splat);
            }

            _worldSplats.Clear();
        }

        public void AddWorldSplat(RaycastHit hit, Vector3 travel, int colorIndex)
        {
            PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, hit.point, 0.4f);
            GameObject splat;
            if (_worldSplats.Count >= _maxWorldSplats)
            {
                splat = _worldSplats.Dequeue(); // 가장 오래된 자국을 다시 쓴다
            }
            else
            {
                splat = CreateQuad("PaintSplat", transform);
                splat.GetComponent<Renderer>().sharedMaterial = _splatMaterial;
            }

            var normal = hit.normal;
            // 겹친 자국끼리 깜빡이지 않게 나중 자국을 아주 조금 더 띄운다
            _splatOrder = (_splatOrder + 1) % 20;
            splat.transform.SetPositionAndRotation(hit.point + normal * (0.01f + _splatOrder * 0.0005f),
                Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));

            var size = Random.Range(1.2f, 1.7f); // 판 크기 (자국 몸통은 그 약 40 %, 나머지는 튄 갈래·흘러내림 자리)
            var clipAxes = Vector4.zero;
            var clipMatrix = Matrix4x4.identity;
            if (hit.collider is BoxCollider box)
            {
                var boxToWorld = box.transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size);
                clipMatrix = boxToWorld.inverse;
                var local = box.transform.InverseTransformDirection(normal);
                var a = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
                clipAxes = a.x >= a.y && a.x >= a.z ? new Vector4(0f, 1f, 1f) : a.y >= a.z ? new Vector4(1f, 0f, 1f) : new Vector4(1f, 1f, 0f);
            }
            else
            {
                size *= CoveredFraction(hit, splat.transform, size * 0.2f);
            }

            splat.transform.localScale = Vector3.one * size;

            var along = Vector3.ProjectOnPlane(travel, normal);
            var facing = travel.sqrMagnitude > 1e-6f ? Mathf.Abs(Vector3.Dot(travel.normalized, normal)) : 1f;
            var dir = splat.transform.InverseTransformDirection(along);
            var down = splat.transform.InverseTransformDirection(Vector3.ProjectOnPlane(Vector3.down, normal));

            _splatProperties.SetColor(BaseColorId, PaintPalette.Colors[colorIndex]);
            _splatProperties.SetFloat(SeedId, Random.Range(0f, 100f));
            _splatProperties.SetFloat(BirthTimeId, Time.timeSinceLevelLoad); // 셰이더 _Time.y와 같은 시계
            _splatProperties.SetVector(DirId, along.sqrMagnitude > 1e-6f ? new Vector4(dir.x, dir.y, 0f, 0f) : (Vector4)Random.insideUnitCircle.normalized);
            _splatProperties.SetFloat(StretchId, Mathf.Lerp(2.2f, 1f, facing));
            _splatProperties.SetVector(DownId, new Vector4(down.x, down.y, 0f, 0f));
            _splatProperties.SetMatrix(ClipMatrixId, clipMatrix);
            _splatProperties.SetVector(ClipAxesId, clipAxes);
            splat.GetComponent<Renderer>().SetPropertyBlock(_splatProperties);
            _worldSplats.Enqueue(splat);
        }

        // 자국 둘레 8곳 아래에 같은 면이 있는지 본다 → 1(다 있음) ~ 0.3(거의 없음). 모서리·가는 물체에서 자국이 허공에 뜨지 않게.
        private static float CoveredFraction(RaycastHit hit, Transform plane, float radius)
        {
            var covered = 0;
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Mathf.PI / 4f;
                var offset = (plane.right * Mathf.Cos(angle) + plane.up * Mathf.Sin(angle)) * radius;
                if (hit.collider.Raycast(new Ray(hit.point + hit.normal * 0.05f + offset, -hit.normal), out _, 0.15f))
                {
                    covered++;
                }
            }

            var fraction = covered / 8f;
            return Mathf.Lerp(0.3f, 1f, fraction * fraction);
        }

        /// <summary>아바타에 묻은 물감: 캐릭터 텍스처 위 물감 레이어에 칠한다 (공이 도착하는 delay 뒤에).</summary>
        /// <param name="part">맞은 몸 판정 콜라이더. localPoint·localNormal은 그 기준 → 공이 도착할 때의 자세로 계산한다.</param>
        public void AddAvatarSplat(Transform avatarRoot, Transform part, Vector3 localPoint, Vector3 localNormal, int colorIndex, float delay)
        {
            StartCoroutine(AddAvatarSplatLater(avatarRoot, part, localPoint, localNormal, colorIndex, delay));
        }

        private IEnumerator AddAvatarSplatLater(Transform avatarRoot, Transform part, Vector3 localPoint, Vector3 localNormal, int colorIndex, float delay)
        {
            var generation = TurfManager.Generation;
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }
            if (generation != TurfManager.Generation) yield break;

            if (avatarRoot == null || part == null || _avatarOverlayMaterial == null || _avatarStampMaterial == null)
            {
                yield break;
            }

            AvatarPaint.GetOrAdd(avatarRoot, _avatarOverlayMaterial, _avatarStampMaterial)
                .Stamp(part.TransformPoint(localPoint), part.TransformDirection(localNormal).normalized, PaintPalette.Colors[colorIndex], _avatarSplatRadius);
        }

        private GameObject CreateQuad(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        // ───────────── 물감 폭탄 터짐 ─────────────

        private void BuildDroplets()
        {
            var go = new GameObject("PaintDroplets");
            go.transform.SetParent(transform, false);
            _droplets = go.AddComponent<ParticleSystem>();
            _droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _droplets.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 160;
            var emission = _droplets.emission;
            emission.enabled = false;
            var shape = _droplets.shape;
            shape.enabled = false;
            var collision = _droplets.collision;
            collision.enabled = false;
            _dropletMaterial = new Material(_ballMaterial);
            // 공의 Unlit 셰이더는 정점 색을 읽지 않아, 분수에서도 쓰는 파티클 셰이더로 색을 받는다.
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null) _dropletMaterial.shader = shader;
            // 빌드에는 분수 머티리얼의 투명 변형만 들어간다. 블렌드는 공(One/Zero) 그대로라 불투명하게 그려진다.
            _dropletMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _dropletMaterial.SetColor(BaseColorId, Color.white);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = _sphereMesh;
            renderer.sharedMaterial = _dropletMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _droplets.Play();
        }

        public void EmitDroplets(Vector3 point, Vector3 velocity, float spread, int count, int color, float size, float life)
        {
            if (_droplets == null) return;
            var emit = new ParticleSystem.EmitParams
            {
                position = point,
                startColor = PaintPalette.Colors[color],
                startSize = size,
                startLifetime = life,
            };
            for (var i = 0; i < count; i++)
            {
                emit.velocity = velocity + Random.insideUnitSphere * spread;
                _droplets.Emit(emit, 1);
            }
        }

        public void ShowFizzle(Vector3 point, int color, float delay)
        {
            StartCoroutine(FizzleLater(point, color, delay));
        }

        private IEnumerator FizzleLater(Vector3 point, int color, float delay)
        {
            var generation = TurfManager.Generation;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (generation != TurfManager.Generation) yield break;
            PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, point, 0.15f);
            for (var i = 0; i < 6; i++)
                EmitDroplets(point, Random.onUnitSphere * 1.5f, 0f, 1, color, 0.025f, 0.35f);
            var blob = _ballPool.Count > 0 ? _ballPool.Pop() : CreateBall();
            blob.GetComponent<Renderer>().sharedMaterial = _ballMaterials[color];
            blob.GetComponent<Renderer>().enabled = true;
            blob.transform.SetPositionAndRotation(point, Quaternion.identity);
            blob.SetActive(true);
            const float grow = 0.12f, fall = 0.1f;
            for (var t = 0f; t < grow + fall; t += Time.deltaTime)
            {
                var size = t < grow ? Mathf.Lerp(0.06f, 0.5f, t / grow) : 0.5f * (1f - (t - grow) / fall);
                blob.transform.localScale = Vector3.one * size;
                yield return null;
            }
            blob.SetActive(false);
            _ballPool.Push(blob);
        }

        /// <summary>폭탄이 터지는 모습: 면 위로 납작한 물감 덩어리가 0.18초 동안 radius까지 부풀었다가 0.15초 만에 꺼진다 (delay 뒤).</summary>
        public void ShowBurst(Vector3 point, Vector3 normal, int colorIndex, float radius, float delay)
        {
            StartCoroutine(BurstLater(point, normal, colorIndex, radius, delay));
        }

        private IEnumerator BurstLater(Vector3 point, Vector3 normal, int colorIndex, float radius, float delay)
        {
            var generation = TurfManager.Generation;
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }
            if (generation != TurfManager.Generation) yield break;

            PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, point, 0.4f);
            var blob = _ballPool.Count > 0 ? _ballPool.Pop() : CreateBall();
            blob.GetComponent<Renderer>().sharedMaterial = _ballMaterials[colorIndex];
            blob.GetComponent<Renderer>().enabled = true;
            blob.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, normal));
            blob.SetActive(true);
            const float grow = 0.18f, fall = 0.15f;
            for (var t = 0f; t < grow + fall; t += Time.deltaTime)
            {
                var size = t < grow
                    ? Mathf.Lerp(0.3f, radius * 1.8f, 1f - (1f - t / grow) * (1f - t / grow))
                    : radius * 1.8f * (1f - (t - grow) / fall);
                var height = t < grow ? size * 0.45f : size * 0.2f;
                blob.transform.localScale = new Vector3(size, height, size);
                yield return null;
            }

            blob.SetActive(false);
            _ballPool.Push(blob);
        }

        // ───────────── 내가 맞았을 때 화면 물감 ─────────────

        public void ShowHitOverlay(Transform eye, int colorIndex, bool head)
        {
            if (eye == null || _screenSplatMaterial == null)
            {
                return;
            }

            if (_overlayRenderer == null)
            {
                _overlayMaterial = new Material(_screenSplatMaterial);
                _overlayRenderer = CreateQuad("PaintHitOverlay", eye).GetComponent<Renderer>();
                _overlayRenderer.sharedMaterial = _overlayMaterial;
            }

            // 판 하나가 시야 전체를 덮는다 (스테레오 눈 어긋남만큼 10 % 여유). 판은 돌리지 않는다 → 물감이 항상 화면 아래로 흐른다
            var camera = eye.GetComponent<Camera>();
            const float z = 0.3f, margin = 1.1f;
            var aspect = camera != null ? camera.aspect : 1f;
            var h = Mathf.Tan((camera != null ? camera.fieldOfView : 90f) * Mathf.Deg2Rad * 0.5f) * z;
            var t = _overlayRenderer.transform;
            t.SetParent(eye, false);
            t.localPosition = new Vector3(0f, 0f, z);
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(2f * h * aspect * margin, 2f * h * margin, 1f);
            _overlayMaterial.SetVector(PlaneHalfId, new Vector4(aspect * margin, margin, 0f, 0f));

            // 위치는 시야 반높이 = 1 단위. 머리는 가운데, 몸은 가장자리 고리(위쪽에 더 자주 → 흘러내리는 게 보임).
            // 몸 물감이 아직 남아 있으면 그 옆에 붙여 덩어리끼리 이어지게 한다.
            Vector2 center;
            float size;
            if (head)
            {
                center = new Vector2(Random.Range(-0.08f, 0.08f) * aspect, Random.Range(-0.08f, 0.08f));
                size = Random.Range(0.9f, 1.1f);
            }
            else
            {
                var chained = Time.time - _lastBodyTime < OverlayDuration - 0.6f;
                _lastBodyAngle = chained
                    ? _lastBodyAngle + Random.Range(12f, 22f) * (Random.value < 0.5f ? -1f : 1f)
                    : RandomBodyOverlayAngle();
                _lastBodyRadius = chained
                    ? Mathf.Clamp(_lastBodyRadius + Random.Range(-0.1f, 0.1f), 0.45f, 0.85f)
                    : Random.Range(0.45f, 0.85f);
                _lastBodyTime = Time.time;
                var radians = _lastBodyAngle * Mathf.Deg2Rad;
                center = new Vector2(Mathf.Cos(radians) * _lastBodyRadius * aspect, Mathf.Sin(radians) * _lastBodyRadius);
                size = Random.Range(0.45f, 0.65f);
            }

            var slot = _overlayNext;
            _overlayNext = (_overlayNext + 1) % MaxOverlays;
            _overlayStarts[slot] = Time.time;
            _overlaySplats[slot] = new Vector4(center.x, center.y, size, Random.Range(0f, 1000f));
            var color = PaintPalette.Colors[colorIndex];
            _overlayColors[slot] = new Vector4(color.r, color.g, color.b, 0f);
            _overlayRenderer.enabled = true;
            UpdateOverlay();
        }

        private static float RandomBodyOverlayAngle()
        {
            return Random.value < 0.6f ? Random.Range(0f, 180f) : Random.Range(180f, 360f);
        }

        private void UpdateOverlay()
        {
            if (_overlayRenderer == null || !_overlayRenderer.enabled)
            {
                return;
            }

            // 퍼짐·흘러내림·흐려짐·합쳐짐은 셰이더가 나이(초)로 계산한다
            var any = false;
            for (var i = 0; i < MaxOverlays; i++)
            {
                var age = Time.time - _overlayStarts[i];
                var alive = age < OverlayDuration;
                any |= alive;
                _overlayColors[i].w = alive ? age : -1f;
            }

            _overlayRenderer.enabled = any;
            _overlayMaterial.SetVectorArray(SplatsId, _overlaySplats);
            _overlayMaterial.SetVectorArray(SplatColorsId, _overlayColors);
        }

        // ───────────── 머티리얼 ─────────────

        private static Material[] CreateColored(Material template)
        {
            var result = new Material[PaintPalette.Colors.Length];
            if (template == null)
            {
                Debug.LogWarning("[PaintArena] 물감 머티리얼이 비어 있습니다. Tools/Setup/Build World Scene을 다시 실행하세요.");
                return result;
            }

            for (var i = 0; i < result.Length; i++)
            {
                result[i] = new Material(template) { name = $"{template.name}_{i}" };
                result[i].SetColor(BaseColorId, PaintPalette.Colors[i]);
            }

            return result;
        }

        private static void DestroyAll(Material[] materials)
        {
            if (materials == null)
            {
                return;
            }

            foreach (var m in materials)
            {
                if (m != null)
                {
                    Destroy(m);
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, _size.y / 2f, 0f), _size);
        }
    }
}
