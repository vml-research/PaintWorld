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
        private readonly StringBuilder _names = new StringBuilder();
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
            var turf = TurfManager.Instance;

            // 칠한 색 + 지금 누군가 쓰고 있는 색
            _rows.Clear();
            for (var color = 0; color < PaintPalette.Colors.Length; color++)
            {
                var percent = turf != null ? turf.Percent(color) : 0f;
                if (percent > 0f || ColorInUse(color))
                {
                    _rows.Add((color, percent));
                }
            }

            _rows.Sort((a, b) => b.percent.CompareTo(a.percent));
            _builder.Clear();
            if (_rows.Count == 0)
            {
                _builder.Append("아직 아무도 없어요");
            }

            for (var i = 0; i < _rows.Count && i < _maxRows; i++)
            {
                var (color, percent) = _rows[i];
                var hex = ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[color]);
                _builder.Append($"<color=#{hex}>■</color> {percent:0.0}%  {NamesFor(color)}\n");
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
        private string NamesFor(int color)
        {
            _names.Clear();
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun.ColorIndex != color)
                {
                    continue;
                }

                if (_names.Length > 0)
                {
                    _names.Append(", ");
                }

                _names.Append(gun.NetPlayer != null ? gun.NetPlayer.DisplayName : $"플레이어 {gun.OwnerClientId}");
                if (gun.State != null && gun.State.Downs > 0)
                {
                    _names.Append('(').Append(gun.State.Downs).Append(')');
                }
            }

            return _names.Length > 0 ? _names.ToString() : "(나간 사람)";
        }
    }
}
