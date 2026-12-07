using System.Collections;
using System.Collections.Generic;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.XR;

namespace JobExperienceWorld.Title
{
    /// <summary>
    /// 타이틀 무대 연출과 시점: 머리를 원점 위 눈높이에 맞추고(시작·B 버튼), 헤드셋이 없으면 마우스로 UI를 누르게 하고,
    /// 뒷벽·바닥에 물감 자국을 계속 찍고, 미리보기 받침대를 돌린다. 화면 페이드도 여기서 한다.
    /// </summary>
    public class TitleStage : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int BirthTimeId = Shader.PropertyToID("_BirthTime");
        private static readonly int DirId = Shader.PropertyToID("_Dir");
        private static readonly int StretchId = Shader.PropertyToID("_Stretch");
        private static readonly int DownId = Shader.PropertyToID("_Down");

        [SerializeField] private OVRCameraRig _rig;
        [SerializeField] private float _eyeHeight = 1.3f;

        [Header("물감 연출")]
        [Tooltip("JobExperience/PaintSplatLiquid 머티리얼 (아레나와 같은 Paint_SplatLiquid)")]
        [SerializeField] private Material _splatMaterial;
        [Tooltip("자국을 찍을 면. 각 Transform의 -forward 쪽이 보는 사람 쪽, localScale x·y가 찍을 범위(m)")]
        [SerializeField] private Transform[] _splatAreas = new Transform[0];
        [SerializeField] private int _maxSplats = 40;
        [Tooltip("자동 자국 간격(초). 0.5~0.8초는 메뉴를 보는 동안 거슬렸다 (2026-11-15 사용자 피드백)")]
        [SerializeField] private Vector2 _splatInterval = new Vector2(3f, 5f);
        [SerializeField] private Vector2 _splatSize = new Vector2(0.8f, 1.6f);
        [Tooltip("시작할 때 소리 없이 미리 찍어 두는 자국 수")]
        [SerializeField] private int _initialSplats = 8;

        [Header("미리보기")]
        [SerializeField] private Transform _turntable;
        [SerializeField] private float _turnSpeed = 20f;

        [Header("페이드")]
        [Tooltip("눈앞을 가리는 검은 판 (URP Unlit 투명, 처음엔 꺼 둠)")]
        [SerializeField] private Renderer _fadeQuad;

        private readonly Queue<GameObject> _splats = new Queue<GameObject>();
        private MaterialPropertyBlock _properties;
        private Mesh _quadMesh;
        private float _nextSplat;
        private int _splatOrder;
        private bool _desktop;
        private Material _fadeMaterial;

        public bool IsDesktop => _desktop;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (_fadeQuad != null)
            {
                _fadeQuad.gameObject.SetActive(false);
            }

