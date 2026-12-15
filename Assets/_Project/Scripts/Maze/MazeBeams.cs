using System.Collections.Generic;
using JobExperienceWorld.Network;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 다른 사람 손전등 빛줄기 (지시서 054a, 화면 있는 기기). 진짜 광원 없이 덧그리는 원뿔 메시라 Quest 광원 비용이 없다.
    /// 내가 미로 구역에 있을 때, 미로 칸 안의 다른 사람 머리에서 앞으로 6 m. 멀리서 친구 위치가 보인다.
    /// </summary>
    public class MazeBeams : MonoBehaviour
    {
        private const float Length = 6f, Angle = 16f, Pitch = 15f;
        private const int Segments = 10;
        private const float ListSeconds = 1f;

        [SerializeField] private Material _material;

        private Mesh _cone;
        private readonly Dictionary<NetworkPlayer, Transform> _beams = new Dictionary<NetworkPlayer, Transform>();
        private readonly List<NetworkPlayer> _players = new List<NetworkPlayer>();
        private readonly List<NetworkPlayer> _stale = new List<NetworkPlayer>();
        private float _nextList;

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || _material == null)
            {
                enabled = false;
                return;
            }

            _cone = BuildCone(Length, Angle);
        }

        private void OnDestroy()
        {
            foreach (var beam in _beams.Values)
            {
                if (beam != null) Destroy(beam.gameObject);
            }

            if (_cone != null) Destroy(_cone);
        }

        private void LateUpdate()
        {
            var zones = WorldZones.Instance;
            var mine = zones != null && zones.CurrentKind == ZoneKind.Maze;
            if (Time.unscaledTime >= _nextList)
            {
                _nextList = Time.unscaledTime + ListSeconds;
                _players.Clear();
                _players.AddRange(FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None));
                _stale.Clear();
                foreach (var key in _beams.Keys)
                {
                    if (key == null || !_players.Contains(key)) _stale.Add(key);
                }

                foreach (var key in _stale)
                {
                    if (_beams[key] != null) Destroy(_beams[key].gameObject);
                    _beams.Remove(key);
                }
            }

            var eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            var slope = Mathf.Tan(Angle * Mathf.Deg2Rad);
            foreach (var player in _players)
            {
                if (player == null) continue;
                var show = mine && !player.IsOwner && player.Head != null && player.Feet != null && player.IsSpawned &&
                           MazeGrid.TryCell(player.Feet.position, out _);
                _beams.TryGetValue(player, out var beam);
                if (!show)
                {
                    if (beam != null && beam.gameObject.activeSelf) beam.gameObject.SetActive(false);
                    continue;
                }

                if (beam == null)
                {
                    beam = CreateBeam(player);
                    _beams[player] = beam;
                }

                var head = player.Head;
                var rotation = head.rotation * Quaternion.Euler(Pitch, 0f, 0f);
                // 내 눈이 원뿔 안(+0.6 m)이면 숨긴다: 안에서 보면 화면 전체가 뿌옇게 덮인다
                var local = Quaternion.Inverse(rotation) * (eye - head.position);
                var inside = local.z > -0.3f && local.z < Length && new Vector2(local.x, local.y).magnitude < slope * Mathf.Max(0f, local.z) + 0.6f;
                if (inside)
                {
                    if (beam.gameObject.activeSelf) beam.gameObject.SetActive(false);
                    continue;
                }

                if (!beam.gameObject.activeSelf) beam.gameObject.SetActive(true);
                beam.SetPositionAndRotation(head.position, rotation);
            }
        }

        private Transform CreateBeam(NetworkPlayer player)
        {
            var go = new GameObject($"Beam_{player.OwnerClientId}", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _cone;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>꼭짓점(머리) → 앞 length m 원 (반각 angle°). 정점 색 알파: 머리 쪽 진하고 끝은 0. 양면(재질 Cull Off).</summary>
        public static Mesh BuildCone(float length, float angle)
        {
            var radius = Mathf.Tan(angle * Mathf.Deg2Rad) * length;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i <= Segments; i++)
            {
                var a = i / (float)Segments * Mathf.PI * 2f;
                var ring = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, length);
                vertices.Add(new Vector3(Mathf.Cos(a) * 0.04f, Mathf.Sin(a) * 0.04f, 0.15f));
                colors.Add(new Color(1f, 1f, 1f, 1f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                vertices.Add(ring);
                colors.Add(new Color(1f, 1f, 1f, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
            }

            for (var i = 0; i < Segments; i++)
            {
                var b = i * 2;
                triangles.Add(b);
                triangles.Add(b + 1);
                triangles.Add(b + 3);
                triangles.Add(b);
                triangles.Add(b + 3);
                triangles.Add(b + 2);
            }

            var mesh = new Mesh { name = "Maze_BeamCone" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0f, length / 2f), new Vector3(radius * 2f, radius * 2f, length));
            return mesh;
        }
    }
}
