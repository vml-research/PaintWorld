using UnityEngine;
using UnityEngine.Rendering;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 레이어(RenderTexture)에 한 방울 찍기 — 아바타(AvatarPaint)와 바닥·물체(PaintableSurface)가 함께 쓴다.
    /// 메시를 UV 좌표로 펼쳐 그리며 텍셀마다 실제 3D 위치로 칠할지 정한다 (셰이더 Hidden/JobExperience/PaintStamp).
    /// 가운데 한 번 + 상하좌우 1텍셀씩 밀어 네 번 더 그려 UV 조각 가장자리 바깥까지 번지게 한다
    /// → 텍스처를 읽을 때 가장자리에서 빈 칸이 섞여 생기던 흰 이음선이 사라진다.
    /// </summary>
    public static class PaintStamper
    {
        private static readonly int MeshToWorldId = Shader.PropertyToID("_MeshToWorld");
        private static readonly int HitPosId = Shader.PropertyToID("_HitPos");
        private static readonly int HitNormalId = Shader.PropertyToID("_HitNormal");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int TexelOffsetId = Shader.PropertyToID("_TexelOffset");
        private static readonly int StampTimeId = Shader.PropertyToID("_StampTime");
        private const int ColorPass = 0;
        private const int TimePass = 1;

        private static readonly Vector2[] Offsets = { Vector2.zero, Vector2.right, Vector2.left, Vector2.up, Vector2.down };
        private static CommandBuffer _commands;
        private static MaterialPropertyBlock _properties;

        public static RenderTexture CreateLayer(int width, int height, string name)
        {
            var layer = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
            };
            layer.Create();
            Clear(layer);
            return layer;
        }

        /// <summary>
        /// 텍셀마다 "칠한 시각"을 담는 레이어 (아바타 물감이 몇 초 뒤 사라지게). 기기가 RFloat를 못 그리면 null → 사라지지 않음.
        /// </summary>
        public static RenderTexture CreateTimeLayer(int width, int height, string name)
        {
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat))
            {
                Debug.LogWarning("[PaintStamper] RFloat 렌더 텍스처를 지원하지 않아 아바타 물감이 사라지지 않습니다.");
                return null;
            }

            var layer = new RenderTexture(width, height, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                useMipMap = false,
            };
            layer.Create();
            Clear(layer);
            return layer;
        }

        public static void Clear(RenderTexture layer)
        {
            Begin(layer);
            _commands.ClearRenderTarget(false, true, Color.clear);
            Graphics.ExecuteCommandBuffer(_commands);
        }

        /// <param name="seed">물감 모양 (같은 seed면 어느 기기에서나 같은 모양)</param>
        /// <param name="timeLayer">있으면 칠한 텍셀에 지금 시각(Time.timeSinceLevelLoad = 셰이더 _Time.y)도 기록</param>
        public static void Stamp(RenderTexture layer, Mesh mesh, Matrix4x4 meshToWorld, Material stamp,
            Vector3 point, Vector3 normal, Color color, float radius, float seed, RenderTexture timeLayer = null)
        {
            if (layer == null || mesh == null || stamp == null)
            {
                return;
            }

            if (!layer.IsCreated())
            {
                layer.Create(); // 기기가 RenderTexture 내용을 잃은 경우 (드묾)
            }

            Begin(layer);
            _properties ??= new MaterialPropertyBlock();
            _properties.Clear();
            _properties.SetMatrix(MeshToWorldId, meshToWorld);
            _properties.SetVector(HitPosId, new Vector4(point.x, point.y, point.z, radius));
            _properties.SetVector(HitNormalId, new Vector4(normal.x, normal.y, normal.z, seed));
            _properties.SetColor(ColorId, color);
            _properties.SetFloat(StampTimeId, Time.timeSinceLevelLoad);
            DrawDilated(mesh, stamp, ColorPass, layer);

            if (timeLayer != null)
            {
                if (!timeLayer.IsCreated())
                {
                    timeLayer.Create();
                }

                _commands.SetRenderTarget(timeLayer);
                DrawDilated(mesh, stamp, TimePass, timeLayer);
            }

            Graphics.ExecuteCommandBuffer(_commands);
        }

        private static void DrawDilated(Mesh mesh, Material stamp, int pass, RenderTexture target)
        {
            foreach (var offset in Offsets)
            {
                // 클립 공간은 -1~1 = 텍스처 크기이므로 1텍셀 = 2 / 크기
                _properties.SetVector(TexelOffsetId, new Vector4(offset.x * 2f / target.width, offset.y * 2f / target.height, 0f, 0f));
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    _commands.DrawMesh(mesh, Matrix4x4.identity, stamp, sub, pass, _properties);
                }
            }
        }

        private static void Begin(RenderTexture layer)
        {
            _commands ??= new CommandBuffer { name = "PaintStamp" };
            _commands.Clear();
            _commands.SetRenderTarget(layer);
        }
    }
}
