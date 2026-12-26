using System.Text.Json;
using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class AirstrikeTests
{
    private const double FlightTime = 8;

    private static readonly PlayerInput Call = new(0, 0, 1, 0, false, Airstrike: true);

    private static BattlefieldService StartGame(params Obstacle[] walls)
    {
        var game = TestGame.Start(walls);
        game.Player.Airstrikes = 1;
        return game;
    }

    [TestMethod]
    public void Jets_FlyOverInFormation_AndLeave()
    {
        var game = StartGame();
        game.AddTarget(500, 0, hp: 100_000);

        game.Update(TestGame.FrameTime, Call);

        Assert.AreEqual(0, game.Player.Airstrikes);
        Assert.HasCount(3, game.Jets);
        var (leader, left, right) = (game.Jets[0], game.Jets[1], game.Jets[2]);
        Assert.IsTrue(leader.X < game.Player.X - 1000, "They come from behind the player, outside the screen");
        Assert.IsTrue(left.X < leader.X && right.X < leader.X, "The leader flies in front");
        Assert.AreEqual(leader.Y, (left.Y + right.Y) / 2, 0.01);
        Assert.HasCount(3, game.TakeFrame().Jets);

        game.Run(2.2);
        Assert.IsTrue(leader.X > game.Player.X && Math.Abs(leader.Y - game.Player.Y) < 1, "They fly over the player");

        game.Run(FlightTime);
        Assert.HasCount(0, game.Jets);
    }

    [TestMethod]
    public void Jets_AttackWithMissilesAndGuns()
    {
        var game = StartGame();
        game.AddTarget(500, 0, hp: 100_000);
        game.Update(TestGame.FrameTime, Call);

        int missiles = 0, shells = 0;
        for (double time = 0; time < FlightTime; time += TestGame.FrameTime)
        {
            game.Update(TestGame.FrameTime, default);
            var events = game.TakeFrame().Events;
            missiles += events.Count(e => e.Type == GameEventType.MissileFire);
            shells += events.Count(e => e.Type == GameEventType.JetFire);
        }

        Assert.AreEqual(6, missiles);
        Assert.IsGreaterThan(10, shells);
    }

    [TestMethod]
    public void Missiles_SpreadOverTheEnemies()
    {
        var game = StartGame();
        for (int i = 0; i < 3; i++) game.AddTarget(500, 100 * (i - 1), hp: 100_000);
        game.Update(TestGame.FrameTime, Call);

        for (int i = 0; i < 600 && game.Projectiles.Count(p => p.IsMissile) < 3; i++) game.Update(TestGame.FrameTime, default);

        var missiles = game.Projectiles.Where(p => p.IsMissile).ToList();
        Assert.HasCount(3, missiles);
        Assert.HasCount(3, missiles.Select(m => m.Target).Distinct().ToList(), "Each missile has another target");
    }

    [TestMethod]
    [DataRow(EnemyBehavior.Aggressive)]
    [DataRow(EnemyBehavior.Heavy)]
    public void Jets_HitEnemies_BehindWallsAndArmor(EnemyBehavior behavior)
    {
        double center = BattlefieldService.WorldSize / 2;
        var game = StartGame(new Obstacle(center + 300, center - 300, 60, 600));
        var enemy = game.AddTarget(450, 0, behavior, hp: 200);
        enemy.Angle = Math.PI; // its thick armor towards the jets

        game.Update(TestGame.FrameTime, Call);
        game.Run(4);

        Assert.IsFalse(enemy.IsAlive);
    }

    [TestMethod]
    public void Guns_GoThroughTheTopArmor()
    {
        var game = StartGame();
        var heavy = game.AddTarget(100, 0, EnemyBehavior.Heavy);
        heavy.Angle = Math.PI;
        var shot = game.AddShot(Team.Player, heavy.X, heavy.Y);
        shot.IsFromAir = true;

        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual(90, heavy.Hp);
    }

    [TestMethod]
    public void Jets_DoNotHurtThePlayer_OrSetOffMines()
    {
        var game = StartGame();
        game.AddTarget(60, 0);
        game.AddTarget(0, -60);
        game.Mines.Add(new Mine { X = game.Player.X - 45, Y = game.Player.Y });
        game.AddTarget(800, 0, hp: 100_000); // keeps the wave going

        game.Update(TestGame.FrameTime, Call);
        game.Run(4);

        Assert.HasCount(1, game.Enemies);
        Assert.HasCount(1, game.Mines);
        Assert.AreEqual(game.Player.MaxHp, game.Player.Hp);
    }

    [TestMethod]
    public void Airstrike_IsNotWasted()
    {
        var game = StartGame();
        game.Player.Airstrikes = 2;

        game.Update(TestGame.FrameTime, Call);
        Assert.AreEqual(2, game.Player.Airstrikes, "There are no enemies");

        game.AddTarget(500, 0, hp: 100_000);
        game.Update(TestGame.FrameTime, Call);
        game.Update(TestGame.FrameTime, Call);
        Assert.AreEqual(1, game.Player.Airstrikes, "The jets are already on their way");
        Assert.HasCount(3, game.Jets);
    }

    [TestMethod]
    public void PowerUps_GiveAtMostTwoAirstrikes_ThatStayAvailable()
    {
        var game = StartGame();
        for (int i = 0; i < 3; i++)
        {
            game.PowerUps.Add(new PowerUp { X = game.Player.X, Y = game.Player.Y, Type = PowerUpType.Airstrike, RemainingTime = 10 });
            game.Update(TestGame.FrameTime, default);
        }
        Assert.AreEqual(BattlefieldService.MaxAirstrikes, game.Player.Airstrikes);
        Assert.AreEqual("Airstrike ready", game.Banner);

        game.SkipToWave(3);
        Assert.AreEqual(BattlefieldService.MaxAirstrikes, game.Player.Airstrikes);
    }

    [TestMethod]
    public void Input_FromJavaScript_CallsTheAirstrike()
    {
        const string json = """{"moveX":0,"moveY":0,"aimX":1,"aimY":0,"fire":false,"missile":false,"airstrike":true}""";

        Assert.AreEqual(Call, JsonSerializer.Deserialize<PlayerInput>(json, JsonSerializerOptions.Web));
    }

    [TestMethod]
    public void Jets_DoNotFollowThePlayer_ToTheNextBattlefield()
    {
        var game = StartGame();
        game.AddTarget(500, 0, hp: 100_000);
        game.Update(TestGame.FrameTime, Call);

        game.Start();

        Assert.HasCount(0, game.Jets);
        Assert.AreEqual(0, game.Player.Airstrikes);
    }
}
