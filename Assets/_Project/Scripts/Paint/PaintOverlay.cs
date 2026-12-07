using System.Collections.Generic;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 레이어를 원래 머티리얼 위에 덧그리는 두 번째 머티리얼(JobExperience/PaintLayerOverlay) 붙이기·떼기.
    /// 메시의 마지막 서브메시를 한 번 더 그리므로 서브메시가 1개인 메시(캐릭터 몸, 칠할 수 있는 블록)에 쓴다.
    /// </summary>
    public static class PaintOverlay
    {
        private static readonly int PaintLayerId = Shader.PropertyToID("_PaintLayer");
        private static readonly int PaintTimeId = Shader.PropertyToID("_PaintTime");
        private static readonly int UseFadeId = Shader.PropertyToID("_UseFade");
        private static readonly int RipplesId = Shader.PropertyToID("_Ripples");

        public static Material Create(Material template, RenderTexture layer, string owner)
        {
            var overlay = new Material(template) { name = $"PaintOverlay_{owner}" };
            overlay.SetTexture(PaintLayerId, layer);
            return overlay;
        }

        /// <summary>칠한 지 몇 초 지나면 사라지게 (아바타 몸). timeLayer가 null이면 사라지지 않음.</summary>
        public static void EnableFade(Material overlay, RenderTexture timeLayer)
        {
            if (overlay == null || timeLayer == null)
            {
                return;
            }

            overlay.SetTexture(PaintTimeId, timeLayer);
            overlay.SetFloat(UseFadeId, 1f);
        }

        /// <summary>발 주변 물결 (바닥 등 위를 향한 면에서만 보임)</summary>
        public static void EnableRipples(Material overlay)
        {
            if (overlay != null)
            {
                overlay.SetFloat(RipplesId, 1f);
            }
        }

        public static void Attach(Renderer renderer, Material overlay)
        {
            if (renderer == null || overlay == null)
            {
                return;
            }

            var materials = renderer.sharedMaterials;
            if (System.Array.IndexOf(materials, overlay) >= 0)
            {
                return;
            }

            var extended = new Material[materials.Length + 1];
            materials.CopyTo(extended, 0);
            extended[materials.Length] = overlay;
            renderer.sharedMaterials = extended;
        }

        public static void Detach(Renderer renderer, Material overlay)
        {
            if (renderer == null || overlay == null)
            {
                return;
            }

            var materials = new List<Material>(renderer.sharedMaterials);
            if (materials.Remove(overlay))
            {
                renderer.sharedMaterials = materials.ToArray();
            }
        }

        public static void Release(RenderTexture layer, Material overlay)
        {
            if (layer != null)
            {
                layer.Release();
                Object.Destroy(layer);
            }

            if (overlay != null)
            {
                Object.Destroy(overlay);
            }
        }
    }
}
