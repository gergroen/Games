using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class MissileTests
{
    private const double FrameTime = 1 / 60.0;
    private static readonly PlayerInput Launch = new(0, 0, 1, 0, false, Missile: true); // aims to the right

    private static BattlefieldService StartGame(params Obstacle[] walls)
    {
        var game = new BattlefieldService(new Random(1));
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, walls));
        return game;
    }

    /// <summary>Adds a tank that stands still and does not shoot, relative to the player.</summary>
    private static EnemyTank AddTarget(BattlefieldService game, double dx, double dy, int hp = 100)
    {
        var enemy = new EnemyTank { X = game.Player.X + dx, Y = game.Player.Y + dy, Hp = hp, MaxHp = 100, Speed = 0, FireTimer = 1000 };
        game.Enemies.Add(enemy);
        return enemy;
    }

    private static void Run(BattlefieldService game, double seconds)
    {
        for (double time = 0; time < seconds; time += FrameTime) game.Update(FrameTime, default);
    }

    [TestMethod]
    [DataRow(300, 0)]
    [DataRow(250, 200)] // beside the aim: the missile has to steer
    [DataRow(80, -60)] // close by
    [DataRow(-200, 30)] // behind the player
    public void Missile_FindsItsTarget(double dx, double dy)
    {
        var game = StartGame();
        var enemy = AddTarget(game, dx, dy);

        game.Update(FrameTime, Launch);
        Assert.AreEqual(BattlefieldService.StartMissiles - 1, game.Player.Missiles);
        Run(game, 3);

        Assert.AreEqual(20, enemy.Hp);
    }

    [TestMethod]
    public void Missile_ChoosesTheEnemyThatThePlayerAimsAt()
    {
        var game = StartGame();
        var closer = AddTarget(game, 0, 200);
        var aimedAt = AddTarget(game, 350, 0);

        game.Update(FrameTime, Launch);
        Run(game, 3);

        Assert.AreEqual(100, closer.Hp);
        Assert.IsLessThan(100, aimedAt.Hp);
    }

    [TestMethod]
    public void Missile_ChoosesANewTarget_WhenTheFirstIsAlreadyDestroyed()
    {
        var game = StartGame();
        var first = AddTarget(game, 400, 0);
        var second = AddTarget(game, 450, 180);

        game.Update(FrameTime, Launch);
        Run(game, 0.3);
        first.Hp = 0;
        Run(game, 3);

        Assert.AreEqual(20, second.Hp);
    }

    [TestMethod]
    public void Missiles_AreLimited_AndNotWasted()
    {
        var game = StartGame();
        game.Update(FrameTime, Launch);
        Assert.AreEqual(1, game.Player.Missiles, "Nothing to shoot at");

        AddTarget(game, 300, 0, hp: 1000);
        for (int i = 0; i < 120; i++) game.Update(FrameTime, Launch);

        Assert.AreEqual(0, game.Player.Missiles);
        Assert.AreEqual(1, game.TakeFrame().Events.Count(e => e.Type == GameEventType.MissileFire));
    }

    [TestMethod]
    public void Missiles_HaveAMaximum()
    {
        var game = StartGame();
        for (int i = 0; i < 4; i++) game.PowerUps.Add(new PowerUp { X = game.Player.X, Y = game.Player.Y, Type = PowerUpType.Missiles, RemainingTime = 10 });

        game.Update(FrameTime, default);

        Assert.AreEqual(BattlefieldService.MaxMissiles, game.Player.Missiles);
    }

    [TestMethod]
    public void Explosion_AlsoDamagesTanksAroundTheTarget_ButNotBehindAWall()
    {
        var game = StartGame(new Obstacle(1520, 1200, 10, 200));
        var target = AddTarget(game, 240, 0); // x = 1490
        var besideIt = AddTarget(game, 240, 60);
        var behindTheWall = AddTarget(game, 305, 0); // x = 1555
        var farAway = AddTarget(game, 240, 200);

        game.Update(FrameTime, Launch);
        Run(game, 2);

        Assert.AreEqual(20, target.Hp);
        Assert.AreEqual(60, besideIt.Hp);
        Assert.AreEqual(100, behindTheWall.Hp);
        Assert.AreEqual(100, farAway.Hp);
    }

    [TestMethod]
    public void Missile_ExplodesAgainstAWall()
    {
        var game = StartGame(new Obstacle(1400, 1100, 50, 300));
        var enemy = AddTarget(game, 400, 0);

        game.Update(FrameTime, Launch);
        Run(game, 2);

        Assert.AreEqual(100, enemy.Hp);
        Assert.HasCount(0, game.Projectiles);
        Assert.IsTrue(game.TakeFrame().Events.Any(e => e.Type == GameEventType.Explosion));
    }
}
