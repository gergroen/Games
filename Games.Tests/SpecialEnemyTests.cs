using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class SpecialEnemyTests
{
    [TestMethod]
    public void Kamikaze_DrivesToThePlayer_AndExplodes()
    {
        var game = TestGame.Start();
        var kamikaze = game.AddTarget(300, 0, EnemyBehavior.Kamikaze);
        kamikaze.Speed = 160;

        game.Run(3);

        Assert.AreEqual(75, game.Player.Hp);
        Assert.HasCount(0, game.Enemies);
        Assert.AreEqual(0, game.Score, "The player did not destroy it");
    }

    [TestMethod]
    public void Kamikaze_ThatIsDestroyed_TakesItsNeighboursAlong()
    {
        var game = TestGame.Start();
        var kamikaze = game.AddTarget(300, 0, EnemyBehavior.Kamikaze, hp: 10);
        var neighbour = game.AddTarget(300, 60);
        var chained = game.AddTarget(300, -60, EnemyBehavior.Kamikaze, hp: 10);
        var farAway = game.AddTarget(300, 200);

        game.AddShot(Team.Player, kamikaze.X, kamikaze.Y);
        game.Update(TestGame.FrameTime, default);

        Assert.IsFalse(kamikaze.IsAlive);
        Assert.IsFalse(chained.IsAlive);
        Assert.AreEqual(60, neighbour.Hp);
        Assert.AreEqual(100, farAway.Hp);
        Assert.AreEqual(100, game.Player.Hp);
    }

    [TestMethod]
    public void MineLayer_LaysMines_ButDoesNotShoot()
    {
        var game = TestGame.Start();
        game.Player.ShieldTime = 1000;
        var layer = game.AddTarget(250, 0, EnemyBehavior.MineLayer);
        layer.Speed = 110;
        layer.FireTimer = layer.AttackTimer = 0;

        for (int i = 0; i < 600; i++)
        {
            game.Update(TestGame.FrameTime, default);
            Assert.HasCount(0, game.Projectiles);
        }

        Assert.IsGreaterThan(2, game.Mines.Count);
    }

    [TestMethod]
    public void Mine_WaitsUntilItIsArmed_AndThenHurtsThePlayer()
    {
        var game = TestGame.Start();
        game.AddTarget(-1000, 0);
        game.Mines.Add(new Mine { X = game.Player.X + 10, Y = game.Player.Y });

        game.Run(Mine.ArmTime - 0.1);
        Assert.AreEqual(100, game.Player.Hp);

        game.Run(0.2);
        Assert.AreEqual(100 - BattlefieldService.MineDamage, game.Player.Hp);
        Assert.HasCount(0, game.Mines);
    }

    [TestMethod]
    public void Mine_CanBeShot_AndHurtsTheEnemiesAroundIt()
    {
        var game = TestGame.Start();
        var enemy = game.AddTarget(300, 40);
        game.Mines.Add(new Mine { X = game.Player.X + 300, Y = game.Player.Y });

        game.AddShot(Team.Player, game.Player.X + 250, game.Player.Y, speed: 400);
        game.Run(0.5);

        Assert.HasCount(0, game.Mines);
        Assert.AreEqual(60, enemy.Hp);
        Assert.AreEqual(100, game.Player.Hp);
    }

    [TestMethod]
    [DataRow(0, 90)] // from behind
    [DataRow(1, 90)] // from behind, at an angle
    [DataRow(Math.PI / 2, 100)] // from the side
    [DataRow(Math.PI, 100)] // from the front
    public void HeavyTank_IsOnlyVulnerableFromBehind(double shotAngle, int expectedHp)
    {
        var game = TestGame.Start();
        var heavy = game.AddTarget(600, 0, EnemyBehavior.Heavy); // faces right, away from the player
        game.AddShot(Team.Player, heavy.X, heavy.Y, shotAngle);

        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual(expectedHp, heavy.Hp);
        Assert.HasCount(0, game.Projectiles);
        Assert.AreEqual(expectedHp == 100, game.HasEvent(GameEventType.ArmorHit));
    }

    [TestMethod]
    public void HeavyTank_CannotStopAMissile()
    {
        var game = TestGame.Start();
        var heavy = game.AddTarget(300, 0, EnemyBehavior.Heavy);
        heavy.Angle = Math.PI; // faces the player

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 0, false, Missile: true));
        game.Run(2);

        Assert.AreEqual(20, heavy.Hp);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(-1)]
    public void HeavyTank_CanBeBeaten_ByCirclingAroundIt(int side)
    {
        var game = TestGame.Start();
        var player = game.Player;
        var heavy = game.AddTarget(200, 0, EnemyBehavior.Heavy, hp: 120);
        (heavy.Angle, heavy.BarrelAngle, heavy.Speed, heavy.FireTimer) = (Math.PI, Math.PI, 60, 0);

        for (int i = 0; i < 60 * 25 && heavy.IsAlive; i++)
        {
            double dx = heavy.X - player.X, dy = heavy.Y - player.Y, distance = Math.Sqrt(dx * dx + dy * dy);
            double angle = Math.Atan2(dy, dx) + side * (Math.PI / 2 - Math.Clamp((distance - 110) / 40, -1, 1) * 0.8);
            game.Update(TestGame.FrameTime, new PlayerInput(Math.Cos(angle), Math.Sin(angle), dx, dy, true));
        }

        Assert.IsFalse(heavy.IsAlive);
        Assert.IsGreaterThan(50, player.Hp);
    }
}
