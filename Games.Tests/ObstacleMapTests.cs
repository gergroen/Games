using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class ObstacleMapTests
{
    private static readonly ObstacleMap OneWall = new(1000, [new Obstacle(400, 400, 200, 50)]);

    [TestMethod]
    public void Generate_KeepsTheStartFree_AndLeavesRoomToPass()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            var map = ObstacleMap.Generate(new Random(seed), 2500);
            Assert.IsGreaterThanOrEqualTo(12, map.Obstacles.Count, $"Map {seed} is almost empty");
            Assert.IsTrue(map.IsFree(1250, 1250, 200), $"Start blocked on map {seed}");

            for (int i = 0; i < map.Obstacles.Count; i++)
            {
                for (int j = i + 1; j < map.Obstacles.Count; j++)
                {
                    var (a, b) = (map.Obstacles[i], map.Obstacles[j]);
                    double gapX = Math.Max(a.X, b.X) - Math.Min(a.X + a.Width, b.X + b.Width);
                    double gapY = Math.Max(a.Y, b.Y) - Math.Min(a.Y + a.Height, b.Y + b.Height);
                    Assert.IsGreaterThan(4 * BattlefieldService.TankRadius, Math.Max(gapX, gapY), $"Too narrow on map {seed}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(300, 425, 700, 425, false)] // straight through
    [DataRow(300, 300, 700, 300, true)] // above it
    [DataRow(500, 300, 500, 390, true)] // stops before it
    [DataRow(350, 380, 450, 480, false)] // cuts the corner
    public void HasLineOfSight_IsBlockedByWalls(double x1, double y1, double x2, double y2, bool expected)
    {
        Assert.AreEqual(expected, OneWall.HasLineOfSight(x1, y1, x2, y2));
        Assert.AreEqual(expected, OneWall.HasLineOfSight(x2, y2, x1, y1));
    }

    [TestMethod]
    [DataRow(390, 420)]
    [DataRow(500, 425)] // exactly in the middle
    [DataRow(599, 449)]
    public void Move_PushesATankOutOfAWall(double x, double y)
    {
        var tank = new PlayerTank { X = x, Y = y };

        OneWall.Move(tank, 0, 0, 18);

        Assert.IsTrue(OneWall.IsFree(tank.X, tank.Y, 17.99), $"Ended at {tank.X}, {tank.Y}");
    }

    [TestMethod]
    public void Move_KeepsATankInsideTheWorld()
    {
        var tank = new PlayerTank { X = 30, Y = 30 };

        OneWall.Move(tank, -500, -500, 18);

        Assert.AreEqual((18.0, 18.0), (tank.X, tank.Y));
    }
}
