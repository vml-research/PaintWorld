using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 아레나 점수판: 색별로 바닥·물체를 칠한 비율(%)을 큰 순서로 보여 주고, 그 색을 쓰는 사람 이름을 붙인다 (0.5초마다 갱신).
    /// 비율은 서버가 센 칸 수(TurfManager)라 모든 기기에서 같다.
    /// </summary>
    public class PaintScoreboard : MonoBehaviour
    {
        [SerializeField] private Text _text;
        [SerializeField] private int _maxRows = 10;

        private const float RefreshInterval = 0.5f;
        private readonly List<(int color, float percent)> _rows = new List<(int, float)>();
        private readonly StringBuilder _builder = new StringBuilder();
        private float _nextRefresh;
        private string _last;
        private readonly List<(float time, string text)> _feed = new List<(float, string)>();

        private void OnEnable() => PaintPlayerState.Downed += OnDowned;
        private void OnDisable() => PaintPlayerState.Downed -= OnDowned;

        private void OnDowned(PaintPlayerState attacker, PaintPlayerState victim, PaintWeaponType weapon)
        {
            var attackerName = attacker.NetPlayer != null ? attacker.NetPlayer.DisplayName : $"플레이어 {attacker.OwnerClientId}";
            var victimName = victim.NetPlayer != null ? victim.NetPlayer.DisplayName : $"플레이어 {victim.OwnerClientId}";
            var attackerColor = ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[attacker.ColorIndex]);
            var victimColor = ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[victim.ColorIndex]);
            _feed.Add((Time.time, $"<color=#{attackerColor}>{attackerName}</color> → <color=#{victimColor}>{victimName}</color> ({PaintWeapons.Get(weapon).Name})"));
            if (_feed.Count > 4)
            {
                _feed.RemoveAt(0);
            }

            _nextRefresh = 0f;
        }

        private void Update()
        {
            if (_text == null || Time.time < _nextRefresh)
            {
                return;
            }

            _nextRefresh = Time.time + RefreshInterval;
            _builder.Clear();

            // 라운드 (지시서 023): 맨 위 남은 시간, 결과 중에는 1~3위와 MVP
            var status = ArenaMatch.StatusText(out var urgent);
            if (status.Length > 0)
            {
                _builder.Append(urgent ? "<color=#FF4A4A><b>" : "<b>").Append(status).Append(urgent ? "</b></color>\n" : "</b>\n");
            }

            var match = ArenaMatch.Instance;
            if (match != null && match.IsSpawned && match.CurrentPhase == ArenaMatch.Phase.Results)
            {
                _builder.Append(match.Results);
            }
            else
            {
                CollectRows(TurfManager.Instance, _rows);
                if (_rows.Count == 0)
                {
                    _builder.Append("아직 아무도 없어요");
                }

                var maxRows = status.Length > 0 ? _maxRows - 1 : _maxRows;
                for (var i = 0; i < _rows.Count && i < maxRows; i++)
                {
                    var (color, percent) = _rows[i];
                    var hex = ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[color]);
                    _builder.Append($"<color=#{hex}>■</color> {percent:0.0}%  {NamesFor(color)}\n");
                }
            }

            _feed.RemoveAll(entry => Time.time - entry.time >= 20f);
            if (_feed.Count > 0)
            {
                _builder.Append("\n");
                foreach (var entry in _feed)
                {
                    _builder.Append(entry.text).Append('\n');
                }
            }

            var content = _builder.ToString();
            if (content != _last)
            {
                _last = content;
                _text.text = content;
            }
        }

        // 결과 중에는 점수·다운 수가 멈춰 있어 지금 값이 곧 결과다
        private static void CollectRows(TurfManager turf, List<(int color, float percent)> rows)
        {
            rows.Clear();
            for (var color = 0; color < PaintPalette.Colors.Length; color++)
            {
                var percent = turf != null ? turf.Percent(color) : 0f;
                if (percent > 0f || ColorInUse(color)) rows.Add((color, percent));
            }
            rows.Sort((a, b) => a.percent == b.percent ? a.color.CompareTo(b.color) : b.percent.CompareTo(a.percent));
        }

        internal static string BuildResults(TurfManager turf, out string winner)
        {
            winner = "칠한 사람이 없어요";
            var rows = new List<(int color, float percent)>();
            CollectRows(turf, rows);
            var result = new StringBuilder();
            var shown = 0;
            foreach (var (color, percent) in rows)
            {
                if (percent <= 0f || shown >= 3) break;
                shown++;
                if (shown == 1) winner = $"1위  {PaintPalette.Names[color]}  {percent:0.0}%";
                var hex = ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[color]);
                result.Append($"{shown}위 <color=#{hex}>■ {PaintPalette.Names[color]}</color> {percent:0.0}%  {NamesFor(color)}\n");
            }

            if (shown == 0)
            {
                result.Append("칠한 사람이 없어요\n");
            }

            PlayerPaintGun mvp = null;
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun.State != null && gun.State.Downs > 0 && (mvp == null || gun.State.Downs > mvp.State.Downs ||
                    (gun.State.Downs == mvp.State.Downs && gun.OwnerClientId < mvp.OwnerClientId)))
                {
                    mvp = gun;
                }
            }

            if (mvp != null)
            {
                var name = mvp.NetPlayer != null ? mvp.NetPlayer.DisplayName : $"플레이어 {mvp.OwnerClientId}";
                result.Append($"MVP {name} (다운 {mvp.State.Downs})\n");
            }
            return result.ToString();
        }

        private static bool ColorInUse(int color)
        {
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun.ColorIndex == color)
                {
                    return true;
                }
            }

            return false;
        }

        // 같은 색을 쓰는 사람 이름 (쉼표로)
        private static string NamesFor(int color)
        {
            var names = new StringBuilder();
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun.ColorIndex != color)
                {
                    continue;
                }

                if (names.Length > 0)
                {
                    names.Append(", ");
                }

                names.Append(gun.NetPlayer != null ? gun.NetPlayer.DisplayName : $"플레이어 {gun.OwnerClientId}");
                if (gun.State != null && gun.State.Downs > 0)
                {
                    names.Append('(').Append(gun.State.Downs).Append(')');
                }
            }

            return names.Length > 0 ? names.ToString() : "(나간 사람)";
        }
    }
}
