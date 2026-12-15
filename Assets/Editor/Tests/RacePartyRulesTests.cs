using JobExperienceWorld.Race;
using NUnit.Framework;

/// <summary>
/// 지시서 052a·052b: 레이스 파티 규칙(통과 인원·라운드 종료·통과 판정·판 순서·버티기 발판 일정·순위)의 경계값. Test Runner → EditMode.
/// </summary>
public class RacePartyRulesTests
{
    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(3, 3)] // 3명 이하는 탈락 없음
    [TestCase(4, 3)] // ceil(2.4)
    [TestCase(5, 3)]
    [TestCase(6, 4)] // ceil(3.6)
    [TestCase(10, 6)]
    [TestCase(20, 12)]
    public void QualifyCount(int participants, int expected)
    {
        Assert.AreEqual(expected, RacePartyRules.QualifyCount(participants));
    }

    [Test]
    public void QualifyCount_NeverBelowTwoWhenEliminating()
    {
        for (var n = RacePartyRules.NoEliminationMax + 1; n <= 30; n++)
        {
            Assert.GreaterOrEqual(RacePartyRules.QualifyCount(n), 2, $"n={n}");
            Assert.Less(RacePartyRules.QualifyCount(n), n, $"n={n}: 4명 이상이면 누군가는 탈락");
        }
    }

    private static bool End(double now, double firstFinish, int participants, int finished, int running) =>
        RacePartyRules.ShouldEndRun(now, 100.0, firstFinish, participants, finished, running);

    [Test]
    public void EndsAtTimeLimit()
    {
        var limit = 100.0 + RacePartyRules.MaxRunSeconds;
        Assert.IsFalse(End(limit - 0.01, -1, 5, 0, 5));
        Assert.IsTrue(End(limit, -1, 5, 0, 5));
    }

    [Test]
    public void EndsWhenNobodyIsStillRunning()
    {
        Assert.IsTrue(End(101, 101, 1, 1, 0), "혼자 완주");
        Assert.IsTrue(End(101, -1, 2, 0, 0), "모두 나감");
        Assert.IsFalse(End(101, 101, 2, 1, 1));
    }

    [Test]
    public void EndsWhenQualifyingSpotsAreFull()
    {
        // 5명 → 3명 통과: 3번째 완주에서 끝
        Assert.IsFalse(End(130, 120, 5, 2, 3));
        Assert.IsTrue(End(130, 120, 5, 3, 2));
    }

    [Test]
    public void NoEliminationMeansNoEarlyEndOnQualifySpots()
    {
        // 3명은 모두 통과라 통과 자리로 일찍 끝나지 않는다 (마지막 사람도 끝까지 뛴다)
        Assert.IsFalse(End(130, 129, 3, 2, 1));
    }

    [Test]
    public void EndsAfterGraceFollowingFirstFinish()
    {
        var first = 150.0;
        Assert.IsFalse(End(first + RacePartyRules.AfterFirstFinishSeconds - 0.01, first, 8, 1, 7));
        Assert.IsTrue(End(first + RacePartyRules.AfterFirstFinishSeconds, first, 8, 1, 7));
        Assert.IsFalse(End(150, -1, 8, 0, 8), "완주자가 없으면 유예 시간으로 끝나지 않음");
    }

    [Test]
    public void Qualified()
    {
        const byte finished = (byte)RacePartyRules.EntryState.Finished;
        const byte running = (byte)RacePartyRules.EntryState.Running;
        const byte left = (byte)RacePartyRules.EntryState.Left;

        // 3명 이하: 완주 못 해도 통과, 나간 사람은 아님
        Assert.IsTrue(RacePartyRules.IsQualified(running, 0, 3));
        Assert.IsTrue(RacePartyRules.IsQualified(finished, 3, 3));
        Assert.IsFalse(RacePartyRules.IsQualified(left, 0, 2));

        // 5명 → 상위 3명
        Assert.IsTrue(RacePartyRules.IsQualified(finished, 3, 5));
        Assert.IsFalse(RacePartyRules.IsQualified(finished, 4, 5));
        Assert.IsFalse(RacePartyRules.IsQualified(running, 0, 5));
        Assert.IsFalse(RacePartyRules.IsQualified(finished, 0, 5), "순위 0 = 순위 없음");
    }

    [Test]
    public void GatePasses()
    {
        var gates = new[] { 10f, 28f, 48f, 56f };
        var next = 0;
        Assert.IsFalse(RacePartyRules.Advance(gates, 74.5f, ref next, 9.9f), "아직 첫 체크");
        Assert.AreEqual(0, next);
        Assert.IsFalse(RacePartyRules.Advance(gates, 74.5f, ref next, 30f));
        Assert.AreEqual(2, next, "한 번에 여러 개 지남");
        Assert.IsFalse(RacePartyRules.Advance(gates, 74.5f, ref next, 20f), "뒤로 가도 진행은 유지");
        Assert.AreEqual(2, next);
        Assert.IsFalse(RacePartyRules.Advance(gates, 74.5f, ref next, 74.4f));
        Assert.AreEqual(4, next);
        Assert.IsTrue(RacePartyRules.Advance(gates, 74.5f, ref next, 74.5f), "골인선 = 완주");
    }

    [Test]
    public void GateProgressFromMiddle()
    {
        var gates = new[] { 10f, 28f, 48f, 56f };
        var next = 1;
        Assert.IsFalse(RacePartyRules.Advance(gates, 74.5f, ref next, 50f));
        Assert.AreEqual(3, next);
        // 서버는 위치만 본다: 골인선 너머에 나타나면(디버그 순간이동) 남은 체크를 한 번에 지나 완주로 본다.
        Assert.IsTrue(RacePartyRules.Advance(gates, 74.5f, ref next, 80f));
    }

    [Test]
    public void PhaseAfterResults()
    {
        Assert.AreEqual(RacePartyRules.Phase.Gathering, RacePartyRules.AfterResults(true));
        Assert.AreEqual(RacePartyRules.Phase.Idle, RacePartyRules.AfterResults(false));
    }

    // ───── 052b: 판(레이스 → 버티기 → 결승) ─────

    [Test]
    public void RoundOrder()
    {
        Assert.AreEqual(RacePartyRules.Round.Survive, RacePartyRules.NextRound(RacePartyRules.Round.Race, 3));
        Assert.AreEqual(RacePartyRules.Round.Final, RacePartyRules.NextRound(RacePartyRules.Round.Survive, 1), "1명만 남아도 결승");
        Assert.IsNull(RacePartyRules.NextRound(RacePartyRules.Round.Final, 5), "결승 뒤 판 끝");
        Assert.IsNull(RacePartyRules.NextRound(RacePartyRules.Round.Race, 0), "아무도 통과 못 하면 판 끝");
    }

    [Test]
    public void FinalDoesNotEndOnQualifySpots()
    {
        // 결승 5명: 3명이 골인해도 첫 골인 20초 전이면 계속 (4·5등도 끝까지)
        Assert.IsFalse(RacePartyRules.ShouldEndRun(130, 100, 125, 5, 3, 2, final: true));
        Assert.IsTrue(RacePartyRules.ShouldEndRun(130, 100, 125, 5, 3, 2, final: false));
        Assert.IsTrue(RacePartyRules.ShouldEndRun(145, 100, 125, 5, 3, 2, final: true), "첫 골인 20초 뒤");
    }

    [Test]
    public void SurviveEnds()
    {
        Assert.IsFalse(RacePartyRules.ShouldEndSurvive(RacePartyRules.SurviveSeconds - 0.01, 2, 2));
        Assert.IsTrue(RacePartyRules.ShouldEndSurvive(RacePartyRules.SurviveSeconds, 2, 2), "90초 버팀");
        Assert.IsTrue(RacePartyRules.ShouldEndSurvive(10, 3, 0), "모두 떨어짐");
        Assert.IsFalse(RacePartyRules.ShouldEndSurvive(10, 3, 1), "3명 이하는 남은 사람이 있으면 계속");
        // 6명 → 4명 통과: 4명 남으면 끝
        Assert.IsFalse(RacePartyRules.ShouldEndSurvive(30, 6, 5));
        Assert.IsTrue(RacePartyRules.ShouldEndSurvive(30, 6, 4));
    }

    [Test]
    public void SurviveRanking()
    {
        const byte standing = (byte)RacePartyRules.EntryState.Running;
        const byte fell = (byte)RacePartyRules.EntryState.Fell;
        const byte left = (byte)RacePartyRules.EntryState.Left;
        var states = new[] { fell, standing, left, fell, standing };
        var seconds = new[] { 20f, 0f, 0f, 35f, 0f };
        var ranks = RacePartyRules.SurviveRanks(states, seconds);
        CollectionAssert.AreEqual(new byte[] { 4, 1, 0, 3, 2 }, ranks, "서 있는 사람(번호 순) → 오래 버틴 순, 나간 사람 0");

        // 6명 중 4명 통과 → 떨어진 사람도 오래 버텼으면 통과 (같은 틱에 여럿이 떨어져 남은 수가 통과 수보다 적을 때)
        Assert.IsTrue(RacePartyRules.IsQualified(fell, 4, 6));
        Assert.IsFalse(RacePartyRules.IsQualified(fell, 5, 6));
    }

    [Test]
    public void TileScheduleIsDeterministicAndKeepsSome()
    {
        var a = RacePartyRules.TileDropTimes(36, 12345);
        var b = RacePartyRules.TileDropTimes(36, 12345);
        var c = RacePartyRules.TileDropTimes(36, 777);
        CollectionAssert.AreEqual(a, b, "같은 시드 = 모든 기기에서 같은 순서");
        CollectionAssert.AreNotEqual(a, c);

        var kept = 0;
        float first = float.MaxValue, last = 0f;
        foreach (var t in a)
        {
            if (float.IsPositiveInfinity(t)) { kept++; continue; }
            first = System.Math.Min(first, t);
            last = System.Math.Max(last, t);
        }

        Assert.AreEqual(RacePartyRules.SurviveKeepTiles, kept);
        Assert.AreEqual(RacePartyRules.SurviveGraceSeconds, first, 1e-4, "첫 발판은 유예 뒤");
        Assert.AreEqual(RacePartyRules.SurviveSeconds - RacePartyRules.SurviveTailSeconds, last, 1e-3, "마지막 발판 뒤 6초 남김");
    }

    [Test]
    public void TileGapsShrink()
    {
        var times = RacePartyRules.TileDropTimes(36, 1);
        var sorted = System.Array.FindAll(times, t => !float.IsInfinity(t));
        System.Array.Sort(sorted);
        Assert.Greater(sorted[1] - sorted[0], sorted[sorted.Length - 1] - sorted[sorted.Length - 2], "처음 간격 > 마지막 간격");
    }

    [Test]
    public void TileStateWindows()
    {
        const float drop = 10f;
        Assert.AreEqual(0, RacePartyRules.TileState(drop, -1f), "버티기 전");
        Assert.AreEqual(0, RacePartyRules.TileState(drop, drop - RacePartyRules.TileWarnSeconds - 0.01f));
        Assert.AreEqual(1, RacePartyRules.TileState(drop, drop - RacePartyRules.TileWarnSeconds), "흔들림 시작");
        Assert.AreEqual(1, RacePartyRules.TileState(drop, drop - 0.01f));
        Assert.AreEqual(2, RacePartyRules.TileState(drop, drop), "사라짐");
        Assert.AreEqual(0, RacePartyRules.TileState(float.PositiveInfinity, 89f), "남는 칸");
    }

    [Test]
    public void TinyPads()
    {
        Assert.AreEqual(0, RacePartyRules.TileDropTimes(0, 1).Length);
        var few = RacePartyRules.TileDropTimes(4, 1);
        Assert.IsTrue(System.Array.TrueForAll(few, float.IsPositiveInfinity), "남길 수보다 적으면 떨어지지 않음");
    }
}
