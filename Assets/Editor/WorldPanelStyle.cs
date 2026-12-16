using JobExperienceWorld.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 하나의 9-slice를 안내판·포털·선택 판에서 공유한다. 바깥과 안쪽에 얇은 턱을 두고 모서리는 황동 못으로 마감한다.
internal static class WorldPanelStyle
{
    private const string Path = "Assets/_Project/UI/WorldPanel.asset";

    public static void Paper(Image image)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Path);
        if (sprite == null)
        {
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
                { name = "WorldPanel", wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                int u = Mathf.Min(x, n - 1 - x), v = Mathf.Min(y, n - 1 - y);
                int d = Mathf.Min(u, v);
                float grain = Mathf.PerlinNoise((u < v ? x : y) * 0.47f, (u < v ? y : x) * 0.04f);
                Color color = d < 3 ? UiPalette.Ink : d < 6 ? UiPalette.WoodLight :
                    d < 21 ? Color.Lerp(UiPalette.Wood, UiPalette.WoodLight, grain) :
                    d < 24 ? UiPalette.Wood : d < 29 || d == 36 ? UiPalette.PaperShade : UiPalette.Paper;
                var pin = new Vector2(u - 13, v - 13).magnitude;
                if (pin < 6f) color = pin < 4 ? UiPalette.Warning : UiPalette.Wood;
                if (u + v < 9) color = Color.clear;
                texture.SetPixel(x, y, color);
            }
            texture.Apply(false, false);
            AssetDatabase.CreateAsset(texture, Path);
            sprite = Sprite.Create(texture, new Rect(0, 0, n, n), Vector2.one * 0.5f, 100, 0,
                SpriteMeshType.FullRect, Vector4.one * 40);
            sprite.name = "WorldPanel";
            AssetDatabase.AddObjectToAsset(sprite, texture);
            AssetDatabase.SaveAssets();
        }
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white; // 텍스처 원색
        var size = image.rectTransform.rect.size;
        image.pixelsPerUnitMultiplier = Mathf.Clamp(720f / Mathf.Min(size.x, size.y), 0.42f, 3);
        image.raycastTarget = false;
    }
}