            if (GetComponent<PaintSfx>() == null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                gameObject.AddComponent<PaintSfx>();
            }
        }

        private void Start()
        {
            // 자동 자국은 드물게 찍히므로 처음부터 무대가 비어 보이지 않게 몇 개를 소리 없이 찍어 둔다.
            for (var i = 0; i < _initialSplats; i++)
            {
                AddRandomSplat(0f);
            }

            _nextSplat = Time.time + Random.Range(_splatInterval.x, _splatInterval.y);
            _desktop = !XRSettings.isDeviceActive;
            if (_desktop)
            {
                SetupDesktop();
            }
            else
            {
                if (OVRManager.instance != null)
                {
                    OVRManager.instance.trackingOriginType = OVRManager.TrackingOrigin.EyeLevel;
                }

                StartCoroutine(Recenter());
            }
        }

        private void Update()
        {
            if (!_desktop && OVRInput.GetDown(ControlSettings.RecenterButton))
            {
                StartCoroutine(Recenter());
            }

            if (_turntable != null)
            {
                _turntable.Rotate(0f, _turnSpeed * Time.deltaTime, 0f, Space.World);
            }

            if (Time.time >= _nextSplat)
            {
                _nextSplat = Time.time + Random.Range(_splatInterval.x, _splatInterval.y);
                AddRandomSplat(0.2f);
            }
        }

        private void AddRandomSplat(float volume)
        {
            if (_splatAreas.Length == 0)
            {
                return;
            }

            var area = _splatAreas[Random.Range(0, _splatAreas.Length)];
            if (area != null)
            {
                var point = area.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0f));
                AddSplat(point, -area.forward, Random.Range(0, PaintPalette.Count), Random.Range(_splatSize.x, _splatSize.y), volume);
            }
        }

        /// <summary>캐릭터를 골랐을 때: 받침대 둘레 바닥에 그 자리에서 물감이 한꺼번에 터진다.</summary>
        public void Burst(Vector3 center, int count = 6)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = (i + Random.value * 0.6f) * Mathf.PI * 2f / count;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(0.7f, 1.3f);
                AddSplat(new Vector3(center.x, 0f, center.z) + offset, Vector3.up, Random.Range(0, PaintPalette.Count), Random.Range(0.7f, 1.2f), i == 0 ? 0.6f : 0f);
            }
        }

        /// <summary>화면을 검게 덮는다 (World로 넘어가기 전). VR·데스크톱 모두 눈앞 판으로 처리한다.</summary>
        public IEnumerator FadeOut(float seconds)
        {
            if (_fadeQuad == null)
            {
                yield break;
            }

            _fadeQuad.gameObject.SetActive(true);
            _fadeMaterial = _fadeQuad.material; // 인스턴스 (OnDestroy에서 정리)
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(_fadeMaterial, t / seconds);
                yield return null;
            }

            SetAlpha(_fadeMaterial, 1f);
        }

        private void OnDestroy()
        {
            if (_fadeMaterial != null)
            {
                Destroy(_fadeMaterial);
            }
        }

        private static void SetAlpha(Material material, float alpha)
        {
            var color = material.GetColor(BaseColorId);
            color.a = alpha;
            material.SetColor(BaseColorId, color);
        }

        private void AddSplat(Vector3 point, Vector3 normal, int colorIndex, float size, float volume)
        {
            if (_splatMaterial == null)
            {
                return;
            }

            GameObject splat;
            if (_splats.Count >= _maxSplats)
            {
                splat = _splats.Dequeue(); // 가장 오래된 자국을 다시 쓴다
            }
            else
            {
                splat = new GameObject("TitleSplat");
                splat.transform.SetParent(transform, false);
                splat.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
                var renderer = splat.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _splatMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // 겹친 자국끼리 깜빡이지 않게 나중 자국을 아주 조금 더 띄운다
            _splatOrder = (_splatOrder + 1) % 40;
            splat.transform.SetPositionAndRotation(point + normal * (0.01f + _splatOrder * 0.0005f),
                Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            splat.transform.localScale = Vector3.one * size;

            var down = splat.transform.InverseTransformDirection(Vector3.ProjectOnPlane(Vector3.down, normal));
            _properties.SetColor(BaseColorId, PaintPalette.Colors[colorIndex]);
            _properties.SetFloat(SeedId, Random.Range(0f, 100f));
            _properties.SetFloat(BirthTimeId, Time.timeSinceLevelLoad); // 셰이더 _Time.y와 같은 시계
            _properties.SetVector(DirId, (Vector4)Random.insideUnitCircle.normalized);
            _properties.SetFloat(StretchId, Random.Range(1f, 1.4f));
            _properties.SetVector(DownId, new Vector4(down.x, down.y, 0f, 0f));
            splat.GetComponent<Renderer>().SetPropertyBlock(_properties);
            _splats.Enqueue(splat);

            if (volume > 0f)
            {
                PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, point, volume);
            }
        }

        // 머리를 리그 루트(원점) 바로 위 눈높이로 옮긴다 (PlayerLocomotion.RecenterAfterTracking과 같은 방식).
        private IEnumerator Recenter()
        {
            if (OVRManager.display != null)
            {
                OVRManager.display.RecenterPose();
            }

            for (var i = 0; i < 5; i++)
            {
                yield return null;
            }

            if (_rig == null)
            {
                yield break;
            }

            var root = _rig.transform;
            var head = root.InverseTransformPoint(_rig.centerEyeAnchor.position);
            _rig.trackingSpace.position += root.TransformVector(new Vector3(-head.x, _eyeHeight - head.y, -head.z));
        }

        // 헤드셋이 없으면(데스크톱·에디터) 카메라를 눈높이에 두고, 레이 대신 마우스로 월드 UI를 누른다.
        private void SetupDesktop()
        {
            if (_rig != null)
            {
                _rig.trackingSpace.localPosition = new Vector3(0f, _eyeHeight, 0f);
            }

            var eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem != null)
            {
                foreach (var module in eventSystem.GetComponents<BaseInputModule>())
                {
                    module.enabled = false;
                }

                if (!eventSystem.TryGetComponent<InputSystemUIInputModule>(out var mouseModule))
                {
                    mouseModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
                }

                mouseModule.enabled = true;
            }

            var camera = _rig != null ? _rig.centerEyeAnchor.GetComponent<Camera>() : Camera.main;
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.renderMode == RenderMode.WorldSpace)
                {
                    canvas.worldCamera = camera;
                }
            }
        }
    }
}
