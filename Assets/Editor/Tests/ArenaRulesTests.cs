using System.Collections.Generic;
using JobExperienceWorld.Paint;
using NUnit.Framework;

/// <summary>
/// 지시서 053a: 물감 아레나 순위·물감 폭풍 구간·결과 칭호의 경계값. Test Runner → EditMode.
/// </summary>
public class ArenaRulesTests
{
    [TestCase(300f, false)]
    [TestCase(60.01f, false)]
    [TestCase(60f, true)]
    [TestCase(59.9f, true)]
    [TestCase(0.01f, true)]
    [TestCase(0f, false)] // 끝난 뒤는 폭풍 아님
    public void Storm_LastMinuteOnly(float remaining, bool expected)
    {
        Assert.AreEqual(expected, ArenaRules.IsStorm(true, remaining));
    }

    [Test]
    public void Storm_NotOutsidePlaying()
    {
        Assert.IsFalse(ArenaRules.IsStorm(false, 30f));
        Assert.IsFalse(ArenaRules.IsStormNotice(false, 59f));
    }

    [TestCase(60f, true)]
    [TestCase(57.01f, true)]
    [TestCase(57f, false)]
    [TestCase(61f, false)]
    public void StormNotice_FirstThreeSeconds(float remaining, bool expected)
    {
        Assert.AreEqual(expected, ArenaRules.IsStormNotice(true, remaining));
    }

    [Test]
    public void Rank_CountsStrictlyBiggerColors()
    {
        var counts = new List<int> { 50, 200, 0, 120 };
        Assert.AreEqual(3, ArenaRules.Rank(counts, 0, out var gap));
        Assert.AreEqual(150, gap, "1위와의 차이");
        Assert.AreEqual(1, ArenaRules.Rank(counts, 1, out gap));
        Assert.AreEqual(80, gap, "1위면 2위와의 차이");
        Assert.AreEqual(2, ArenaRules.Rank(counts, 3, out gap));
        Assert.AreEqual(80, gap);
    }

    [Test]
    public void Rank_TieSharesRank()
    {
        var counts = new List<int> { 100, 100, 30 };
        Assert.AreEqual(1, ArenaRules.Rank(counts, 0, out var gap));
        Assert.AreEqual(0, gap);
        Assert.AreEqual(1, ArenaRules.Rank(counts, 1, out _));
        Assert.AreEqual(3, ArenaRules.Rank(counts, 2, out _));
    }

    [Test]
    public void Rank_NoneWhenNothingPainted()
    {
        var counts = new List<int> { 0, 40 };
        Assert.AreEqual(0, ArenaRules.Rank(counts, 0, out _));
        Assert.AreEqual(0, ArenaRules.Rank(counts, 5, out _), "범위 밖 색");
        Assert.AreEqual(0, ArenaRules.Rank(null, 0, out _));
        Assert.AreEqual("", ArenaRules.RankText(counts, 0, 1000));
    }

    [Test]
    public void RankText_Formats()
    {
        var counts = new List<int> { 50, 200, 0 };
        Assert.AreEqual("2위 · 1위와 −15.0%", ArenaRules.RankText(counts, 0, 1000));
        Assert.AreEqual("1위 · 2위와 +15.0%", ArenaRules.RankText(counts, 1, 1000));
        Assert.AreEqual("1위", ArenaRules.RankText(new List<int> { 0, 30 }, 1, 1000), "혼자 칠했으면 차이 없음");
    }

    [Test]
    public void Pick_HighestThenLowestId()
    {
        var entries = new List<ArenaRules.Entry>
        {
            new ArenaRules.Entry(5, 300, 2, 40),
            new ArenaRules.Entry(2, 300, 4, 0),
            new ArenaRules.Entry(9, 100, 4, 90),
        };
        Assert.AreEqual(1, ArenaRules.Pick(entries, ArenaRules.Title.Painter), "같으면 접속 번호가 작은 사람");
        Assert.AreEqual(1, ArenaRules.Pick(entries, ArenaRules.Title.Downs));
        Assert.AreEqual(2, ArenaRules.Pick(entries, ArenaRules.Title.Storm));
    }

    [Test]
    public void Pick_NoneWhenAllZero()
    {
        var entries = new List<ArenaRules.Entry> { new ArenaRules.Entry(1, 0, 0, 0), new ArenaRules.Entry(2, 10, 0, 0) };
        Assert.AreEqual(-1, ArenaRules.Pick(entries, ArenaRules.Title.Downs));
        Assert.AreEqual(-1, ArenaRules.Pick(entries, ArenaRules.Title.Storm));
        Assert.AreEqual(1, ArenaRules.Pick(entries, ArenaRules.Title.Painter));
        Assert.AreEqual(-1, ArenaRules.Pick(new List<ArenaRules.Entry>(), ArenaRules.Title.Painter));
    }

    [Test]
    public void PickAll_OneTitlePerPerson()
    {
        // 0번이 모든 값에서 1위 → 칠하기왕만 받고, 다운왕·막판왕은 다음 사람에게
        var entries = new List<ArenaRules.Entry>
        {
            new ArenaRules.Entry(1, 900, 5, 300),
            new ArenaRules.Entry(2, 400, 3, 100),
            new ArenaRules.Entry(3, 200, 0, 200),
        };
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, ArenaRules.PickAll(entries));
    }

    [Test]
    public void PickAll_NoOneLeftMeansNoTitle()
    {
        // 다운시킨 사람이 칠하기왕뿐이면 다운왕은 없음, 혼자면 칭호 하나
        var entries = new List<ArenaRules.Entry> { new ArenaRules.Entry(1, 500, 2, 50), new ArenaRules.Entry(2, 100, 0, 0) };
        CollectionAssert.AreEqual(new[] { 0, -1, -1 }, ArenaRules.PickAll(entries));
        CollectionAssert.AreEqual(new[] { 0, -1, -1 }, ArenaRules.PickAll(new List<ArenaRules.Entry> { new ArenaRules.Entry(3, 50, 1, 5) }));
        CollectionAssert.AreEqual(new[] { -1, -1, -1 }, ArenaRules.PickAll(new List<ArenaRules.Entry>()));
    }
}
