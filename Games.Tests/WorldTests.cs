using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class WorldTests
{
    private static readonly PlayerInput Right = new(1, 0, 0, 0, false);

    [TestMethod]
    public void SelectedWorld_IsShownAtOnce_AndUsedForEveryNewGame()
    {
        var game = new BattlefieldService(new Random(1));
        int mapId = game.MapId;

        game.SelectWorld(World.Snow);
        Assert.AreEqual(World.Snow, game.Map.World);
        Assert.AreNotEqual(mapId, game.MapId);

        game.Start();
        Assert.AreEqual(World.Snow, game.Map.World);

        var map = game.Map;
        game.SelectWorld(World.Desert);
        Assert.AreSame(map, game.Map, "Not in the middle of a game");
        game.Start();
        Assert.AreEqual(World.Desert, game.Map.World);
    }

    [TestMethod]
    public void AfterABoss_TheBattleGoesOnInTheNextWorld()
    {
        var game = new BattlefieldService(new Random(1));
        game.SelectWorld(World.Snow);
        game.Start();

        game.SkipToWave(5);
        Assert.AreEqual(World.Snow, game.Map.World);
        game.Player.X = 300;
        game.SkipToWave(6);
        Assert.AreEqual(World.Night, game.Map.World);
        Assert.AreEqual(BattlefieldService.WorldSize / 2, game.Player.X);
        game.SkipToWave(11);
        Assert.AreEqual(World.Grassland, game.Map.World);
    }

    [TestMethod]
    public void Snow_MakesTanksSlide()
    {
        var game = TestGame.Start(new ObstacleMap(BattlefieldService.WorldSize, [], World.Snow));
        double start = game.Player.X;

        game.Run(0.2, Right);
        Assert.IsLessThan(game.Player.Speed * 0.1, game.Player.X - start, "Starts slowly");

        game.Run(2, Right);
        double released = game.Player.X;
        game.Run(2);
        Assert.IsGreaterThan(released + 30, game.Player.X, "Slides on");

        double stopped = game.Player.X;
        game.Run(1);
        Assert.AreEqual(stopped, game.Player.X, 1);
    }

    [TestMethod]
    public void Snow_DoesNotLetTanksSlideIntoWalls()
    {
        var game = TestGame.Start(new ObstacleMap(BattlefieldService.WorldSize, [new Obstacle(1400, 1000, 50, 500)], World.Snow));

        game.Run(3, Right);
        Assert.AreEqual(1400 - Tank.DefaultRadius, game.Player.X, 0.01);
        Assert.AreEqual(0, game.Player.VelocityX, 0.01);
    }

    [TestMethod]
    public void OtherWorlds_StopTanksAtOnce()
    {
        var game = TestGame.Start();
        game.Run(1, Right);
        double x = game.Player.X;

        game.Run(1);

        Assert.AreEqual(x, game.Player.X);
    }

    [TestMethod]
    public void SoftSand_SlowsTanksDown()
    {
        var game = TestGame.Start(new ObstacleMap(BattlefieldService.WorldSize, [], World.Desert, [new SandPit(1250, 1250, 300)]));

        game.Run(1, Right);

        Assert.AreEqual(1250 + game.Player.Speed * ObstacleMap.SandSpeedFactor, game.Player.X, 3);
    }

    [TestMethod]
    public void OnlyTheDesert_HasSandPits_AndNoneWhereThePlayerStarts()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            foreach (var world in Enum.GetValues<World>())
            {
                var map = ObstacleMap.Generate(new Random(seed), BattlefieldService.WorldSize, world);
                Assert.AreEqual(world == World.Desert, map.SandPits.Count > 5);
                Assert.IsFalse(map.IsInSand(BattlefieldService.WorldSize / 2, BattlefieldService.WorldSize / 2));
            }
        }
    }
}
