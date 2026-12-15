using System.Collections.Generic;
using JobExperienceWorld.Maze;
using NUnit.Framework;

/// <summary>
/// 지시서 054a: 판마다 새 미로 지도(같은 시드 → 같은 지도, 모든 칸 연결, 방·병 자리 규칙)와 한 판 규칙(병 수·시드). Test Runner → EditMode.
/// </summary>
public class MazeRulesTests
{
    private const int Seeds = 300;

    [Test]
    public void SameSeedSameMap()
    {
        for (var seed = 1; seed <= 50; seed++)
        {
            Assert.AreEqual(new MazeGrid(seed).WallHash(), new MazeGrid(seed).WallHash(), $"시드 {seed}");
        }
    }

    [Test]
    public void SeedsMakeDifferentMaps()
    {
        var hashes = new HashSet<int>();
        for (var seed = 1; seed <= 100; seed++) hashes.Add(new MazeGrid(seed).WallHash());
        Assert.Greater(hashes.Count, 95);
    }

    [Test]
    public void EveryCellReachable()
    {
        var distance = new int[MazeGrid.Size * MazeGrid.Size];
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var grid = new MazeGrid(seed);
            grid.Distances(MazeGrid.Entrance, distance);
            for (var c = 0; c < distance.Length; c++)
            {
                Assert.AreNotEqual(int.MaxValue, distance[c], $"시드 {seed} 칸 {c}");
            }
        }
    }

    [Test]
    public void WallsMatchPathfinding()
    {
        for (var seed = 1; seed <= 60; seed++)
        {
            var grid = new MazeGrid(seed);
            for (var c = 0; c < MazeGrid.Size * MazeGrid.Size; c++)
            {
                int x = MazeGrid.X(c), z = MazeGrid.Z(c);
                if (x + 1 < MazeGrid.Size) Assert.AreEqual(!grid.IsOpen(c, c + 1), grid.VerticalWall(x + 1, z), $"시드 {seed} 칸 {c} 동쪽");
                if (z + 1 < MazeGrid.Size) Assert.AreEqual(!grid.IsOpen(c, c + MazeGrid.Size), grid.HorizontalWall(x, z + 1), $"시드 {seed} 칸 {c} 북쪽");
            }

            Assert.IsFalse(grid.HorizontalWall(MazeGrid.X(MazeGrid.Entrance), 0), "입구 틈");
            Assert.IsFalse(grid.HorizontalWall(MazeGrid.X(MazeGrid.Exit), MazeGrid.Size), "출구 틈");
        }
    }

    [Test]
    public void RoomsAreOpenAndApart()
    {
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var grid = new MazeGrid(seed);
            Assert.GreaterOrEqual(grid.Offices.Count, MazeGrid.MinOffices, $"시드 {seed} 사무실 수");
            foreach (var refuge in grid.Refuges)
            {
                Assert.IsTrue(grid.IsRefugeCenter(refuge));
                // 3×3 안쪽 벽이 모두 뚫림
                for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var c = refuge + dx + dz * MazeGrid.Size;
                    Assert.IsTrue(grid.IsRefuge(c), $"시드 {seed} 휴게실 칸 {c}");
                    if (dx < 1) Assert.IsTrue(grid.IsOpen(c, c + 1));
                    if (dz < 1) Assert.IsTrue(grid.IsOpen(c, c + MazeGrid.Size));
                }
            }

            Assert.AreNotEqual(grid.RefugeOf(grid.Refuges[0]), grid.RefugeOf(grid.Refuges[1]));
            Assert.IsFalse(grid.IsRefuge(MazeGrid.Entrance) || grid.IsOffice(MazeGrid.Entrance), "입구 칸은 복도");
            Assert.IsFalse(grid.IsRefuge(MazeGrid.Exit) || grid.IsOffice(MazeGrid.Exit), "출구 칸은 복도");
        }
    }

    [Test]
    public void JarSpotsDistinctAndFar()
    {
        var distance = new int[MazeGrid.Size * MazeGrid.Size];
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var grid = new MazeGrid(seed);
            Assert.AreEqual(MazeGrid.JarSpotCount, grid.JarSpots.Count, $"시드 {seed}");
            Assert.AreEqual(grid.JarSpots.Count, new HashSet<int>(grid.JarSpots).Count, $"시드 {seed} 겹침");
            grid.Distances(MazeGrid.Entrance, distance);
            foreach (var spot in grid.JarSpots)
            {
                Assert.IsFalse(grid.IsRefuge(spot), $"시드 {seed} 병이 휴게실에");
                Assert.AreNotEqual(MazeGrid.Exit, spot);
                Assert.GreaterOrEqual(distance[spot], 4, $"시드 {seed} 병 {spot}이 입구 가까이");
            }
        }
    }

    [TestCase(0, 3)]
    [TestCase(1, 3)]
    [TestCase(2, 4)]
    [TestCase(3, 5)]
    [TestCase(4, 6)]
    [TestCase(10, 6)]
    public void NeededJars(int players, int expected) => Assert.AreEqual(expected, MazeRunRules.NeededJars(players));

    [TestCase(3, 8, 5)]
    [TestCase(6, 8, 8)]
    [TestCase(6, 7, 7)]
    public void PlacedJars(int needed, int spots, int expected) => Assert.AreEqual(expected, MazeRunRules.PlacedJars(needed, spots));

    [Test]
    public void NextSeedNeverZeroOrSame()
    {
        var seed = 0;
        for (var i = 0; i < 1000; i++)
        {
            var next = MazeRunRules.NextSeed(seed, i);
            Assert.AreNotEqual(0, next);
            Assert.AreNotEqual(seed, next);
            Assert.GreaterOrEqual(next, 0);
            seed = next;
        }
    }
}
