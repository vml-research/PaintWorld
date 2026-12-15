using System.Collections.Generic;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 아레나 라운드 규칙 중 엔진 없이 계산하는 부분 (지시서 053a). EditMode ArenaRulesTests로 경계값을 확인한다.
    ///   - 순위: 내 색보다 칸이 많은 색 수 + 1, 1위와의 차이(%p)
    ///   - 물감 폭풍: 진행 중 남은 60초 ~ 0초, 칠하기 반지름 ×1.5·잉크 회복 ×2
    ///   - 칭호: 칠하기왕(라운드에 새로 칠한 칸) · 다운왕(다운시킨 수) · 막판왕(폭풍 중 칠한 칸), 한 사람당 하나
    /// </summary>
    public static class ArenaRules
    {
        public const float StormSeconds = 60f;
        public const float StormPaintScale = 1.5f;
        public const float StormInkScale = 2f;
        public const float StormNoticeSeconds = 3f;
        public const int TitleCoins = 10;

        public enum Title : byte { Painter, Downs, Storm }
        public const int TitleCount = 3;
        public static readonly string[] TitleNames = { "칠하기왕", "다운왕", "막판왕" };

        /// <summary>진행 중 남은 시간으로 물감 폭풍인지. 0초(끝)는 아님.</summary>
        public static bool IsStorm(bool playing, float remaining) => playing && remaining > 0f && remaining <= StormSeconds;

        /// <summary>폭풍이 막 시작해 알림을 띄울 때인지 (남은 60 ~ 57초).</summary>
        public static bool IsStormNotice(bool playing, float remaining) =>
            IsStorm(playing, remaining) && remaining > StormSeconds - StormNoticeSeconds;

        /// <summary>
        /// 색별 칸 수에서 내 색의 순위 (1부터, 나보다 많은 색 수 + 1 → 같으면 같은 순위). 내 색이 0칸이면 0(순위 없음).
        /// gap: 1위가 아니면 1위 − 나(양수), 1위면 나 − 2위(0 이상, 2위가 없으면 내 값). 단위는 counts와 같다.
        /// </summary>
        public static int Rank(IReadOnlyList<int> counts, int myColor, out int gap)
        {
            gap = 0;
            if (counts == null || myColor < 0 || myColor >= counts.Count || counts[myColor] <= 0) return 0;
            var mine = counts[myColor];
            var rank = 1;
            var best = 0;
            var second = 0;
            for (var i = 0; i < counts.Count; i++)
            {
                if (i == myColor) continue;
                var c = counts[i];
                if (c > mine) rank++;
                if (c > best) { second = best; best = c; }
                else if (c > second) second = c;
            }

            gap = rank == 1 ? mine - best : best - mine;
            return rank;
        }

        /// <summary>순위 줄: "2위 · 1위와 −4.3%" / "1위 · 2위와 +2.1%" / 혼자면 "1위". total = 전체 칸 수(% 환산), 순위 없으면 "".</summary>
        public static string RankText(IReadOnlyList<int> counts, int myColor, int total)
        {
            var rank = Rank(counts, myColor, out var gap);
            if (rank == 0 || total <= 0) return "";
            var percent = gap * 100f / total;
            if (rank > 1) return $"{rank}위 · 1위와 −{percent:0.0}%";
            var anyOther = false;
            for (var i = 0; i < counts.Count; i++)
                if (i != myColor && counts[i] > 0) anyOther = true;
            return anyOther ? $"1위 · 2위와 +{percent:0.0}%" : "1위";
        }

        /// <summary>칭호 후보 한 사람.</summary>
        public struct Entry
        {
            public ulong Id;
            public int Cells, Downs, StormCells;
            public Entry(ulong id, int cells, int downs, int stormCells) { Id = id; Cells = cells; Downs = downs; StormCells = stormCells; }

            public int Value(Title title) => title switch
            {
                Title.Painter => Cells,
                Title.Downs => Downs,
                _ => StormCells,
            };
        }

        /// <summary>
        /// 칭호 3개의 주인 (entries 인덱스, 없으면 −1). 한 사람당 하나: 칠하기왕 → 다운왕 → 막판왕 순서로 고르고,
        /// 이미 칭호를 받은 사람은 다음 칭호에서 빠져 그다음 사람에게 넘어간다.
        /// </summary>
        public static int[] PickAll(IReadOnlyList<Entry> entries)
        {
            var owners = new int[TitleCount];
            var taken = new bool[entries.Count];
            for (var t = 0; t < TitleCount; t++)
            {
                owners[t] = Pick(entries, (Title)t, taken);
                if (owners[t] >= 0) taken[owners[t]] = true;
            }

            return owners;
        }

        /// <summary>칭호 주인의 entries 인덱스 (값이 가장 큰 사람, 같으면 Id가 작은 사람, 모두 0이면 −1). skip[i]면 후보에서 뺀다.</summary>
        public static int Pick(IReadOnlyList<Entry> entries, Title title, bool[] skip = null)
        {
            var winner = -1;
            for (var i = 0; i < entries.Count; i++)
            {
                if (skip != null && i < skip.Length && skip[i]) continue;
                var value = entries[i].Value(title);
                if (value <= 0) continue;
                if (winner < 0) { winner = i; continue; }
                var best = entries[winner].Value(title);
                if (value > best || (value == best && entries[i].Id < entries[winner].Id)) winner = i;
            }

            return winner;
        }
    }
}
