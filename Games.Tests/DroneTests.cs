using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class DroneTests
{
    private const double FrameTime = 1 / 60.0;

    private static BattlefieldService StartGameWithDrone(params Obstacle[] walls)
    {
        var game = new BattlefieldService(new Random(1));
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, walls));
        game.PowerUps.Add(new PowerUp { X = game.Player.X, Y = game.Player.Y, Type = PowerUpType.Drone, RemainingTime = 10 });
        game.Update(FrameTime, default);
        return game;
    }

    private static EnemyTank AddTarget(BattlefieldService game, double dx, double dy)
    {
        var enemy = new EnemyTank { X = game.Player.X + dx, Y = game.Player.Y + dy, Hp = 100, MaxHp = 100, Speed = 0, FireTimer = 1000 };
        game.Enemies.Add(enemy);
        return enemy;
    }

    private static void Run(BattlefieldService game, double seconds, PlayerInput input = default)
    {
        for (double time = 0; time < seconds; time += FrameTime) game.Update(FrameTime, input);
    }

    [TestMethod]
    public void Drone_ShootsAtTheNearestEnemy_ByItself()
    {
        var game = StartGameWithDrone();
        var near = AddTarget(game, 200, 0);
        var outOfRange = AddTarget(game, -600, 0);

        Run(game, 4);

        Assert.IsLessThan(80, near.Hp);
        Assert.AreEqual(100, outOfRange.Hp);
    }

    [TestMethod]
    public void Drone_DoesNotShootThroughWalls()
    {
        var game = StartGameWithDrone(new Obstacle(1380, 950, 50, 600));
        var enemy = AddTarget(game, 260, 0);

        Run(game, 4);

        Assert.AreEqual(100, enemy.Hp);
        Assert.IsFalse(game.TakeFrame().Events.Any(e => e.Type == GameEventType.DroneFire));
    }

    [TestMethod]
    public void Drone_FollowsThePlayer_AndLeavesAfterAWhile()
    {
        var game = StartGameWithDrone();
        AddTarget(game, -1000, -1000); // keeps the wave going

        Run(game, DroneAi.Duration - 1, new PlayerInput(0.3, 0, 0, 0, false));
        Assert.IsNotNull(game.Drone);
        Assert.IsNotNull(game.TakeFrame().Drone);
        double distance = Math.Sqrt(Math.Pow(game.Drone.X - game.Player.X, 2) + Math.Pow(game.Drone.Y - game.Player.Y, 2));
        Assert.IsLessThan(70, distance);

        Run(game, 1.1);
        Assert.IsNull(game.Drone);
        Assert.IsNull(game.TakeFrame().Drone);
    }

    [TestMethod]
    public void NewGame_StartsWithoutTheOldPowerUps()
    {
        var game = StartGameWithDrone();
        game.Player.Missiles = 5;

        game.Start();

        Assert.IsNull(game.Drone);
        Assert.AreEqual(BattlefieldService.StartMissiles, game.Player.Missiles);
    }
}
