using System;
using System.Collections.Generic;
using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Race;
using JobExperienceWorld.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JobExperienceWorld.Server
{
    public enum SpectatorMode { Off, Arena, Plaza, Race, All }

    /// <summary>
    /// 자동 관전 (지시서 018, 서버 관제 앱에서만): 모드(경기장/광장/전체)에 맞는 플레이어를 8초씩 돌아가며 방송 카메라로 비춘다.
    /// 다음 사람 = 최근 5초 안에 볼거리(맞음·다운시킴·다운)가 있던 사람 → 경기장 안 사람 → 가장 오래 안 본 사람.
    /// 누가 다운시키면(지금 사람을 3초 넘게 봤을 때) 다운시킨 사람으로 끼어든다. 대상이 없으면 그 구역 전경을 돈다.
    /// 레이스 모드(지시서 052c): 레이스 방 사람만. 파티 라운드가 진행 중이면 선두와 "통과선 바로 밖" 사람을 번갈아 (RaceParty.ServerSpotlight).
    /// 키: O = 모드 순환, N = 다음 사람 (입력창에 글자를 치는 중이면 무시). 카메라를 직접 움직이면 꺼진다.
    /// </summary>
    public class SpectatorDirector : MonoBehaviour
    {
        public const float Dwell = 8f;
        private const float ActionWindow = 5f, CutInMinWatch = 3f, DownSwitchDelay = 2f, Poll = 0.25f;
        // 아레나 중심: 원래 자리 x −40 에서 ArenaShift만큼 옮긴 곳
        private static readonly Vector3 ArenaCenter = new Vector3(-40f, 0f, 0f) + WorldLayout.ArenaShift;
        // 레이스 방 코스 가운데 (방 x −16~92)
        private static readonly Vector3 RaceCenter = new Vector3(38f, 0f, 0f) + WorldLayout.RaceShift;

        private class Watch
        {
            public float LastAction = float.NegativeInfinity;
            public float LastWatched = float.NegativeInfinity;
            public int LastHp = PaintPlayerState.MaxHp;
        }

        private readonly Dictionary<ulong, Watch> _watch = new Dictionary<ulong, Watch>();
        private readonly List<NetworkPlayer> _pool = new List<NetworkPlayer>();
        private readonly List<NetworkPlayer> _players = new List<NetworkPlayer>();
        private ServerObserverCamera _camera;
        private float _shotStart, _shotEnd, _nextPoll, _downSwitchAt = -1f;
        private NetworkPlayer _current;
        private bool _raceLeaderNext = true;

        public SpectatorMode Mode { get; private set; } = SpectatorMode.Off;
        public NetworkPlayer Current => Mode != SpectatorMode.Off ? _current : null;
        /// <summary>지금 모드의 대상 수 (0이면 전경을 돈다).</summary>
        public int CandidateCount => _pool.Count;
        /// <summary>지금 사람을 볼 남은 시간 비율 (1 → 0).</summary>
        public float Remaining01 => Current == null ? 0f : Mathf.Clamp01((_shotEnd - Time.unscaledTime) / Mathf.Max(0.01f, _shotEnd - _shotStart));
        /// <summary>패널에서 글자를 입력 중이면 키를 무시한다 (ServerConsole이 넣음).</summary>
        public bool KeyboardBlocked { get; set; }

        public static SpectatorDirector Create(GameObject host, ServerObserverCamera camera)
        {
            var director = host.AddComponent<SpectatorDirector>();
            director._camera = camera;
            camera.ManualInput += () => director.SetMode(SpectatorMode.Off);
            return director;
        }

        private void OnEnable() => PaintPlayerState.Downed += OnDowned;

        private void OnDisable() => PaintPlayerState.Downed -= OnDowned;

        public static string ModeName(SpectatorMode mode) => mode switch
        {
            SpectatorMode.Arena => "경기장",
            SpectatorMode.Plaza => "광장",
            SpectatorMode.Race => "레이스",
            SpectatorMode.All => "전체",
            _ => "끔"
        };

        public void SetMode(SpectatorMode mode)
        {
            if (Mode == mode)
            {
                return;
            }

            Mode = mode;
            _current = null;
            _downSwitchAt = -1f;
            Debug.Log($"[SpectatorDirector] 자동 관전: {ModeName(mode)}");
            if (mode != SpectatorMode.Off)
            {
                RefreshPool();
                PickNext();
            }
        }

        public void CycleMode() => SetMode((SpectatorMode)(((int)Mode + 1) % Enum.GetValues(typeof(SpectatorMode)).Length));

        public void Next()
        {
            if (Mode != SpectatorMode.Off)
            {
                PickNext();
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && !KeyboardBlocked)
            {
                if (keyboard.oKey.wasPressedThisFrame) CycleMode();
                if (keyboard.nKey.wasPressedThisFrame) Next();
            }

            var now = Time.unscaledTime;
            if (now >= _nextPoll)
            {
                _nextPoll = now + Poll;
                RefreshPool();
                PollHp(now);
            }

            if (Mode == SpectatorMode.Off)
            {
                return;
            }

            var valid = _current != null && _current.IsSpawned && _current.Feet != null && _pool.Contains(_current);
            if (!valid)
            {
                PickNext(); // 끊겼거나 다른 구역으로 갔다
                return;
            }

            var paint = _current.GetComponent<PaintPlayerState>();
            if (paint != null && paint.IsDown && _downSwitchAt < 0f)
            {
                _downSwitchAt = now + DownSwitchDelay; // 관전석으로 순간이동하는 장면을 오래 비추지 않는다
            }

            if ((_downSwitchAt >= 0f && now >= _downSwitchAt) || now >= _shotEnd)
            {
                PickNext();
            }
        }

        private void RefreshPool()
        {
            _players.Clear();
            _pool.Clear();
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                return;
            }

            foreach (var client in manager.ConnectedClientsList)
            {
                var player = client.PlayerObject != null ? client.PlayerObject.GetComponent<NetworkPlayer>() : null;
                if (player == null || player.Feet == null)
                {
                    continue; // 입장 중
                }

                _players.Add(player);
                if (InMode(player))
                {
                    _pool.Add(player);
                }
            }
        }

        private bool InMode(NetworkPlayer player)
        {
            if (Mode == SpectatorMode.All)
            {
                return true;
            }

            // 미로는 "전체"에서만 비춘다
            var kind = WorldZones.Instance != null ? WorldZones.Instance.KindAt(player.Feet.position) : ZoneKind.Plaza;
            return kind == Mode switch
            {
                SpectatorMode.Arena => ZoneKind.Arena,
                SpectatorMode.Race => ZoneKind.Race,
                _ => ZoneKind.Plaza,
            };
        }

        // 맞으면(HP가 줄면) 볼거리로 기록한다
        private void PollHp(float now)
        {
            foreach (var player in _players)
            {
                var watch = WatchOf(player);
                var paint = player.GetComponent<PaintPlayerState>();
                if (paint == null)
                {
                    continue;
                }

                if (paint.Hp < watch.LastHp)
                {
                    watch.LastAction = now;
                }

                watch.LastHp = paint.Hp;
            }
        }

        private void OnDowned(PaintPlayerState attacker, PaintPlayerState victim, PaintWeaponType weapon)
        {
            var now = Time.unscaledTime;
            var attackerPlayer = attacker != null ? attacker.GetComponent<NetworkPlayer>() : null;
            var victimPlayer = victim != null ? victim.GetComponent<NetworkPlayer>() : null;
            if (attackerPlayer != null) WatchOf(attackerPlayer).LastAction = now;
            if (victimPlayer != null) WatchOf(victimPlayer).LastAction = now;

            if (Mode == SpectatorMode.Off || attackerPlayer == null || attackerPlayer == _current || !_pool.Contains(attackerPlayer))
            {
                return;
            }

            if (_current == null || now - _shotStart >= CutInMinWatch)
            {
                Show(attackerPlayer); // 다운시킨 사람으로 끼어든다
            }
        }

        private void PickNext()
        {
            if (_pool.Count == 0)
            {
                _current = null;
                _camera.Orbit(Mode == SpectatorMode.Arena ? ArenaCenter : Mode == SpectatorMode.Race ? RaceCenter : ServerObserverCamera.PlazaCenter());
                return;
            }

            var now = Time.unscaledTime;
            if (Mode == SpectatorMode.Race && RaceSpotlight() is { } spotlight)
            {
                Show(spotlight);
                return;
            }
            NetworkPlayer best = null;
            foreach (var player in _pool)
            {
                if (player == _current && _pool.Count > 1)
                {
                    continue; // 다른 후보가 있으면 지금 사람은 빼고
                }

                if (best == null || Better(player, best, now))
                {
                    best = player;
                }
            }

            Show(best);
        }

        // 레이스 파티 진행 중: 선두 ↔ 통과선 바로 밖을 번갈아. 같은 사람이면(혼자 등) 다음 순서로 넘긴다.
        private NetworkPlayer RaceSpotlight()
        {
            var party = RaceParty.Instance;
            if (party == null) return null;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var leader = _raceLeaderNext;
                _raceLeaderNext = !_raceLeaderNext;
                var id = party.ServerSpotlight(leader);
                if (id == null) return null;
                foreach (var player in _pool)
                {
                    if (player.OwnerClientId == id.Value && (player != _current || _pool.Count == 1)) return player;
                }
            }

            return null;
        }

        private bool Better(NetworkPlayer a, NetworkPlayer b, float now)
        {
            var watchA = WatchOf(a);
            var watchB = WatchOf(b);
            var actionA = now - watchA.LastAction <= ActionWindow;
            var actionB = now - watchB.LastAction <= ActionWindow;
            if (actionA != actionB)
            {
                return actionA;
            }

            var arena = PaintArena.Instance;
            var inArenaA = arena != null && arena.Contains(a.Feet.position);
            var inArenaB = arena != null && arena.Contains(b.Feet.position);
            if (inArenaA != inArenaB)
            {
                return inArenaA;
            }

            return watchA.LastWatched < watchB.LastWatched;
        }

        private void Show(NetworkPlayer player)
        {
            var now = Time.unscaledTime;
            if (_current != null)
            {
                WatchOf(_current).LastWatched = now;
            }

            _current = player;
            WatchOf(player).LastWatched = now;
            _shotStart = now;
            _shotEnd = now + Dwell;
            _downSwitchAt = -1f;
            _camera.Broadcast(player);
        }

        private Watch WatchOf(NetworkPlayer player)
        {
            if (!_watch.TryGetValue(player.OwnerClientId, out var watch))
            {
                watch = new Watch();
                _watch[player.OwnerClientId] = watch;
            }

            return watch;
        }
    }
}
