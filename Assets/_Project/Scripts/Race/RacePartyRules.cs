using System;

namespace JobExperienceWorld.Race
{
    /// <summary>
    /// 레이스 파티 규칙 (지시서 052a·052b). 엔진 없이 계산하는 순수 함수라 EditMode 테스트(RacePartyRulesTests)로 경계값을 본다.
    /// 시간은 모두 NGO 서버 시간(초). 한 판 = 레이스 → 버티기 → 결승 (라운드마다 결과 뒤 통과한 사람만 다음 라운드).
    /// </summary>
    public static class RacePartyRules
    {
        public enum Phase : byte { Idle, Gathering, Countdown, Running, Results }

        /// <summary>한 판의 라운드. 메시지 값이라 순서 고정.</summary>
        public enum Round : byte { Race, Survive, Final }

        /// <summary>참가자 상태. 메시지 값이라 순서 고정. Fell = 버티기에서 떨어짐 (순위는 버틴 시간으로).</summary>
        public enum EntryState : byte { Running, Finished, Left, Fell }

        /// <summary>이 인원 이하면 아무도 탈락하지 않는다 (2~3명도 끝까지 같이).</summary>
        public const int NoEliminationMax = 3;

        public const float GatherSeconds = 12f;
        public const float CountdownSeconds = 5f;
        public const float MaxRunSeconds = 120f;
        /// <summary>첫 완주 뒤 이만큼 지나면 레이스 라운드를 끝낸다.</summary>
        public const float AfterFirstFinishSeconds = 20f;
        public const float ResultSeconds = 10f;
        /// <summary>결승 결과는 왕관을 볼 시간을 조금 더 준다.</summary>
        public const float FinalResultSeconds = 15f;

        /// <summary>버티기: 이만큼 버티면 남은 사람 모두 통과.</summary>
        public const float SurviveSeconds = 90f;
        /// <summary>버티기 시작 뒤 첫 발판이 떨어지기까지.</summary>
        public const float SurviveGraceSeconds = 4f;
        /// <summary>마지막 발판이 떨어진 뒤 끝날 때까지 남겨 두는 시간.</summary>
        public const float SurviveTailSeconds = 6f;
        /// <summary>떨어지기 전에 흔들리는 시간 (옆 칸으로 옮길 단서).</summary>
        public const float TileWarnSeconds = 1.2f;
        /// <summary>끝까지 남는 발판 수 (90초 버틴 사람이 설 자리).</summary>
        public const int SurviveKeepTiles = 6;
        /// <summary>떨어지는 간격이 처음엔 넓고 갈수록 좁아지게 (1보다 작을수록 뒤가 촘촘).</summary>
        public const double TileDropCurve = 0.8;

        public static string Label(Round round) => round switch
        {
            Round.Race => "1라운드 레이스",
            Round.Survive => "2라운드 버티기",
            _ => "결승",
        };

        /// <summary>결과 다음: 결승이 아니고 통과한 사람이 있으면 다음 라운드, 아니면 판 끝(null).</summary>
        public static Round? NextRound(Round round, int qualified)
        {
            if (round == Round.Final || qualified <= 0) return null;
            return (Round)((byte)round + 1);
        }

        /// <summary>통과 인원: 3명 이하면 모두, 그 밖에는 max(2, ceil(n × 0.6)).</summary>
        public static int QualifyCount(int participants)
        {
            if (participants <= NoEliminationMax) return Math.Max(0, participants);
            return Math.Max(2, (participants * 3 + 4) / 5); // ceil(n × 3/5), 부동소수 오차 없이
        }

        /// <summary>
        /// 레이스 라운드를 끝낼까. firstFinish &lt; 0 = 아직 완주자 없음. finished = 완주 수, running = 아직 달리는 수(나간 사람 제외).
        /// final(결승)은 통과 자리가 없으므로 통과 자리가 차도 끝내지 않는다.
        /// </summary>
        public static bool ShouldEndRun(double now, double runStart, double firstFinish, int participants, int finished, int running, bool final = false)
        {
            if (running <= 0) return true;
            if (now - runStart >= MaxRunSeconds) return true;
            if (!final && participants > NoEliminationMax && finished >= QualifyCount(participants)) return true;
            return firstFinish >= 0 && now - firstFinish >= AfterFirstFinishSeconds;
        }

