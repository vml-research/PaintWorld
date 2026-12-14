using System.Collections.Generic;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 아바타에 묻은 물감 (텍스처 페인팅). 아바타 루트에 붙고, 처음 맞을 때 만들어진다.
    /// - 물감 레이어: 투명 RenderTexture 한 장 (캐릭터와 같은 UV). 맞을 때마다 PaintStamper로 한 방울씩 쌓는다.
    /// - 표시: 몸 SkinnedMeshRenderer에 두 번째 머티리얼(PaintLayerOverlay)을 붙여 캐릭터 텍스처 위에 덧그린다.
    ///   캐릭터 텍스처·머티리얼(CharacterAppearance 소유)은 건드리지 않으므로 캐릭터가 바뀌어도 물감은 남는다.
    /// - 사라짐: 칠한 텍셀마다 시각을 함께 기록(시각 레이어)하고, 덧그리기 셰이더가 8~10초 사이에 흐리게 지운다 (매 프레임 다시 그리지 않음).
    /// 아바타가 사라지면 RenderTexture와 머티리얼을 정리한다.
    /// </summary>
    public class AvatarPaint : MonoBehaviour
    {
        private const int LayerSize = 512;
        private const float CheckInterval = 0.5f;

        private readonly List<SkinnedMeshRenderer> _renderers = new List<SkinnedMeshRenderer>();
        private readonly List<Mesh> _baked = new List<Mesh>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private RenderTexture _layer;
        private RenderTexture _timeLayer;
        private Material _overlay;
        private Material _stamp;
        private float _nextCheck;

        public static AvatarPaint GetOrAdd(Transform avatarRoot, Material overlayTemplate, Material stamp)
        {
            if (avatarRoot.TryGetComponent<AvatarPaint>(out var existing))
            {
                return existing;
            }

            var paint = avatarRoot.gameObject.AddComponent<AvatarPaint>();
            paint.Init(overlayTemplate, stamp);
            return paint;
        }

        private void Init(Material overlayTemplate, Material stamp)
        {
            _stamp = stamp;
            // 캐릭터 몸만 (장식은 MeshRenderer라 제외)
            GetComponentsInChildren(true, _renderers);
            _layer = PaintStamper.CreateLayer(LayerSize, LayerSize, $"AvatarPaint_{name}");
            _timeLayer = PaintStamper.CreateTimeLayer(LayerSize, LayerSize, $"AvatarPaintTime_{name}");
            _overlay = PaintOverlay.Create(overlayTemplate, _layer, name);
            PaintOverlay.EnableFade(_overlay, _timeLayer);
            foreach (var _ in _renderers)
            {
                _baked.Add(new Mesh { name = "AvatarPaintBake" });
            }

            EnsureOverlay();
        }

        /// <summary>모든 아바타 몸 물감을 지운다 (물감 초기화·라운드 시작).</summary>
        public static void ClearAll()
        {
            foreach (var paint in FindObjectsByType<AvatarPaint>(FindObjectsSortMode.None))
            {
                if (paint._layer != null) PaintStamper.Clear(paint._layer);
            }
        }

        /// <summary>맞은 지점(월드)에 물감 한 방울. normal = 맞은 면 바깥 방향, radius = 반지름(m).</summary>
        public void Stamp(Vector3 point, Vector3 normal, Color color, float radius)
        {
            if (_layer == null || _stamp == null)
            {
                return;
            }

            EnsureOverlay();

            // 지금 자세 그대로 구워서 텍셀마다 실제 3D 위치를 안다 (BakeMesh(true) + localToWorld = 월드 좌표)
            for (var i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] != null && _renderers[i].sharedMesh != null)
                {
                    _renderers[i].BakeMesh(_baked[i], true);
                }
            }

            // 몸 판정(캡슐)은 실제 몸 표면과 조금 다르다 → 맞은 방향 선에 가장 가까운 몸 표면 점으로 옮긴다
            point = SnapToSurface(point, normal);
            var seed = Random.Range(0f, 100f);
            for (var i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] != null && _renderers[i].sharedMesh != null)
                {
                    PaintStamper.Stamp(_layer, _baked[i], _renderers[i].transform.localToWorldMatrix, _stamp, point, normal, color, radius, seed, _timeLayer);
                }
            }
        }

        // point에서 몸 안쪽(-normal)으로 쏜 선에 가장 가까운 정점. 선 뒤쪽(바깥)에 있는 정점은 건너뛴다.
        private Vector3 SnapToSurface(Vector3 point, Vector3 normal)
        {
            var inward = -normal;
            var best = point;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] == null)
                {
                    continue;
                }

                var toWorld = _renderers[i].transform.localToWorldMatrix;
                _baked[i].GetVertices(_vertices);
                foreach (var local in _vertices)
                {
                    var offset = toWorld.MultiplyPoint3x4(local) - point;
                    var along = Vector3.Dot(offset, inward);
                    if (along < -0.05f)
                    {
                        continue;
                    }

                    var distance = (offset - inward * along).sqrMagnitude + along * along * 0.05f; // 같은 선이면 바깥쪽 면 우선
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = point + offset;
                    }
                }
            }

            return best;
        }

        // 캐릭터를 바꾸면 CharacterAppearance가 첫 번째 머티리얼만 바꾸므로 보통 그대로 남지만, 혹시 빠졌으면 다시 붙인다.
        private void LateUpdate()
        {
            if (Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + CheckInterval;
                EnsureOverlay();
            }
        }

        private void EnsureOverlay()
        {
            foreach (var smr in _renderers)
            {
                PaintOverlay.Attach(smr, _overlay);
            }
        }

        private void OnDestroy()
        {
            foreach (var smr in _renderers)
            {
                PaintOverlay.Detach(smr, _overlay);
            }

            PaintOverlay.Release(_layer, _overlay);
            if (_timeLayer != null)
            {
                _timeLayer.Release();
                Destroy(_timeLayer);
            }
            foreach (var mesh in _baked)
            {
                if (mesh != null)
                {
                    Destroy(mesh);
                }
            }
        }
    }
}
