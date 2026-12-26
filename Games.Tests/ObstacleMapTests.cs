using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class ObstacleMapTests
{
    private static readonly ObstacleMap OneWall = new(1000, [new Obstacle(400, 400, 200, 50)]);
    private static readonly ObstacleMap OneRock = new(1000, [Obstacle.Round(ObstacleKind.Rock, 500, 500, 50)]);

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
    [DataRow(300, 500, 700, 500, false)] // straight through
    [DataRow(300, 451, 700, 451, false)] // just touches it
    [DataRow(300, 449, 700, 449, true)] // above it
    [DataRow(440, 560, 480, 560, true)]
    [DataRow(420, 480, 480, 420, true)] // cuts the corner of the square around it
    [DataRow(300, 500, 440, 500, true)] // stops before it
    public void HasLineOfSight_FollowsTheShapeOfARoundObstacle(double x1, double y1, double x2, double y2, bool expected)
    {
        Assert.AreEqual(expected, OneRock.HasLineOfSight(x1, y1, x2, y2));
        Assert.AreEqual(expected, OneRock.HasLineOfSight(x2, y2, x1, y1));
    }

    [TestMethod]
    public void Water_StopsTanks_ButNotShots()
    {
        var map = new ObstacleMap(1000, [Obstacle.Round(ObstacleKind.Water, 500, 500, 50)]);

        Assert.IsFalse(map.IsFree(500, 500, Tank.DefaultRadius));
        Assert.IsFalse(map.StopsShot(500, 500));
        Assert.IsTrue(map.HasLineOfSight(300, 500, 700, 500));
    }

    [TestMethod]
    [DataRow(500, 440)]
    [DataRow(500, 500)] // exactly in the middle
    [DataRow(540, 530)]
    public void Move_PushesATankOutOfARoundObstacle(double x, double y)
    {
        var tank = new PlayerTank { X = x, Y = y };

        Assert.IsFalse(OneRock.Move(tank, 0, 0));

        double distance = Math.Sqrt(Math.Pow(tank.X - 500, 2) + Math.Pow(tank.Y - 500, 2));
        Assert.AreEqual(50 + Tank.DefaultRadius, distance, 0.01);
        Assert.IsTrue(OneRock.Move(tank, tank.X - 500, tank.Y - 500), "Nothing in the way when it drives off");
    }

    [TestMethod]
    public void Move_KeepsATankOutOfTwoObstacles_ThatTouchEachOther()
    {
        var map = new ObstacleMap(1000, [Obstacle.Round(ObstacleKind.Water, 500, 500, 90), Obstacle.Round(ObstacleKind.Tree, 586, 500, 13)]);
        for (double angle = -1; angle < 1; angle += 0.01)
        {
            var tank = new PlayerTank { X = 500 + Math.Cos(angle) * 115, Y = 500 + Math.Sin(angle) * 115 };
            for (int i = 0; i < 20; i++) map.Move(tank, -Math.Cos(angle) * 5, -Math.Sin(angle) * 5);
            Assert.IsTrue(map.IsFree(tank.X, tank.Y, Tank.DefaultRadius - 0.1), $"Ended at {tank.X}, {tank.Y}");
        }
    }

    [TestMethod]
    [DataRow(449, 500, 452, 500, 180)] // straight back
    [DataRow(461, 464, 464.5, 464, -90)] // from the left against the upper left side: up
    [DataRow(461, 536, 464.5, 536, 90)] // and against the lower left side: down
    public void Bounce_FollowsTheShapeOfARoundObstacle(double x1, double y1, double x2, double y2, double expected)
    {
        double angle = OneRock.Bounce(x1, y1, x2, y2) * 180 / Math.PI;

        Assert.AreEqual(0, Math.IEEERemainder(angle - expected, 360), 5, $"Went to {angle}");
    }

    [TestMethod]
    [DataRow(390, 420)]
    [DataRow(500, 425)] // exactly in the middle
    [DataRow(599, 449)]
    public void Move_PushesATankOutOfAWall(double x, double y)
    {
        var tank = new PlayerTank { X = x, Y = y };

        OneWall.Move(tank, 0, 0);

        Assert.IsTrue(OneWall.IsFree(tank.X, tank.Y, 17.99), $"Ended at {tank.X}, {tank.Y}");
    }

    [TestMethod]
    public void Move_KeepsATankInsideTheWorld()
    {
        var tank = new PlayerTank { X = 30, Y = 30 };

        OneWall.Move(tank, -500, -500);

        Assert.AreEqual((18.0, 18.0), (tank.X, tank.Y));
    }
}
