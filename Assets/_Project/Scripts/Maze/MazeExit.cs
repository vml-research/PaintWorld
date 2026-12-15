using System.Collections;
using JobExperienceWorld.Player;
using JobExperienceWorld.Race;
using JobExperienceWorld.Server;
using JobExperienceWorld.World;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 탈출 시간 (지시서 025, 이 기기만). 입구 홀에서 미로 칸에 들어서면 시작, 출구 방에 들어가면 멈추고
    /// 미로 기록판에 보낸다. 홀 중앙을 지나면 잡혀도 그곳에서 시간을 이어 간다.
    /// </summary>
    public class MazeExit : MonoBehaviour
    {
        private const float ResultSeconds = 4f;
        private const float CaughtFadeSeconds = 0.4f;
        private static readonly Color CaughtColor = new Color(0.55f, 0f, 0f);

        private static MazeExit _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private bool _running, _caughtBusy;
        private float _startTime;
        private int _refuge;

        private void Awake() => _instance = this;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            var player = PlayerLocomotion.Local;
            var zones = WorldZones.Instance;
            if (player == null || (zones != null && zones.CurrentKind != ZoneKind.Maze))
            {
                _running = false;
                _refuge = MazeGrid.Entrance;
                return;
            }

            var position = player.transform.position;
            if (!_running)
            {
                // 입구 홀에서 들어올 때만 시작 (출구 방에서 되돌아 들어와도 다시 재지 않음)
                if (MazeGrid.TryCell(position, out var cell) && cell == MazeGrid.Entrance)
                {
                    _running = true;
                    _refuge = MazeGrid.Entrance;
                    _startTime = Time.time;
                }

                return;
            }

            if (MazeGrid.TryCell(position, out var current) && MazeGrid.IsRefuge(current) && _refuge != current)
            {
                _refuge = current;
                AnnouncementDisplay.Show(current == MazeGrid.LanternHall
                    ? "등불 홀 저장! 여기서 친구를 기다려요" : "종탑 홀 저장! 여기서 친구를 기다려요", 2.5f);
            }
            if (MazeGrid.InExitRoom(position))
            {
                Finish();
            }
        }

        private void Finish()
        {
            _running = false;
            _refuge = MazeGrid.Entrance;
            var seconds = Time.time - _startTime;
            AnnouncementDisplay.Show($"탈출 성공! {RaceRecords.Format(seconds)}", ResultSeconds);
            var records = RaceRecords.For(ZoneKind.Maze);
            if (records != null && records.IsSpawned)
            {
                records.SubmitRpc(seconds);
            }

            Debug.Log($"[MazeExit] 탈출 {seconds:0.00}초");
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
            MazeAudio.Instance?.PlayCaught();
            var zones = WorldZones.Instance;
            if (zones != null)
            {
                zones.SetFadeColor(CaughtColor);
                yield return zones.FadeTo(1f, CaughtFadeSeconds);
            }

            if (player != null && MazeGrid.TryCell(player.transform.position, out _))
            {
                var retry = _refuge == MazeGrid.Entrance;
                player.TeleportTo(MazeGrid.Center(_refuge) + Vector3.up * 0.05f, Quaternion.identity);
                if (retry)
                {
                    _running = true;
                    _startTime = Time.time;
                }
                AnnouncementDisplay.Show(retry ? "잡혔어요! 입구에서 다시" : "잡혔어요! 홀에서 계속해요", 2.5f);
            }
            if (zones != null)
            {
                zones.Refresh();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return zones.FadeTo(0f, CaughtFadeSeconds);
                zones.SetFadeColor(Color.black);
            }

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
        }
    }
}
