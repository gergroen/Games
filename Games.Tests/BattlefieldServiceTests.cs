using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class BattlefieldServiceTests
{
    private const double FrameTime = 1 / 60.0;
    private static readonly PlayerInput Idle = default;

    private static BattlefieldService StartGame(params Obstacle[] walls)
    {
        var game = new BattlefieldService(new Random(1));
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, walls));
        return game;
    }

    private static void Run(BattlefieldService game, double seconds, PlayerInput input = default)
    {
        for (double time = 0; time < seconds; time += FrameTime) game.Update(FrameTime, input);
    }

    /// <summary>Continues until a wave has started and removes its enemies' ability to interfere.</summary>
    private static void RunUntilWave(BattlefieldService game, int wave)
    {
        for (int i = 0; i < 60 * 20 && game.Wave < wave; i++)
        {
            game.Update(FrameTime, Idle);
            game.ChooseUpgrade(0);
        }
        Assert.AreEqual(wave, game.Wave);
    }

    private static EnemyTank AddEnemy(BattlefieldService game, double x, double y, int hp = 100, EnemyBehavior behavior = EnemyBehavior.Aggressive)
    {
        var enemy = new EnemyTank { Id = 1000 + game.Enemies.Count, X = x, Y = y, Hp = hp, MaxHp = 100, Speed = 100, Behavior = behavior, FireTimer = 1000 };
        game.Enemies.Add(enemy);
        return enemy;
    }

    private static Projectile AddShot(BattlefieldService game, Team owner, double x, double y)
    {
        var shot = new Projectile { X = x, Y = y, OwnerTeam = owner, RemainingRange = 1000 };
        game.Projectiles.Add(shot);
        return shot;
    }

    [TestMethod]
    public void Update_DoesNothing_BeforeTheGameStarts()
    {
        var game = new BattlefieldService(new Random(1));

        Run(game, 5, new PlayerInput(1, 0, 1, 0, true));

        Assert.AreEqual(GamePhase.Ready, game.Phase);
        Assert.AreEqual(0, game.Wave);
        Assert.HasCount(0, game.Projectiles);
    }

    [TestMethod]
    public void Pause_FreezesTheGame_UntilResume()
    {
        var game = StartGame();
        double x = game.Player.X;

        game.Pause();
        Run(game, 1, new PlayerInput(1, 0, 0, 0, true));
        Assert.AreEqual(x, game.Player.X);
        Assert.HasCount(0, game.Projectiles);

        game.Resume();
        Run(game, 1, new PlayerInput(1, 0, 0, 0, false));
        Assert.IsGreaterThan(x + 100, game.Player.X);
    }

    [TestMethod]
    public void Update_CutsOffLongFrames_SoNothingJumpsAcrossTheMap()
    {
        var game = StartGame();
        double x = game.Player.X;

        game.Update(30, new PlayerInput(1, 0, 0, 0, false));

        Assert.AreEqual(game.Player.Speed * BattlefieldService.MaxFrameTime, game.Player.X - x, 0.5);
    }

    [TestMethod]
    public void Player_IsNotFaster_WhenDrivingDiagonally()
    {
        var game = StartGame();
        double x = game.Player.X, y = game.Player.Y;

        Run(game, 1, new PlayerInput(1, 1, 0, 0, false));

        double distance = Math.Sqrt(Math.Pow(game.Player.X - x, 2) + Math.Pow(game.Player.Y - y, 2));
        Assert.AreEqual(game.Player.Speed, distance, 5);
    }

    [TestMethod]
    public void Player_KeepsMostOfItsSpeed_WhenDamaged()
    {
        var player = StartGame().Player;

        player.Hp = 1;

        Assert.IsGreaterThanOrEqualTo(player.Speed * Tank.MinSpeedFactor, player.EffectiveSpeed);
    }

    [TestMethod]
    public void Player_CannotDriveThroughAWall()
    {
        var game = StartGame(new Obstacle(1350, 1150, 50, 200));

        Run(game, 3, new PlayerInput(1, 0, 0, 0, false));

        Assert.AreEqual(1350 - Tank.DefaultRadius, game.Player.X, 0.01);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(300)]
    [DataRow(5000)]
    public void Start_GivesFullHealth_AtEveryLevel(int xp)
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(xp);

        game.Start();
        game.Player.Hp = 10;
        game.Start();

        Assert.AreEqual(xp, game.Player.Xp);
        Assert.AreEqual(PlayerProgression.MaxHp(game.Player.Level), game.Player.Hp);
        Assert.AreEqual(game.Player.MaxHp, game.Player.Hp);
    }

    [TestMethod]
    public void Shots_ThatCollide_AreBothRemoved_WhenThereAreMoreShots()
    {
        // Used to throw an exception: removing two shots made the loop read past the end of the list.
        var game = StartGame();
        var other = AddShot(game, Team.Player, 2000, 2000);
        AddShot(game, Team.Player, 500, 500);
        AddShot(game, Team.Enemy, 501, 500);

        game.Update(FrameTime, Idle);

        Assert.AreSame(other, game.Projectiles.Single());
    }

    [TestMethod]
    public void Shot_IsStoppedByAWall()
    {
        var game = StartGame(new Obstacle(1350, 1150, 50, 200));
        var enemy = AddEnemy(game, 1500, 1250);
        enemy.Speed = 0;

        for (int i = 0; i < 120; i++) game.Update(FrameTime, new PlayerInput(0, 0, 1, 0, true));

        Assert.AreEqual(100, enemy.Hp);
    }

    [TestMethod]
    public void Kill_GivesScoreAndXp_AndRemovesTheEnemy()
    {
        var game = StartGame();
        AddEnemy(game, 500, 500, hp: 10);
        AddEnemy(game, 2000, 2000);
        AddShot(game, Team.Player, 500, 500);

        game.Update(FrameTime, Idle);

        Assert.HasCount(1, game.Enemies);
        Assert.AreEqual(10, game.Player.Xp);
        Assert.IsGreaterThan(0, game.Score);
        Assert.IsTrue(game.TakeFrame().Events.Any(e => e.Type == GameEventType.Kill));
    }

    [TestMethod]
    public void Shield_HalvesTheDamage()
    {
        var game = StartGame();
        AddShot(game, Team.Enemy, game.Player.X, game.Player.Y);
        game.Update(FrameTime, Idle);
        Assert.AreEqual(90, game.Player.Hp);

        game.Player.ShieldTime = 10;
        AddShot(game, Team.Enemy, game.Player.X, game.Player.Y);
        game.Update(FrameTime, Idle);
        Assert.AreEqual(85, game.Player.Hp);
    }

    [TestMethod]
    public void Player_WithoutHealth_EndsTheGame()
    {
        var game = StartGame();
        game.Player.Hp = 5;
        AddShot(game, Team.Enemy, game.Player.X, game.Player.Y);

        game.Update(FrameTime, Idle);

        Assert.AreEqual(GamePhase.GameOver, game.Phase);
        Assert.AreEqual(0, game.Player.Hp);
        Assert.IsTrue(game.TakeFrame().Events.Any(e => e.Type == GameEventType.GameOver));
    }

    [TestMethod]
    public void Wave_OnlyEnds_WhenAllEnemiesAreGone()
    {
        var game = StartGame();
        game.Player.ShieldTime = double.MaxValue;
        RunUntilWave(game, 1);
        Assert.HasCount(Waves.EnemyCount(1), game.Enemies);

        foreach (var enemy in game.Enemies) enemy.FireTimer = 1000;
        Run(game, 20);
        Assert.HasCount(Waves.EnemyCount(1), game.Enemies, "No reinforcements during a wave");

        game.Player.Hp = 50;
        game.Enemies.Clear();
        Run(game, 0.1);
        Assert.AreEqual(1, game.Wave);
        Assert.IsGreaterThan(50, game.Player.Hp, "Clearing a wave repairs the player");

        RunUntilWave(game, 2);
        Assert.HasCount(Waves.EnemyCount(2), game.Enemies);
    }

    [TestMethod]
    [DataRow(PowerUpType.Health)]
    [DataRow(PowerUpType.Shield)]
    [DataRow(PowerUpType.FirePower)]
    [DataRow(PowerUpType.Speed)]
    [DataRow(PowerUpType.Missiles)]
    [DataRow(PowerUpType.Drone)]
    [DataRow(PowerUpType.Airstrike)]
    public void PowerUp_HasItsEffect(PowerUpType type)
    {
        var game = StartGame();
        var player = game.Player;
        player.Hp = 50;
        double speed = player.EffectiveSpeed, interval = player.EffectiveFireInterval;
        game.PowerUps.Add(new PowerUp { X = player.X, Y = player.Y, Type = type, RemainingTime = 10 });

        game.Update(FrameTime, Idle);

        Assert.HasCount(0, game.PowerUps);
        switch (type)
        {
            case PowerUpType.Health: Assert.AreEqual(80, player.Hp); break;
            case PowerUpType.Shield: Assert.IsGreaterThan(0, player.ShieldTime); break;
            case PowerUpType.FirePower: Assert.IsLessThan(interval, player.EffectiveFireInterval); break;
            case PowerUpType.Speed: Assert.IsGreaterThan(speed, player.EffectiveSpeed); break;
            case PowerUpType.Missiles: Assert.AreEqual(BattlefieldService.StartMissiles + 3, player.Missiles); break;
            case PowerUpType.Drone: Assert.HasCount(1, game.Drones); break;
            case PowerUpType.Airstrike: Assert.AreEqual(1, player.Airstrikes); break;
        }
    }

    [TestMethod]
    public void TakeFrame_ReturnsEachEventOnce()
    {
        var game = StartGame();
        game.Update(FrameTime, new PlayerInput(0, 0, 1, 0, true));

        Assert.HasCount(1, game.TakeFrame().Events);
        Assert.HasCount(0, game.TakeFrame().Events);
    }
}
