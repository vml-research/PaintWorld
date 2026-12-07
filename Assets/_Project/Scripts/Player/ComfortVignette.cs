using UnityEngine;

namespace JobExperienceWorld.Player
{
    /// <summary>
    /// 멀미 방지 비네트: 눈 앞에 붙은 작은 구(안쪽 면)로 시야 가장자리를 어둡게 한다.
    /// 이동·회전·공중에 있을 때만 켜지고, 가만히 있으면 사라진다. 셰이더: JobExperience/ComfortVignette
    /// </summary>
    public class ComfortVignette : MonoBehaviour
    {
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private const float FadeSpeed = 4f;
        private const float FlashDuration = 0.25f;

        private Material _material;
        private Renderer _renderer;
        private float _current;
        private float _flashUntil;
        private float _flashLevel;

        /// <summary>목표 세기 (0~1). 부드럽게 따라간다.</summary>
        public float Target { get; set; }

        public static ComfortVignette Create(Transform eye, Material sharedMaterial)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "ComfortVignette";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(eye, false);
            go.transform.localScale = Vector3.one * 0.4f;

            var vignette = go.AddComponent<ComfortVignette>();
            vignette._renderer = go.GetComponent<Renderer>();
            vignette._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vignette._renderer.receiveShadows = false;
            vignette._material = new Material(sharedMaterial);
            vignette._renderer.sharedMaterial = vignette._material;
            vignette._renderer.enabled = false;
            return vignette;
        }

        /// <summary>스냅 회전처럼 순간적인 움직임에 잠깐 어둡게.</summary>
        public void Flash(float level)
        {
            _flashLevel = level;
            _flashUntil = Time.time + FlashDuration;
        }

        private void LateUpdate()
        {
            var target = Time.time < _flashUntil ? Mathf.Max(Target, _flashLevel) : Target;
            _current = Mathf.MoveTowards(_current, target, FadeSpeed * Time.deltaTime);
            _renderer.enabled = _current > 0.01f;
            _material.SetFloat(IntensityId, _current);
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }
    }
}
