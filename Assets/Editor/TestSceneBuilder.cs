using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 에디터 빌더(WorldBuilder·CharacterSetupBuilder)가 함께 쓰는 단색 머티리얼 도우미.
/// 예전 "Create Test Scene" 메뉴는 지웠다 — TestScene.unity는 World 씬의 원본으로 그대로 둔다.
/// </summary>
public static class TestSceneBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials";

    internal static Material GetOrCreateMaterial(string name, Color color)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        Directory.CreateDirectory(MaterialFolder);
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
