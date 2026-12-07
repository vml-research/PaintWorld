using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감을 칠할 수 있는 아레나 물체 (바닥·벽·엄폐물…). 월드 빌더가 만들어 둔다:
    ///   - 메시: 실제 크기(m) 상자, 면마다 겹치지 않는 UV (물감 레이어 한 장에 모든 면이 들어감)
    ///   - 칸: 면마다 25 cm 간격 점(로컬 위치·면 방향) — 서버가 "누가 몇 칸 칠했나"를 세는 데 쓴다 (TurfManager)
    /// 화면이 있는 기기는 물감 레이어(RenderTexture)를 만들어 두 번째 머티리얼로 덧그린다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PaintableSurface : MonoBehaviour
    {
        [SerializeField] private int _index;
        [SerializeField] private int _layerWidth = 256;
        [SerializeField] private int _layerHeight = 256;
        [SerializeField] private Vector3[] _cellPositions = System.Array.Empty<Vector3>();
        [SerializeField] private Vector3[] _cellNormals = System.Array.Empty<Vector3>();

        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private RenderTexture _layer;
        private Material _overlay;

        /// <summary>씬 안에서 고정된 순서 (서버·클라이언트가 같은 칸 번호를 쓰도록)</summary>
        public int Index => _index;
        public int CellCount => _cellPositions.Length;
        public Bounds WorldBounds => _renderer != null ? _renderer.bounds : new Bounds(transform.position, Vector3.zero);

        public Vector3 CellWorldPosition(int i) => transform.TransformPoint(_cellPositions[i]);
        public Vector3 CellWorldNormal(int i) => transform.TransformDirection(_cellNormals[i]);

#if UNITY_EDITOR
        public void Configure(int index, int layerWidth, int layerHeight, Vector3[] cellPositions, Vector3[] cellNormals)
        {
            _index = index;
            _layerWidth = layerWidth;
            _layerHeight = layerHeight;
            _cellPositions = cellPositions;
            _cellNormals = cellNormals;
        }
#endif

        private void Awake()
        {
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
        }

        /// <summary>화면이 있는 기기에서만: 물감 레이어를 만들고 덧그리기 머티리얼을 붙인다.</summary>
        public void InitVisual(Material overlayTemplate)
        {
            if (_layer != null || overlayTemplate == null)
            {
                return;
            }

            _layer = PaintStamper.CreateLayer(_layerWidth, _layerHeight, $"SurfacePaint_{name}");
            _overlay = PaintOverlay.Create(overlayTemplate, _layer, name);
            PaintOverlay.EnableRipples(_overlay);
            PaintOverlay.Attach(_renderer, _overlay);
        }

        public void Stamp(Material stamp, Vector3 point, Vector3 normal, Color color, float radius, float seed)
        {
            if (_layer != null)
            {
                PaintStamper.Stamp(_layer, _filter.sharedMesh, transform.localToWorldMatrix, stamp, point, normal, color, radius, seed);
            }
        }

        public void ClearPaint()
        {
            if (_layer != null)
            {
                PaintStamper.Clear(_layer);
            }
        }

        private void OnDestroy()
        {
            PaintOverlay.Detach(_renderer, _overlay);
            PaintOverlay.Release(_layer, _overlay);
        }
    }
}
