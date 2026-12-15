using UnityEngine;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 버티기 발판 판 (지시서 052b, 레이스 방 북쪽). 이 오브젝트 위치 = 판 가운데(발판 윗면 y 0).
    /// 발판은 columns × columns 칸, RaceParty가 매 프레임 Apply(시드, 경과 초)로 모양을 정한다 — 네트워크 없이 시드 + 서버 시간으로 모든 기기가 같다.
    /// 둘레: 슬라임 구덩이(FallZone) → 건널 수 없는 폭 → 구경하는 둘레 길(떨어진 사람·유령이 서는 곳).
    /// </summary>
    public class RaceSurvivalPad : MonoBehaviour
    {
        private const float ShakeAmount = 0.05f, ShakeSpeed = 38f, ShakeDrop = 0.04f;

        [Tooltip("발판 (행 우선: index = row × columns + column)")]
        [SerializeField] private Transform[] _tiles = new Transform[0];
        [SerializeField] private int _columns = 6;
        [Tooltip("칸 간격 (m)")]
        [SerializeField] private float _tileSize = 2f;
        [Tooltip("구경 둘레 길 가운데까지 거리 (판 가운데 기준, m)")]
        [SerializeField] private float _ledgeDistance = 9.5f;

        private Vector3[] _base;
        private float[] _drops;
        private int _dropSeed = int.MinValue;
        private int[] _shownState;

        public int TileCount => _tiles.Length;
        /// <summary>발판 판 반 폭 (m).</summary>
        public float HalfSize => _columns * _tileSize / 2f;

        public void Configure(Transform[] tiles, int columns, float tileSize, float ledgeDistance)
        {
            _tiles = tiles;
            _columns = columns;
            _tileSize = tileSize;
            _ledgeDistance = ledgeDistance;
        }

        private void Awake() => CacheBase();

        private void CacheBase()
        {
            if (_base != null && _base.Length == _tiles.Length) return;
            _base = new Vector3[_tiles.Length];
            _shownState = new int[_tiles.Length];
            for (var i = 0; i < _tiles.Length; i++) _base[i] = _tiles[i] != null ? _tiles[i].localPosition : Vector3.zero;
        }

        /// <summary>elapsed &lt; 0 = 모두 단단함 (버티기 아닐 때). 그 밖에는 시드의 떨어지는 순서대로 흔들리고 사라진다.</summary>
        public void Apply(int seed, float elapsed)
        {
            CacheBase();
            if (elapsed >= 0f && (_drops == null || _dropSeed != seed || _drops.Length != _tiles.Length))
            {
                _drops = RacePartyRules.TileDropTimes(_tiles.Length, seed);
                _dropSeed = seed;
            }

            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = _tiles[i];
                if (tile == null) continue;
                var state = elapsed < 0f || _drops == null ? 0 : RacePartyRules.TileState(_drops[i], elapsed);
                if (state == 1)
                {
                    var phase = Time.time * ShakeSpeed + i;
                    tile.localPosition = _base[i] + new Vector3(Mathf.Sin(phase) * ShakeAmount, -ShakeDrop, Mathf.Cos(phase * 1.3f) * ShakeAmount);
                }
                else if (_shownState[i] == 1)
                {
                    tile.localPosition = _base[i];
                }

                var active = state != 2;
                if (tile.gameObject.activeSelf != active) tile.gameObject.SetActive(active);
                _shownState[i] = state;
            }
        }

        /// <summary>발 위치가 발판 판 위(떨어지지 않음)인가: 판 사각형 안 + 윗면에서 크게 내려가지 않음.</summary>
        public bool OnPad(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            var half = HalfSize + 0.3f;
            return Mathf.Abs(local.x) <= half && Mathf.Abs(local.z) <= half && local.y > -0.5f;
        }

        /// <summary>참가자 slot번의 시작 자리 (월드). 바둑판 한 칸씩 건너 고르게 퍼진 뒤 나머지 칸.</summary>
        public Pose SpawnPose(int slot)
        {
            var count = _columns * _columns;
            var index = SpreadIndex(Mathf.Abs(slot) % Mathf.Max(1, count), _columns);
            var row = index / _columns;
            var column = index % _columns;
            var local = new Vector3((column - (_columns - 1) / 2f) * _tileSize, 0.05f, (row - (_columns - 1) / 2f) * _tileSize);
            var world = transform.TransformPoint(local);
            // 판 가운데를 보게
            var look = transform.position - world;
            look.y = 0f;
            var rotation = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : transform.rotation;
            return new Pose(world, rotation);
        }

        /// <summary>바둑판 순서: (행 + 열)이 짝수인 칸 먼저, 그다음 홀수 칸 (옆 사람과 한 칸씩 떨어져 시작).</summary>
        public static int SpreadIndex(int slot, int columns)
        {
            var even = (columns * columns + 1) / 2;
            var parity = slot < even ? 0 : 1;
            var k = parity == 0 ? slot : slot - even;
            for (var i = 0; i < columns * columns; i++)
            {
                if ((i / columns + i % columns) % 2 != parity) continue;
                if (k-- == 0) return i;
            }

            return 0;
        }

        /// <summary>구경 둘레 길 자리 (남쪽 = 코스 쪽 변에 7칸 × 2줄, 판 가운데를 봄).</summary>
        public Pose LedgePose(int slot)
        {
            slot = Mathf.Abs(slot) % 14;
            var local = new Vector3((slot % 7 - 3) * 1.1f, 0.05f, -_ledgeDistance + (slot / 7 - 0.5f) * 0.6f);
            var world = transform.TransformPoint(local);
            return new Pose(world, transform.rotation); // +z = 판 쪽
        }
    }
}
