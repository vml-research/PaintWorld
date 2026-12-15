using JobExperienceWorld.Player;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 어둠과 손전등 (지시서 025, 화면 있는 기기만). 내 구역이 미로이고 밝은 곳(입구 홀·출구 방) 밖이면
    /// 어두운 환경광·안개·하늘과 메인 방향광을 바꾸고 내 눈에 좁은 스포트라이트를 켠다.
    /// 어둠에서 나오면 처음 값으로 되돌린다 (꺼지거나 지워질 때도).
    /// 다른 사람 손전등은 보이지 않는다 (Quest 추가 광원 비용).
    /// </summary>
    public class ZoneAtmosphere : MonoBehaviour
    {
        private const float FogDensity = 0.15f;
        private const float SunIntensity = 0.012f;
        private static readonly Color FogColor = new Color(0.009f, 0.013f, 0.028f);
        private static readonly Color DarkAmbient = new Color(0.012f, 0.016f, 0.028f);

        [Tooltip("미로 구역 안에서도 밝은 곳 (월드 좌표: 입구 홀, 출구 방)")]
        [SerializeField] private Bounds[] _brightAreas = System.Array.Empty<Bounds>();
        [Tooltip("어둠 속 하늘 (노출 0 Procedural). 스카이박스를 null로 두면 URP가 하늘을 하얗게 그린다")]
        [SerializeField] private Material _darkSky;

        private bool _dark;
        private Light _flashlight, _sun;

        // 되돌릴 값
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor, _ambientLight, _ambientSky, _ambientEquator, _ambientGround;
        private float _fogDensity, _sunIntensity, _reflectionIntensity;
        private AmbientMode _ambientMode;
        private Material _skybox;

        /// <summary>지금 어둠이 켜져 있다 (디버그·확인용)</summary>
        public bool IsDark => _dark;

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                enabled = false;
            }
        }

        private void Update()
        {
            var zones = WorldZones.Instance;
            var player = PlayerLocomotion.Local;
            var position = player != null ? player.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            var dark = zones != null && zones.CurrentKind == ZoneKind.Maze && !InBright(position);
            if (dark != _dark)
            {
                if (dark) Darken();
                else Restore();
            }

            if (_dark) UpdateFlashlight();
        }

        private void OnDisable()
        {
            if (_dark) Restore();
        }

        private void OnDestroy()
        {
            if (_flashlight != null) Destroy(_flashlight.gameObject);
        }

        private bool InBright(Vector3 position)
        {
            foreach (var area in _brightAreas)
            {
                if (area.Contains(position)) return true;
            }

            return false;
        }

        private void Darken()
        {
            _dark = true;
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogDensity = RenderSettings.fogDensity;
            _reflectionIntensity = RenderSettings.reflectionIntensity;
            _ambientMode = RenderSettings.ambientMode;
            _ambientLight = RenderSettings.ambientLight;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            _skybox = RenderSettings.skybox;
            _sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            if (_sun != null) _sunIntensity = _sun.intensity;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.reflectionIntensity = _reflectionIntensity * 0.55f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = DarkAmbient;
            RenderSettings.skybox = _darkSky;
            if (_sun != null) _sun.intensity = SunIntensity;
            UpdateFlashlight();
            Debug.Log("[ZoneAtmosphere] 미로 어둠 켬");
        }

        private void Restore()
        {
            _dark = false;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogDensity = _fogDensity;
            RenderSettings.reflectionIntensity = _reflectionIntensity;
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientLight = _ambientLight;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            RenderSettings.skybox = _skybox;
            if (_sun != null) _sun.intensity = _sunIntensity;
            if (_flashlight != null) _flashlight.enabled = false;
            Debug.Log("[ZoneAtmosphere] 미로 어둠 끔 (조명 되돌림)");
        }

        private static Light FindSun()
        {
            Light best = null;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional && light.isActiveAndEnabled && (best == null || light.intensity > best.intensity))
                {
                    best = light;
                }
            }

            return best;
        }

        // 내 눈(VR 센터 아이 / 데스크톱 카메라 / 관제 카메라)에 붙인다
        private void UpdateFlashlight()
        {
            var camera = Camera.main;
            if (camera == null) return;
            if (_flashlight == null)
            {
                var go = new GameObject("Flashlight");
                _flashlight = go.AddComponent<Light>();
                _flashlight.type = LightType.Spot;
                _flashlight.range = 9f;
                _flashlight.spotAngle = 32f;
                _flashlight.innerSpotAngle = 18f;
                _flashlight.color = new Color(1f, 0.95f, 0.85f);
                _flashlight.shadows = LightShadows.None;
            }

            if (_flashlight.transform.parent != camera.transform)
            {
                _flashlight.transform.SetParent(camera.transform, false);
                _flashlight.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(15f, 0f, 0f));
            }

            // 먼 바닥은 읽히게 하고 바로 앞 벽은 하얗게 뜨지 않도록 거리에 맞춰 밝기를 제한한다.
            var beam = _flashlight.transform;
            var intensity = Physics.Raycast(beam.position, beam.forward, out var hit, 5f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? Mathf.Clamp(hit.distance * hit.distance * 2f, 0.15f, 50f) : 50f;
            _flashlight.intensity = _flashlight.enabled
                ? Mathf.Min(intensity, _flashlight.intensity + 95f * Time.deltaTime) : intensity;
            _flashlight.enabled = true;
        }
    }
}
