using System.Collections.Generic;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 안쪽을 시드로 짓는다 (지시서 054a, 모든 기기). 색이 빠진 회색 사무소: 벽(사무실 벽지·걸레받이)·천장·형광등 판·사무실 책상·
    /// 휴게실(따뜻한 등불·안전선)·길 안내 화살표·이상한 디테일 몇 개. 재질마다 메시 하나로 합쳐 드로우콜을 줄인다.
    /// 광원은 만들지 않는다 (Quest: 내 손전등 1개만). 깜빡이는 형광등은 MaterialPropertyBlock 색만 바꾼다.
    /// 입구 홀·출구 방·문·포털은 빌더가 만든 고정 부분이다.
    /// </summary>
    public class MazeMap : MonoBehaviour
    {
        [SerializeField] private Material _wall, _furniture, _ceiling, _lamp, _refuge, _poster;

        public static MazeMap Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>지도를 새로 지었다 (MazeDirector·MazeGuide가 다시 계산)</summary>
        public static event System.Action Rebuilt;

        public MazeGrid Grid { get; private set; }

        private Transform _root;
        private readonly GameObject[] _trails = new GameObject[2];
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private Texture2D _wallTexture, _ceilingTexture;
        private Material _ownedWall, _ownedCeiling;
        private Renderer _flicker;
        private MaterialPropertyBlock _flickerBlock;
        private float _nextFlicker;
        private bool _flickerOn = true;
        private System.Random _flickerRandom;

        private void Awake()
        {
            Instance = this;
            _flickerBlock = new MaterialPropertyBlock();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                _wallTexture = WallTexture();
                _ceilingTexture = CeilingTexture();
                // 재질 에셋을 바꾸지 않게 복사본에 텍스처를 넣는다
                if (_wall != null) { _wall = new Material(_wall); _wall.SetTexture("_BaseMap", _wallTexture); _ownedWall = _wall; }
                if (_ceiling != null) { _ceiling = new Material(_ceiling); _ceiling.SetTexture("_BaseMap", _ceilingTexture); _ownedCeiling = _ceiling; }
            }

            Build(MazeGrid.Current.Seed);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Clear();
            if (_ownedWall != null) Destroy(_ownedWall);
            if (_ownedCeiling != null) Destroy(_ownedCeiling);
            if (_wallTexture != null) Destroy(_wallTexture);
            if (_ceilingTexture != null) Destroy(_ceilingTexture);
        }

        /// <summary>휴게실 i의 길 안내 화살표 (MazeGuide가 켜고 끈다)</summary>
        public GameObject Trail(int i) => _trails[i];

        /// <summary>시드로 다시 짓는다. 같은 시드면 아무것도 안 한다.</summary>
        public void Build(int seed)
        {
            if (Grid != null && Grid.Seed == seed && _root != null) return;
            Clear();
            Grid = new MazeGrid(seed);
            MazeGrid.Current = Grid;
            _flickerRandom = new System.Random(seed ^ 0x5f3759df);
            _root = new GameObject("Generated").transform;
            _root.SetParent(transform, false);

            var walls = new BoxMesh();
            foreach (var (center, size) in Grid.WallBoxes()) walls.Add(center, size, Quaternion.identity);
            Emit("Walls", walls, _wall, true);

            var ceiling = new BoxMesh();
            ceiling.Add(new Vector3(MazeGrid.Extent / 2f, MazeGrid.WallHeight + 0.05f, MazeGrid.Extent / 2f), new Vector3(MazeGrid.Extent + 0.3f, 0.1f, MazeGrid.Extent + 0.3f), Quaternion.identity, 1.2f);
            Emit("Ceiling", ceiling, _ceiling, false);

            BuildLamps();
            BuildOffices();
            BuildRefuges();
            BuildOddities();

            // 내가 미로 밖이면 새로 만든 것을 숨긴다 (구역에 들어오면 WorldZones가 다시 켠다)
            var zones = WorldZones.Instance;
            if (zones != null && zones.CurrentKind != ZoneKind.Maze)
            {
                foreach (var r in _root.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            }

            Debug.Log($"[MazeMap] 지도 시드 {seed}: 사무실 {Grid.Offices.Count} · 휴게실 {Grid.Refuges[0]}·{Grid.Refuges[1]} · 병 자리 {Grid.JarSpots.Count}");
            Rebuilt?.Invoke();
        }

        private void Clear()
        {
            foreach (var mesh in _meshes)
            {
                if (mesh != null) Destroy(mesh);
            }

            _meshes.Clear();
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
            _flicker = null;
            _trails[0] = _trails[1] = null;
        }

        private void Update()
        {
            if (_flicker == null || Time.time < _nextFlicker) return;
            // 형광등 몇 개가 가끔 짧게 꺼졌다 켜진다 (광원 없음, 색만)
            _flickerOn = !_flickerOn;
            _nextFlicker = Time.time + (_flickerOn ? 0.6f + (float)_flickerRandom.NextDouble() * 3.5f : 0.05f + (float)_flickerRandom.NextDouble() * 0.18f);
            _flickerBlock.SetColor("_BaseColor", _flickerOn ? new Color(0.75f, 0.78f, 0.74f) : new Color(0.08f, 0.09f, 0.09f));
            _flicker.SetPropertyBlock(_flickerBlock);
        }

        // ───────── 짓기 ─────────

        private void BuildLamps()
        {
            var steady = new BoxMesh();
            var flicker = new BoxMesh();
            var random = new System.Random(Grid.Seed + 11);
            for (var c = 0; c < MazeGrid.Size * MazeGrid.Size; c++)
            {
                if (Grid.IsRefuge(c) || random.NextDouble() < 0.35) continue;
                // 긴 쪽 = 길 방향 (동서로 뚫렸으면 x로)
                var eastWest = Grid.IsOpen(c, c + 1) || (MazeGrid.X(c) > 0 && Grid.IsOpen(c, c - 1));
                var rotation = Quaternion.Euler(0f, eastWest ? 90f : 0f, 0f);
                var target = random.NextDouble() < 0.12 ? flicker : steady;
                target.Add(MazeGrid.LocalCenter(c) + Vector3.up * (MazeGrid.WallHeight - 0.03f), new Vector3(0.32f, 0.05f, 1.3f), rotation);
            }

            Emit("Lamps", steady, _lamp, false);
            if (flicker.Count > 0) _flicker = Emit("LampsFlicker", flicker, _lamp, false).GetComponent<Renderer>();
        }

        private void BuildOffices()
        {
            var furniture = new BoxMesh();
            var collidersRoot = new GameObject("DeskColliders").transform;
            collidersRoot.SetParent(_root, false);
            var random = new System.Random(Grid.Seed + 23);
            foreach (var origin in Grid.Offices)
            {
                // 2×2 사무실 가운데 책상 4개 묶음 (칸 중심 사이 길은 비움) + 칸막이 + 의자
                var center = MazeGrid.LocalCenter(origin) + new Vector3(MazeGrid.Cell / 2f, 0f, MazeGrid.Cell / 2f);
                var rotation = Quaternion.Euler(0f, random.Next(2) * 90f, 0f);
                for (var i = 0; i < 4; i++)
                {
                    var offset = new Vector3(i % 2 == 0 ? -0.72f : 0.72f, 0f, i < 2 ? -0.38f : 0.38f);
                    var top = center + rotation * (offset + Vector3.up * 0.74f);
                    furniture.Add(top, new Vector3(1.4f, 0.05f, 0.7f), rotation);
                    furniture.Add(center + rotation * (offset + new Vector3(0f, 0.37f, i < 2 ? -0.3f : 0.3f)), new Vector3(1.3f, 0.7f, 0.04f), rotation); // 앞판
                    // 의자 (가끔 넘어져 있거나 비뚤어짐)
                    var chairSide = i < 2 ? -1f : 1f;
                    var chairTurn = Quaternion.Euler(0f, (float)(random.NextDouble() * 50 - 25), random.NextDouble() < 0.12 ? 90f : 0f);
                    var chair = center + rotation * (offset + new Vector3(0f, 0.25f, chairSide * 0.95f));
                    furniture.Add(chair, new Vector3(0.45f, 0.08f, 0.45f), rotation * chairTurn);
                    furniture.Add(chair + rotation * chairTurn * new Vector3(0f, 0.3f, chairSide * 0.2f), new Vector3(0.45f, 0.55f, 0.06f), rotation * chairTurn);
                    // 모니터
                    furniture.Add(top + rotation * new Vector3(0f, 0.2f, chairSide * -0.1f), new Vector3(0.5f, 0.32f, 0.04f), rotation);
                }

                furniture.Add(center + rotation * new Vector3(0f, 0.65f, 0f), new Vector3(2.9f, 1.3f, 0.05f), rotation); // 가운데 칸막이
                var desk = new GameObject("Desk").AddComponent<BoxCollider>();
                desk.transform.SetParent(collidersRoot, false);
                desk.transform.SetLocalPositionAndRotation(center + Vector3.up * 0.5f, rotation);
                desk.size = new Vector3(2.9f, 1f, 1.5f);
            }

            Emit("Furniture", furniture, _furniture, false);
        }

        private void BuildRefuges()
        {
            var glow = new BoxMesh();
            var furniture = new BoxMesh();
            var half = MazeGrid.Cell * 1.5f;
            for (var r = 0; r < 2; r++)
            {
                var center = MazeGrid.LocalCenter(Grid.Refuges[r]);
                for (var i = 0; i < 4; i++)
                {
                    var rotation = Quaternion.Euler(0f, 90f * i, 0f);
                    // 휴게실 둘레 안전선 (바닥) + 가운데 칸 모서리 위 따뜻한 등
                    glow.Add(center + rotation * new Vector3(0f, 0.015f, half - 0.2f), new Vector3(half * 2f - 0.4f, 0.02f, 0.08f), rotation);
                    var corner = center + rotation * new Vector3(MazeGrid.Cell / 2f, 0f, MazeGrid.Cell / 2f);
                    glow.Add(corner + Vector3.up * 2.75f, new Vector3(0.28f, 0.5f, 0.28f), rotation);
                    furniture.Add(corner + Vector3.up * 3.15f, new Vector3(0.05f, 0.5f, 0.05f), rotation);
                    // 소파 (가운데 칸 둘레, 길을 막지 않게 칸 가장자리)
                    if (i % 2 == r)
                    {
                        var sofa = center + rotation * new Vector3(0f, 0.22f, MazeGrid.Cell / 2f + 1.2f);
                        furniture.Add(sofa, new Vector3(1.8f, 0.44f, 0.8f), rotation);
                        furniture.Add(sofa + rotation * new Vector3(0f, 0.35f, 0.35f), new Vector3(1.8f, 0.5f, 0.12f), rotation);
                    }
                }

                glow.Add(center + Vector3.up * 0.012f, new Vector3(2.6f, 0.01f, 2.6f), Quaternion.identity); // 가운데 깔개
                _trails[r] = BuildTrail(Grid.Refuges[r], $"Trail_{r}");
            }

            Emit("RefugeGlow", glow, _refuge, false);
            Emit("RefugeFurniture", furniture, _furniture, false);
        }

        // 휴게실 가운데에서 출구 쪽으로 5걸음, 갈림길마다 실제 진행 방향 화살표 (046 길 안내)
        private GameObject BuildTrail(int cell, string name)
        {
            var mesh = new BoxMesh();
            var distance = new int[MazeGrid.Size * MazeGrid.Size];
            Grid.Distances(MazeGrid.Exit, distance);
            for (var step = 0; step < 5 && cell != MazeGrid.Exit; step++)
            {
                var next = cell;
                foreach (var n in Grid.Neighbors(cell))
                {
                    if (distance[n] < distance[next]) next = n;
                }

                if (next == cell) break;
                var origin = MazeGrid.LocalCenter(cell) + Vector3.up * 0.04f;
                var offset = MazeGrid.LocalCenter(next) - MazeGrid.LocalCenter(cell);
                var direction = offset.normalized;
                foreach (var t in new[] { 0.29f, 0.71f })
                {
                    var tip = origin + offset * t;
                    foreach (var angle in new[] { -37f, 37f })
                    {
                        var axis = Quaternion.AngleAxis(angle, Vector3.up) * direction;
                        mesh.Add(tip - axis * 0.34f, new Vector3(0.17f, 0.016f, 0.78f), Quaternion.LookRotation(axis));
                    }
                }

                cell = next;
            }

            var go = Emit(name, mesh, _refuge, false);
            go.SetActive(false);
            return go;
        }

        // 어딘가 이상한 디테일 (무서운 그림 없이): 벽에서 끝나는 문, 천장에 붙은 책상, 같은 포스터가 이어지는 벽, 벽을 보는 의자
        private void BuildOddities()
        {
            var furniture = new BoxMesh();
            var posters = new BoxMesh();
            var random = new System.Random(Grid.Seed + 37);
            var corridor = new List<int>();
            for (var c = 0; c < MazeGrid.Size * MazeGrid.Size; c++)
            {
                if (!Grid.IsRefuge(c) && !Grid.IsOffice(c) && c != MazeGrid.Entrance && c != MazeGrid.Exit) corridor.Add(c);
            }

            int Pick() => corridor[random.Next(corridor.Count)];

            // 문 2개: 막힌 벽에 문틀과 문
            for (var i = 0; i < 2; i++)
            {
                var c = Pick();
                if (!TryWall(c, random, out var face, out var inward)) continue;
                var rotation = Quaternion.LookRotation(inward);
                var basePoint = face + inward * 0.03f;
                furniture.Add(basePoint + Vector3.up * 1.05f, new Vector3(0.95f, 2.1f, 0.05f), rotation);
                furniture.Add(basePoint + rotation * new Vector3(-0.52f, 1.08f, 0.02f), new Vector3(0.08f, 2.2f, 0.08f), rotation);
                furniture.Add(basePoint + rotation * new Vector3(0.52f, 1.08f, 0.02f), new Vector3(0.08f, 2.2f, 0.08f), rotation);
                furniture.Add(basePoint + rotation * new Vector3(0f, 2.2f, 0.02f), new Vector3(1.12f, 0.08f, 0.08f), rotation);
                furniture.Add(basePoint + rotation * new Vector3(0.35f, 1.0f, 0.06f), new Vector3(0.1f, 0.04f, 0.06f), rotation); // 손잡이
            }

            // 천장에 붙은 책상 1개
            {
                var c = Pick();
                var top = MazeGrid.LocalCenter(c) + Vector3.up * (MazeGrid.WallHeight - 0.78f);
                var rotation = Quaternion.Euler(0f, random.Next(4) * 90f, 0f);
                furniture.Add(top, new Vector3(1.4f, 0.05f, 0.7f), rotation);
                foreach (var sx in new[] { -0.62f, 0.62f })
                foreach (var sz in new[] { -0.28f, 0.28f })
                    furniture.Add(top + rotation * new Vector3(sx, 0.38f, sz), new Vector3(0.05f, 0.72f, 0.05f), rotation);
            }

            // 같은 포스터 4장이 같은 높이로 이어진 벽
            {
                var c = Pick();
                if (TryWall(c, random, out var face, out var inward))
                {
                    var along = Vector3.Cross(Vector3.up, inward);
                    var rotation = Quaternion.LookRotation(inward);
                    for (var i = -1; i <= 1; i += 2)
                    for (var j = 0; j < 2; j++)
                        posters.Add(face + inward * 0.02f + along * (i * (0.45f + j * 0.9f) * 0.5f) + Vector3.up * 1.6f, new Vector3(0.6f, 0.85f, 0.01f), rotation);
                }
            }

            // 벽을 보는 의자 2개
            for (var i = 0; i < 2; i++)
            {
                var c = Pick();
                if (!TryWall(c, random, out var face, out var inward)) continue;
                var rotation = Quaternion.LookRotation(-inward);
                var seat = face + inward * 0.6f + Vector3.up * 0.25f;
                furniture.Add(seat, new Vector3(0.45f, 0.08f, 0.45f), rotation);
                furniture.Add(seat + inward * 0.2f + Vector3.up * 0.3f, new Vector3(0.45f, 0.55f, 0.06f), rotation);
            }

            Emit("Oddities", furniture, _furniture, false);
            if (posters.Count > 0) Emit("Posters", posters, _poster, false);
        }

        // 칸 c의 막힌 벽 하나 (방 좌표 벽면 중심, 칸 안쪽 방향)
        private bool TryWall(int c, System.Random random, out Vector3 face, out Vector3 inward)
        {
            var start = random.Next(4);
            for (var k = 0; k < 4; k++)
            {
                var d = (start + k) % 4;
                int x = MazeGrid.X(c), z = MazeGrid.Z(c);
                var closed = d switch
                {
                    0 => Grid.HorizontalWall(x, z + 1),
                    1 => Grid.VerticalWall(x + 1, z),
                    2 => Grid.HorizontalWall(x, z),
                    _ => Grid.VerticalWall(x, z),
                };
                if (!closed || (c == MazeGrid.Entrance && d == 2) || (c == MazeGrid.Exit && d == 0)) continue;
                var outward = d switch { 0 => Vector3.forward, 1 => Vector3.right, 2 => Vector3.back, _ => Vector3.left };
                face = MazeGrid.LocalCenter(c) + outward * (MazeGrid.Cell / 2f - MazeGrid.WallThickness / 2f);
                inward = -outward;
                return true;
            }

            face = inward = Vector3.zero;
            return false;
        }

        private GameObject Emit(string name, BoxMesh boxes, Material material, bool collider)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root, false);
            var mesh = boxes.ToMesh(name);
            _meshes.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        // ───────── 텍스처 (실행 중 생성, OnDestroy에서 지움) ─────────

        // 사무실 벽지: 아래 걸레받이·징두리 판·가로 띠, 위는 옅은 회색. u = 가로 2.1 m마다 이음선.
        private static Texture2D WallTexture()
        {
            const int w = 64, h = 128;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Maze_WallPaper", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var v = y / (float)h;
                Color color = v < 0.035f ? new Color(0.17f, 0.16f, 0.15f)
                    : v < 0.3f ? new Color(0.46f, 0.45f, 0.42f)
                    : v < 0.32f ? new Color(0.3f, 0.29f, 0.27f)
                    : new Color(0.62f, 0.61f, 0.57f);
                if (x < 1 && v > 0.035f) color *= 0.82f; // 판 이음선
                var noise = Mathf.PerlinNoise(x * 0.31f, y * 0.13f) * 0.06f - 0.03f;
                color += new Color(noise, noise, noise);
                pixels[x + y * w] = color;
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        // 천장 타일 1장 (테두리 어둡게). u·v = 1.2 m마다 한 장.
        private static Texture2D CeilingTexture()
        {
            const int s = 32;
            var texture = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "Maze_CeilingTile", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[s * s];
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                var edge = x < 1 || y < 1;
                var dot = ((x * 7 + y * 13) % 11) == 0 ? 0.04f : 0f;
                var g = edge ? 0.32f : 0.55f - dot;
                pixels[x + y * s] = new Color(g, g, g * 0.97f);
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>
        /// 상자들을 메시 하나로. UV는 월드 크기 기준 (세로면 u = 가로 m / 2.1, v = 높이 / 벽 높이, 가로면 u·v = m / tile).
        /// 바닥면은 만들지 않는다.
        /// </summary>
        private sealed class BoxMesh
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            public int Count { get; private set; }

            public void Add(Vector3 center, Vector3 size, Quaternion rotation, float topTile = 2.1f)
            {
                Count++;
                var h = size * 0.5f;
                // 윗면
                Face(center, rotation, Vector3.up, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), h.y, topTile, true);
                Face(center, rotation, Vector3.forward, new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0), h.z, 2.1f, false);
                Face(center, rotation, Vector3.back, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), h.z, 2.1f, false);
                Face(center, rotation, Vector3.right, new Vector3(0, 0, h.z), new Vector3(0, h.y, 0), h.x, 2.1f, false);
                Face(center, rotation, Vector3.left, new Vector3(0, 0, -h.z), new Vector3(0, h.y, 0), h.x, 2.1f, false);
            }

            // normal 방향 면: 중심 + normal × depth, u 축 = right, v 축 = up (반 길이)
            private void Face(Vector3 center, Quaternion rotation, Vector3 normal, Vector3 right, Vector3 up, float depth, float tile, bool top)
            {
                var start = _vertices.Count;
                var faceCenter = normal * depth;
                var n = rotation * normal;
                for (var i = 0; i < 4; i++)
                {
                    var su = i == 0 || i == 3 ? -1f : 1f;
                    var sv = i < 2 ? -1f : 1f;
                    var local = faceCenter + right * su + up * sv;
                    var world = center + rotation * local;
                    _vertices.Add(world);
                    _normals.Add(n);
                    Vector2 uv;
                    if (top)
                    {
                        uv = new Vector2(world.x / tile, world.z / tile);
                    }
                    else
                    {
                        // 가로 = 면의 u 축을 따라 월드 거리, 세로 = 바닥 기준 높이 / 벽 높이
                        var axis = rotation * right.normalized;
                        uv = new Vector2(Vector3.Dot(world, axis) / tile, world.y / MazeGrid.WallHeight);
                    }

                    _uvs.Add(uv);
                }

                _triangles.Add(start);
                _triangles.Add(start + 2);
                _triangles.Add(start + 1);
                _triangles.Add(start);
                _triangles.Add(start + 3);
                _triangles.Add(start + 2);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
