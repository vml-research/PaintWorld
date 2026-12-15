using JobExperienceWorld.Network;
using Unity.Netcode;
using Unity.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 아레나 라운드 (지시서 023, TurfManager와 같은 오브젝트, 서버 권한).
    /// 라운드 모드: 아레나에 사람이 있으면 카운트다운 5초 → 진행 5분 → 결과 15초 → (사람 있으면) 다음 카운트다운.
    /// 카운트다운 시작 때 물감·점수·다운 수를 지우고 아레나 사람을 부활 위치로 보낸다. 카운트다운·결과 중에는 쏘기를 막는다.
    /// 자유 모드: 대기에서 멈춰 예전처럼 시간 제한 없이 논다.
    /// 시간은 NGO 서버 시간 기준 종료 시각이라 늦게 들어온 사람도 남은 시간이 같다.
    /// 종료 시점에 서버가 점수판과 눈앞에 띄울 1위 요약을 함께 확정한다.
    /// </summary>
    public class ArenaMatch : NetworkBehaviour
    {
        public enum Phase : byte { Waiting, Countdown, Playing, Results }

        public const float CountdownSeconds = 5f;
        public const float ResultSeconds = 15f;
        public const int UrgentSeconds = 10;
        public const float RoundSeconds = 300f;

        private readonly NetworkVariable<bool> _roundMode = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<double> _phaseEnd = new NetworkVariable<double>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<FixedString4096Bytes> _results = new();
        private readonly NetworkVariable<FixedString64Bytes> _winner = new();
        // 결과 칭호 주인 (지시서 053a): 칭호 순서(ArenaRules.Title)대로 접속 번호를 ","로 이음, 없으면 빈칸
        private readonly NetworkVariable<FixedString64Bytes> _titleOwners = new();
        public string Winner => _winner.Value.ToString();
        public string Results => _results.Value.ToString();
        internal uint DecisionId { get; private set; }

        internal void ServerClearResults()
        {
            DecisionId++;
            _results.Value = default;
            _winner.Value = default;
            _titleOwners.Value = default;
        }

        /// <summary>이 접속 번호가 받은 칭호 이름들 ("칠하기왕 · 막판왕"), 없으면 "".</summary>
        public string TitlesOf(ulong clientId)
        {
            var parts = _titleOwners.Value.ToString().Split(',');
            var names = "";
            for (var i = 0; i < parts.Length && i < ArenaRules.TitleCount; i++)
            {
                if (!ulong.TryParse(parts[i], out var owner) || owner != clientId) continue;
                names += (names.Length > 0 ? " · " : "") + ArenaRules.TitleNames[i];
            }

            return names;
        }

        private int _lastBeepSecond = -1;

        public static ArenaMatch Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool RoundMode => _roundMode.Value;
        public Phase CurrentPhase => (Phase)_phase.Value;
        public float Remaining => IsSpawned ? Mathf.Max(0f, (float)(_phaseEnd.Value - NetworkManager.ServerTime.Time)) : 0f;

        /// <summary>물감 폭풍 중인가 (053a, 진행 중 남은 60초 ~ 끝). 라운드 오브젝트가 없거나 자유 모드면 false.</summary>
        public static bool StormActive
        {
            get
            {
                var match = Instance;
                return match != null && match.IsSpawned && ArenaRules.IsStorm(match.CurrentPhase == Phase.Playing, match.Remaining);
            }
        }

        /// <summary>지금 쏘기·필살기를 쓸 수 있나 (카운트다운·결과 중이면 false). 라운드 오브젝트가 없으면 예전처럼 true.</summary>
        public static bool CanFire
        {
            get
            {
                var match = Instance;
                if (match == null || !match.IsSpawned) return true;
                var phase = match.CurrentPhase;
                return phase == Phase.Waiting || (phase == Phase.Playing && match.Remaining > 0f);
            }
        }

        /// <summary>점수판·HUD·관전 화면용 한 줄 ("남은 시간 2:41" 등). 표시할 것이 없으면 "". urgent = 마지막 10초·카운트다운.</summary>
        public static string StatusText(out bool urgent)
        {
            urgent = false;
            var match = Instance;
            if (match == null || !match.IsSpawned) return "";
            var seconds = Mathf.CeilToInt(match.Remaining);
            switch (match.CurrentPhase)
            {
                case Phase.Countdown:
                    urgent = true;
                    return $"곧 시작 {Mathf.Max(1, seconds)}";
                case Phase.Playing:
                    urgent = seconds <= UrgentSeconds;
                    return ArenaRules.IsStorm(true, match.Remaining)
                        ? $"물감 폭풍 {seconds / 60}:{seconds % 60:00}"
                        : $"남은 시간 {seconds / 60}:{seconds % 60:00}";
                case Phase.Results:
                    return "라운드 끝!";
                default:
                    return "";
            }
        }

        private void Awake() => Instance = this;

        public override void OnNetworkSpawn()
        {
            _phase.OnValueChanged += OnPhaseChanged;
            if (!IsServer)
            {
                Debug.Log($"[ArenaMatch] 접속: {(RoundMode ? "라운드" : "자유")} 모드, {CurrentPhase}, 남은 {Remaining:0.0}초");
            }
        }

        public override void OnNetworkDespawn()
        {
            _phase.OnValueChanged -= OnPhaseChanged;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerTick();
            if (NetworkVisuals.Renders(this)) UpdateBeeps();
        }

        // ───────────── 서버 ─────────────

        private void ServerTick()
        {
            var now = NetworkManager.ServerTime.Time;
            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    if (_roundMode.Value && AnyoneInArena()) StartCountdown(now);
                    break;
                case Phase.Countdown:
                    if (now >= _phaseEnd.Value) SetPhase(Phase.Playing, now + RoundSeconds);
                    break;
                case Phase.Playing:
                    if (now >= _phaseEnd.Value) EndRound(now);
                    break;
                case Phase.Results:
                    if (now < _phaseEnd.Value) break;
                    if (_roundMode.Value && AnyoneInArena()) StartCountdown(now);
                    else SetPhase(Phase.Waiting, 0);
                    break;
            }
        }

        private void SetPhase(Phase phase, double end)
        {
            _phaseEnd.Value = end;
            _phase.Value = (byte)phase;
        }

        private void StartCountdown(double now)
        {
            TurfManager.Instance?.ServerReset();
            foreach (var gun in PlayerPaintGun.All)
            {
                var state = gun.State;
                state?.ServerResetRoundStats();
                var feet = gun.NetPlayer != null ? gun.NetPlayer.Feet : null;
                var inArena = feet != null && PaintArena.Instance != null && PaintArena.Instance.Contains(feet.position);
                if (state != null && (inArena || state.IsDown)) state.ServerRoundStart();
            }

            SetPhase(Phase.Countdown, now + CountdownSeconds);
            Debug.Log("[ArenaMatch] 라운드 카운트다운");
        }

        private void EndRound(double now)
        {
            if (CurrentPhase != Phase.Playing) return;
            SetPhase(Phase.Results, now + ResultSeconds);
            DecisionId++;
            foreach (var gun in PlayerPaintGun.All) gun.State?.ServerEndSpecial(); // 결과 중 점수가 움직이지 않게
            TurfManager.Instance?.ServerFlushCounts();
            var titles = ServerAwardTitles(out var owners);
            var result = new FixedString4096Bytes();
            result.CopyFromTruncated(PaintScoreboard.BuildResults(TurfManager.Instance, titles, out var winner));
            _winner.Value = new FixedString64Bytes(winner);
            _titleOwners.Value = new FixedString64Bytes(owners);
            _results.Value = result;
            Debug.Log("[ArenaMatch] 라운드 끝");
        }

        // 칭호 3개를 고르고 코인을 준다. 반환 = 점수판 줄 ("칠하기왕 민수 · 다운왕 별(3)"), owners = "접속번호,접속번호,접속번호"
        private static string ServerAwardTitles(out string owners)
        {
            var guns = new List<PlayerPaintGun>();
            var entries = new List<ArenaRules.Entry>();
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun.State == null) continue;
                guns.Add(gun);
                entries.Add(new ArenaRules.Entry(gun.OwnerClientId, gun.State.RoundCells, gun.State.Downs, gun.State.StormCells));
            }

            var line = new StringBuilder();
            var ids = new StringBuilder();
            var picks = ArenaRules.PickAll(entries); // 한 사람당 칭호 하나
            for (var t = 0; t < ArenaRules.TitleCount; t++)
            {
                var title = (ArenaRules.Title)t;
                var index = picks[t];
                if (t > 0) ids.Append(',');
                if (index < 0) continue;
                var gun = guns[index];
                ids.Append(gun.OwnerClientId);
                gun.State.ServerAddPoints(ArenaRules.TitleCoins);
                var name = gun.NetPlayer != null ? gun.NetPlayer.DisplayName : $"플레이어 {gun.OwnerClientId}";
                if (line.Length > 0) line.Append("  ·  ");
                line.Append($"{ArenaRules.TitleNames[t]} {name}");
                if (title == ArenaRules.Title.Downs) line.Append($"({gun.State.Downs})");
            }

            owners = ids.ToString();
            return line.ToString();
        }

        private static bool AnyoneInArena()
        {
            var arena = PaintArena.Instance;
            if (arena == null) return false;
            foreach (var gun in PlayerPaintGun.All)
            {
                var feet = gun.NetPlayer != null ? gun.NetPlayer.Feet : null;
                if (feet != null && arena.Contains(feet.position)) return true;
            }

            return false;
        }

        /// <summary>서버: 라운드 모드 켜기·끄기. 끄면 대기에서 멈춘다 (예전처럼 무제한).</summary>
        public void ServerSetRoundMode(bool on)
        {
            if (!IsServer) return;
            if (_roundMode.Value == on) return;
            if (!on) ServerClearResults();
            _roundMode.Value = on;
            if (!on) SetPhase(Phase.Waiting, 0);
        }

        /// <summary>서버: 진행 중인 라운드를 바로 끝내고 결과로.</summary>
        public void ServerEndNow()
        {
            if (IsServer && CurrentPhase == Phase.Playing) EndRound(NetworkManager.ServerTime.Time);
        }

        // ───────────── 화면 있는 기기: 소리 ─────────────

        private void OnPhaseChanged(byte previous, byte current)
        {
            _lastBeepSecond = -1;
            if (!NetworkVisuals.Renders(this) || !LocalNearArena()) return;
            if ((Phase)current == Phase.Playing) PaintSfx.Instance?.Play2D(PaintSfx.Clip.Whistle, 0.6f);
            else if ((Phase)current == Phase.Results) PaintSfx.Instance?.Play2D(PaintSfx.Clip.Whistle, 0.8f);
        }

        // 카운트다운과 마지막 10초는 초마다 삑
        private void UpdateBeeps()
        {
            var phase = CurrentPhase;
            if (phase != Phase.Countdown && phase != Phase.Playing) return;
            var second = Mathf.CeilToInt(Remaining);
            if (second == _lastBeepSecond) return;
            // 물감 폭풍 시작(남은 60초)에 호루라기 (053a)
            if (phase == Phase.Playing && _lastBeepSecond > (int)ArenaRules.StormSeconds && second <= (int)ArenaRules.StormSeconds && LocalNearArena())
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.Whistle, 0.7f);
            _lastBeepSecond = second;
            if (second < 1 || (phase == Phase.Playing && second > UrgentSeconds) || !LocalNearArena()) return;
            PaintSfx.Instance?.Play2D(PaintSfx.Clip.Beep, 0.5f);
        }

        // 내가 아레나 안(또는 다운돼 관전석)에 있을 때만 소리를 낸다
        private static bool LocalNearArena()
        {
            var local = NetworkPlayer.Local;
            var arena = PaintArena.Instance;
            if (local == null || arena == null || local.Feet == null) return false;
            var state = local.GetComponent<PaintPlayerState>();
            return arena.Contains(local.Feet.position) || (state != null && state.IsDown);
        }
    }
}