        /// <summary>버티기를 끝낼까. elapsed = 시작 뒤 초, standing = 아직 발판 위에 있는 수.</summary>
        public static bool ShouldEndSurvive(double elapsed, int participants, int standing)
        {
            if (standing <= 0) return true;
            if (elapsed >= SurviveSeconds) return true;
            return participants > NoEliminationMax && standing <= QualifyCount(participants);
        }

        /// <summary>
        /// 결과에서 통과인가. rank = 순위(1부터, 0 = 없음 — 레이스에서 완주 못 함). 3명 이하면 나가지 않은 사람은 모두 통과.
        /// </summary>
        public static bool IsQualified(byte state, byte rank, int participants)
        {
            if (state == (byte)EntryState.Left) return false;
            if (participants <= NoEliminationMax) return true;
            return rank > 0 && rank <= QualifyCount(participants);
        }

        /// <summary>
        /// 버티기 순위: 끝날 때 발판 위에 있던 사람(Running·Finished)이 앞(같으면 번호 순), 그다음 떨어진 사람(Fell)을 오래 버틴 순. 나간 사람은 0.
        /// </summary>
        public static byte[] SurviveRanks(byte[] states, float[] seconds)
        {
            var count = states.Length;
            var order = new int[count];
            for (var i = 0; i < count; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                var ka = SurviveKey(states[a]);
                var kb = SurviveKey(states[b]);
                if (ka != kb) return ka.CompareTo(kb);
                if (states[a] == (byte)EntryState.Fell && !seconds[a].Equals(seconds[b])) return seconds[b].CompareTo(seconds[a]);
                return a.CompareTo(b);
            });

            var ranks = new byte[count];
            var next = 1;
            foreach (var index in order)
            {
                if (states[index] == (byte)EntryState.Left) continue;
                ranks[index] = (byte)Math.Min(255, next++);
            }

            return ranks;
        }

        private static int SurviveKey(byte state) => state switch
        {
            (byte)EntryState.Running => 0,
            (byte)EntryState.Finished => 0,
            (byte)EntryState.Fell => 1,
            _ => 2,
        };

        /// <summary>
        /// 버티기 발판마다 떨어지는 시각(달리기 시작 기준 초). 끝까지 남는 칸은 +∞.
        /// 순서는 시드로 섞어 모든 기기가 같다 (System.Random 대신 xorshift: 플랫폼마다 같음을 테스트로 보장).
        /// 처음엔 간격이 넓고 갈수록 좁아진다.
        /// </summary>
        public static float[] TileDropTimes(int tiles, int seed)
        {
            var times = new float[Math.Max(0, tiles)];
            if (tiles <= 0) return times;
            var order = new int[tiles];
            for (var i = 0; i < tiles; i++) order[i] = i;
            var state = unchecked((uint)seed) ^ 0x9E3779B9u;
            if (state == 0) state = 1;
            for (var i = tiles - 1; i > 0; i--)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                var j = (int)(state % (uint)(i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }

            var drops = tiles - Math.Min(SurviveKeepTiles, tiles);
            var span = SurviveSeconds - SurviveGraceSeconds - SurviveTailSeconds;
            for (var k = 0; k < tiles; k++)
            {
                times[order[k]] = k < drops
                    ? SurviveGraceSeconds + (float)(span * Math.Pow((double)k / Math.Max(1, drops - 1), TileDropCurve))
                    : float.PositiveInfinity;
            }

            return times;
        }

        /// <summary>발판 상태: 0 단단함, 1 흔들림(곧 떨어짐), 2 사라짐. elapsed &lt; 0 = 버티기 전·다른 라운드(모두 단단함).</summary>
        public static int TileState(float dropTime, float elapsed)
        {
            if (elapsed < 0f || float.IsInfinity(dropTime)) return 0;
            if (elapsed >= dropTime) return 2;
            return elapsed >= dropTime - TileWarnSeconds ? 1 : 0;
        }

        /// <summary>
        /// 코스 진행 (레이스 방 기준 x). gates = 순서대로 지나야 하는 x(오름차순), next = 다음 체크 번호(서버가 사람마다 기억).
        /// 모든 체크를 지난 뒤 x ≥ goalX면 true (완주). 뒤로 돌아가도(체크포인트 부활) 진행은 줄지 않는다.
        /// </summary>
        public static bool Advance(float[] gates, float goalX, ref int next, float x)
        {
            while (next < gates.Length && x >= gates[next]) next++;
            return next >= gates.Length && x >= goalX;
        }

        public static Phase AfterResults(bool anyoneInRoom) => anyoneInRoom ? Phase.Gathering : Phase.Idle;
    }
}
