using System;
using System.Collections.Generic;
using System.IO;
using JobExperienceWorld.Paint;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 상자 블록(WorldBuilder.Block = 크기 조절한 Cube)을 물감을 칠할 수 있는 면(PaintableSurface)으로 바꾼다.
///   - 메시: 실제 크기(m)로 만든 상자. 면마다 겹치지 않는 UV를 면적에 맞춰 한 장에 배치 (밑면·뺄 면 제외)
///   - 물감 레이어 크기: 1 m당 약 28텍셀(3.6 cm), 가로·세로 각각 2의 거듭제곱 (최대 1024)
///   - 칸: 면마다 25 cm 간격 점 (서버가 칠한 넓이를 센다)
/// 정적 배칭에 묶이면 메시가 합쳐져 UV가 바뀌므로 Static을 끈다.
/// </summary>
public static class PaintSurfaceBuilder
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Paint";
    private const float TexelsPerMeter = 28f;
    private const int Padding = 3;      // 텍셀, UV 조각 사이 여백 (번짐 1텍셀 + 여유)
    private const int MaxLayerSize = 1024;
    private const float CellSize = 0.25f;

    private struct Face
    {
        public Vector3 Center, Normal, AxisA, AxisB; // 로컬
        public float LengthA, LengthB;
        public bool Rotated;          // UV에서 A·B를 바꿔 눕힘 (긴 쪽을 가로로)
        public int X, Y;              // 배치된 텍셀 위치
        public float W => Rotated ? LengthB : LengthA;
        public float H => Rotated ? LengthA : LengthB;
    }

    /// <param name="skipFace">(월드 면 중심, 월드 면 방향) → true면 칠하지 않는 면 (예: 바깥 벽면)</param>
    public static void MakePaintable(GameObject block, int index, Func<Vector3, Vector3, bool> skipFace = null)
    {
        var size = block.transform.localScale;
        var faces = BuildFaces(block.transform, size, skipFace);
        if (faces.Count == 0)
        {
            return;
        }

        var density = TexelsPerMeter;
        int width, height;
        while (!Pack(faces, density, out width, out height))
        {
            density *= 0.85f;
        }

        var mesh = BuildMesh(faces, density, width, height, block.name);
        BuildCells(faces, out var cellPositions, out var cellNormals);

        Directory.CreateDirectory(MeshFolder);
        var path = $"{MeshFolder}/{index:D2}_{block.name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        block.transform.localScale = Vector3.one;
        block.GetComponent<MeshFilter>().sharedMesh = mesh;
        if (block.TryGetComponent<BoxCollider>(out var box))
        {
            box.size = size;
            box.center = Vector3.zero;
        }

        GameObjectUtility.SetStaticEditorFlags(block, 0);
        var surface = block.AddComponent<PaintableSurface>();
        surface.Configure(index, width, height, cellPositions, cellNormals);
    }

    /// <summary>
    /// 에셋 모델 모양 그대로 칠하는 면: sources(보이는 모델들)의 메시를 holder 기준 한 메시로 합치고, 겹치지 않는 UV를 새로 펼쳐
    /// holder에 붙인다 (바탕은 baseMaterial — 보통 아무것도 그리지 않는 머티리얼, 모양은 원래 모델이 그린다).
    /// 공 판정·칠하기가 모델 모양을 따르도록 같은 메시로 MeshCollider. 칸은 삼각형 표면에서 25 cm 간격만큼 뽑는다 (밑을 보는 면 제외).
    /// </summary>
    public static void MakePaintableModel(GameObject holder, IList<MeshFilter> sources, int index, Material baseMaterial)
    {
        var toLocal = holder.transform.worldToLocalMatrix;
        var combine = new CombineInstance[sources.Count];
        for (var i = 0; i < sources.Count; i++)
        {
            combine[i] = new CombineInstance { mesh = sources[i].sharedMesh, transform = toLocal * sources[i].transform.localToWorldMatrix };
        }

        var mesh = new Mesh { name = $"Paint_{holder.name}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(combine, true, true);
        mesh.uv2 = null;
        mesh.colors = null;

        var vertices = mesh.vertices;
        var triangles = mesh.triangles;
        var area = 0f;
        for (var t = 0; t < triangles.Length; t += 3)
        {
            area += Vector3.Cross(vertices[triangles[t + 1]] - vertices[triangles[t]], vertices[triangles[t + 2]] - vertices[triangles[t]]).magnitude * 0.5f;
        }

        // 펼친 조각 사이 여백 때문에 넓이보다 넉넉하게 (정사각 레이어)
        var layerSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(Mathf.Sqrt(area) * TexelsPerMeter * 1.4f)), 64, 512);
        UnwrapParam.SetDefaults(out var unwrap);
        unwrap.packMargin = Padding * 2f / layerSize;
        Unwrapping.GenerateSecondaryUVSet(mesh, unwrap);
        mesh.uv = mesh.uv2; // 물감 도장·덧그리기 셰이더는 UV0을 쓴다
        mesh.uv2 = null;
        mesh.RecalculateBounds();

        Directory.CreateDirectory(MeshFolder);
        var path = $"{MeshFolder}/{index:D2}_{holder.name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        holder.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = holder.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = baseMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        holder.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(holder, 0);

        // 칸: 삼각형마다 넓이 / 칸 넓이만큼 (소수 부분은 확률로) 무작위 점, 시드 고정이라 다시 만들어도 같다
        vertices = mesh.vertices;
        triangles = mesh.triangles;
        var random = new System.Random(index);
        var cellArea = CellSize * CellSize;
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        for (var t = 0; t < triangles.Length; t += 3)
        {
            var a = vertices[triangles[t]];
            var b = vertices[triangles[t + 1]];
            var c = vertices[triangles[t + 2]];
            var cross = Vector3.Cross(b - a, c - a);
            var normal = cross.normalized;
            if (normal.y < -0.5f)
            {
                continue;
            }

            var expected = cross.magnitude * 0.5f / cellArea;
            var count = Mathf.FloorToInt(expected) + (random.NextDouble() < expected - Mathf.Floor(expected) ? 1 : 0);
            for (var i = 0; i < count; i++)
            {
                var u = (float)random.NextDouble();
                var v = (float)random.NextDouble();
                if (u + v > 1f)
                {
                    u = 1f - u;
                    v = 1f - v;
                }

                positions.Add(a + (b - a) * u + (c - a) * v);
                normals.Add(normal);
            }
        }

        holder.AddComponent<PaintableSurface>().Configure(index, layerSize, layerSize, positions.ToArray(), normals.ToArray());
    }

    private static List<Face> BuildFaces(Transform transform, Vector3 size, Func<Vector3, Vector3, bool> skipFace)
    {
        var half = size / 2f;
        var candidates = new[]
        {
            (n: Vector3.right, a: Vector3.forward, b: Vector3.up, la: size.z, lb: size.y, d: half.x),
            (n: Vector3.left, a: Vector3.forward, b: Vector3.up, la: size.z, lb: size.y, d: half.x),
            (n: Vector3.up, a: Vector3.right, b: Vector3.forward, la: size.x, lb: size.z, d: half.y),
            (n: Vector3.forward, a: Vector3.right, b: Vector3.up, la: size.x, lb: size.y, d: half.z),
            (n: Vector3.back, a: Vector3.right, b: Vector3.up, la: size.x, lb: size.y, d: half.z),
            // 밑면(down)은 땅에 닿거나 보이지 않으므로 뺀다
        };

        var faces = new List<Face>();
        foreach (var c in candidates)
        {
            var center = c.n * c.d;
            if (skipFace != null && skipFace(transform.TransformPoint(center), transform.TransformDirection(c.n)))
            {
                continue;
            }

            faces.Add(new Face { Center = center, Normal = c.n, AxisA = c.a, AxisB = c.b, LengthA = c.la, LengthB = c.lb, Rotated = c.lb > c.la });
        }

        return faces;
    }

    // 선반(shelf) 배치: 긴 쪽을 가로로 눕히고 높이 순으로 왼쪽→오른쪽, 넘치면 다음 줄. 성공하면 레이어 크기를 돌려준다.
    private static bool Pack(List<Face> faces, float density, out int width, out int height)
    {
        var longest = 0f;
        foreach (var f in faces)
        {
            longest = Mathf.Max(longest, f.W);
        }

        width = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(longest * density) + Padding * 2), 32, MaxLayerSize);
        height = 0;
        if (longest * density + Padding * 2 > MaxLayerSize)
        {
            return false;
        }

        var order = new List<int>();
        for (var i = 0; i < faces.Count; i++)
        {
            order.Add(i);
        }

        order.Sort((a, b) => faces[b].H.CompareTo(faces[a].H));
        int x = Padding, y = Padding, shelf = 0;
        foreach (var i in order)
        {
            var f = faces[i];
            var w = Mathf.CeilToInt(f.W * density);
            var h = Mathf.CeilToInt(f.H * density);
            if (x + w + Padding > width)
            {
                x = Padding;
                y += shelf + Padding;
                shelf = 0;
            }

            f.X = x;
            f.Y = y;
            faces[i] = f;
            x += w + Padding;
            shelf = Mathf.Max(shelf, h);
        }

        var used = y + shelf + Padding;
        if (used > MaxLayerSize)
        {
            return false;
        }

        height = Mathf.Clamp(Mathf.NextPowerOfTwo(used), 32, MaxLayerSize);
        return true;
    }

    private static Mesh BuildMesh(List<Face> faces, float density, int width, int height, string name)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        foreach (var f in faces)
        {
            var start = vertices.Count;
            for (var j = 0; j < 2; j++)
            for (var i = 0; i < 2; i++)
            {
                vertices.Add(f.Center + f.AxisA * ((i - 0.5f) * f.LengthA) + f.AxisB * ((j - 0.5f) * f.LengthB));
                normals.Add(f.Normal);
                var ua = i * f.LengthA * density;
                var ub = j * f.LengthB * density;
                var texel = f.Rotated ? new Vector2(f.X + ub, f.Y + ua) : new Vector2(f.X + ua, f.Y + ub);
                uvs.Add(new Vector2(texel.x / width, texel.y / height));
            }

            // 바깥에서 볼 때 앞면이 되도록 감는 방향을 맞춘다 (Unity 앞면 법선 = Cross(p1-p0, p2-p0))
            int a = start, b = start + 1, c = start + 3, d = start + 2;
            if (Vector3.Dot(Vector3.Cross(vertices[c] - vertices[a], vertices[b] - vertices[a]), f.Normal) > 0f)
            {
                triangles.AddRange(new[] { a, c, b, a, d, c });
            }
            else
            {
                triangles.AddRange(new[] { a, b, c, a, c, d });
            }
        }

        var mesh = new Mesh { name = $"Paintable_{name}" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static void BuildCells(List<Face> faces, out Vector3[] positions, out Vector3[] normals)
    {
        var p = new List<Vector3>();
        var n = new List<Vector3>();
        foreach (var f in faces)
        {
            var countA = Mathf.Max(1, Mathf.RoundToInt(f.LengthA / CellSize));
            var countB = Mathf.Max(1, Mathf.RoundToInt(f.LengthB / CellSize));
            for (var i = 0; i < countA; i++)
            for (var j = 0; j < countB; j++)
            {
                p.Add(f.Center + f.AxisA * (((i + 0.5f) / countA - 0.5f) * f.LengthA) + f.AxisB * (((j + 0.5f) / countB - 0.5f) * f.LengthB));
                n.Add(f.Normal);
            }
        }

        positions = p.ToArray();
        normals = n.ToArray();
    }
}
