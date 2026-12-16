using System.Collections;
using JobExperienceWorld.Player;
using JobExperienceWorld.Race;
using JobExperienceWorld.Server;
using JobExperienceWorld.World;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 이 기기 쪽 (지시서 025, 054a). 휴게실 가운데를 밟으면 저장 → 잡히면 그곳(없으면 입구 칸)으로 돌아간다.
    /// 탈출은 서버(MazeRun)가 정하고 EscapedRpc로 알려 준다: 팀 시간(판 시작 → 문 열림)을 미로 기록판에 낸다.
    /// </summary>
    public class MazeExit : MonoBehaviour
    {
        private const float ResultSeconds = 5f;
        private const float CaughtFadeSeconds = 0.25f, DrainSeconds = 0.6f;
        // 비네트 셰이더의 맑은 반경 = lerp(1.4, 0.95, 세기) 라디안. 멀미 방지는 0~1만 쓰고, 잡힘은 2.2까지 올려 가운데 약 23°만 남긴다.
        private const float DrainPeak = 2.2f;
        private static readonly Color CaughtColor = new Color(0.42f, 0.42f, 0.44f);
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Tooltip("잡힘 연출: 시야 가장자리부터 회색 (Comfort_Vignette 재질을 복사해 회색으로)")]
        [SerializeField] private Material _vignette;
        private Renderer _drain;
        private Material _drainMaterial;

        private static MazeExit _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private bool _caughtBusy;
        private int _refuge = MazeGrid.Entrance;
        private int _seed;
        private int _lastSafe = -1;

        public static void ReturnFromTrap(MazeGrid grid, MazeGrid.Trap trap)
        {
            var player = PlayerLocomotion.Local;
            var zones = WorldZones.Instance;
            if (_instance == null || player == null || _instance._caughtBusy || grid != MazeGrid.Current ||
                zones == null || zones.CurrentKind != ZoneKind.Maze || zones.FadeVisible) return;
            var side = _instance._lastSafe;
            if (side != trap.Start && side != trap.End)
            {
                var pos = player.transform.position;
                side = (pos - MazeGrid.Center(trap.Start)).sqrMagnitude < (pos - MazeGrid.Center(trap.End)).sqrMagnitude
                    ? trap.Start : trap.End;
            }
            _instance.StartCoroutine(_instance.Retry(player, zones, grid, side));
        }

        private IEnumerator Retry(PlayerLocomotion player, WorldZones zones, MazeGrid grid, int side)
        {
            _caughtBusy = true;
            var fade = zones.FadeTo(1f, CaughtFadeSeconds);
            var version = zones.FadeVersion;
            yield return fade;
            if (zones != null && version == zones.FadeVersion)
            {
                if (grid == MazeGrid.Current && zones.CurrentKind == ZoneKind.Maze && player != null &&
                    MazeGrid.TryCell(player.transform.position, out _))
                    player.TeleportTo(MazeGrid.Center(side) + Vector3.up * 0.05f, player.transform.rotation);
                yield return zones.FadeTo(0f, CaughtFadeSeconds);
            }
            _caughtBusy = false;
        }

        private void Awake() => _instance = this;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_drainMaterial != null) Destroy(_drainMaterial);
            if (_drain != null) Destroy(_drain.gameObject);
        }

        // 눈 앞 작은 구 (멀미 방지 비네트와 같은 셰이더, 회색): 가장자리부터 색이 빠지는 느낌
        private Renderer Drain()
        {
            var eye = Camera.main != null ? Camera.main.transform : null;
            if (_vignette == null || eye == null) return null;
            if (_drain == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "MazeCaughtDrain";
                Destroy(go.GetComponent<Collider>());
                _drain = go.GetComponent<Renderer>();
                _drain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _drainMaterial = new Material(_vignette);
                _drainMaterial.SetColor(ColorId, CaughtColor);
                _drain.sharedMaterial = _drainMaterial;
            }

            if (_drain.transform.parent != eye)
            {
                _drain.transform.SetParent(eye, false);
                _drain.transform.localScale = Vector3.one * 0.38f;
            }

            return _drain;
        }

        private IEnumerator DrainTo(float from, float to, float seconds)
        {
            var drain = Drain();
            if (drain == null) yield break;
            drain.enabled = true;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                _drainMaterial.SetFloat(IntensityId, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }

            _drainMaterial.SetFloat(IntensityId, to);
            drain.enabled = to > 0.01f;
        }

        private void Update()
        {
            var player = PlayerLocomotion.Local;
            var zones = WorldZones.Instance;
            var grid = MazeGrid.Current;
            if (player == null || (zones != null && zones.CurrentKind != ZoneKind.Maze) || grid.Seed != _seed)
            {
                _refuge = MazeGrid.Entrance;
                _lastSafe = -1;
                _seed = grid.Seed;
                return;
            }

            if (!MazeGrid.TryCell(player.transform.position, out var current))
            {
                _lastSafe = -1;
                return;
            }
            if (!grid.IsTrap(current)) _lastSafe = current;
            if (grid.IsRefugeCenter(current) && _refuge != current)
            {
                _refuge = current;
                AnnouncementDisplay.Show("휴게실 저장! 잡혀도 여기서 계속해요", 2.5f);
            }
        }

        /// <summary>서버가 "탈출했다"고 알렸다 (teamSeconds = 판 시작 → 문 열림).</summary>
        public static void OnEscaped(float teamSeconds)
        {
            AnnouncementDisplay.Show($"탈출 성공! 팀 기록 {RaceRecords.Format(teamSeconds)}", ResultSeconds);
            var records = RaceRecords.For(ZoneKind.Maze);
            if (records != null && records.IsSpawned)
            {
                records.SubmitRpc(teamSeconds);
            }

            Debug.Log($"[MazeExit] 탈출 (팀 {teamSeconds:0.00}초)");
        }

        /// <summary>서버가 이 기기에 "잡혔다"고 알렸다.</summary>
        public static void OnCaught()
        {
            if (_instance != null && !_instance._caughtBusy && PlayerLocomotion.Local != null)
            {
                _instance.StartCoroutine(_instance.Caught(PlayerLocomotion.Local));
            }
        }

        private IEnumerator Caught(PlayerLocomotion player)
        {
            _caughtBusy = true;
            var grid = MazeGrid.Current;
            MazeAudio.Instance?.PlayCaught();
            // 무서움 상한 "중간" (지시서 054): 화면을 흔들거나 귀신이 눈앞을 덮지 않는다. 가장자리부터 회색 0.6초 → 짧은 페이드 → 휴게실.
            yield return DrainTo(0f, DrainPeak, DrainSeconds);
            var zones = WorldZones.Instance;
            if (zones != null)
            {
                zones.SetFadeColor(CaughtColor);
                yield return zones.FadeTo(1f, CaughtFadeSeconds);
            }

            if (player != null && grid == MazeGrid.Current && MazeGrid.TryCell(player.transform.position, out _))
            {
                var retry = _refuge == MazeGrid.Entrance;
                player.TeleportTo(MazeGrid.Center(_refuge) + Vector3.up * 0.05f, Quaternion.identity);
                AnnouncementDisplay.Show(retry ? "잡혔어요! 입구에서 다시" : "잡혔어요! 휴게실에서 계속해요", 2.5f);
            }
            if (zones != null)
            {
                zones.Refresh();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return zones.FadeTo(0f, CaughtFadeSeconds);
                zones.SetFadeColor(Color.black);
            }

            yield return DrainTo(DrainPeak, 0f, 0.5f);

            _caughtBusy = false;
        }

        private void OnDisable()
        {
            if (_caughtBusy && WorldZones.Instance != null)
            {
                WorldZones.Instance.SetFadeColor(Color.black);
                WorldZones.Instance.StartCoroutine(WorldZones.Instance.FadeTo(0f, CaughtFadeSeconds));
            }

            _caughtBusy = false;
            if (_drain != null) _drain.enabled = false;
        }
    }
}
