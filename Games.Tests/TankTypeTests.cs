using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class TankTypeTests
{
    private const int EveryLevel = 1_000_000;

    /// <summary>Starts a game with a tank, as a player who has all of them but only the bonuses of the given level.</summary>
    private static BattlefieldService StartWith(TankKind kind, params Obstacle[] walls)
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(EveryLevel, 100);
        game.SelectTank(kind);
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, walls));
        Assert.AreEqual(kind, game.Player.Type.Kind);
        return game;
    }

    private static PlayerTank Standard => StartWith(TankKind.Standard).Player;

    // --- Getting and choosing a tank ---

    [TestMethod]
    [DataRow(1, 0, "Standard")]
    [DataRow(4, 5, "Standard")]
    [DataRow(5, 0, "Standard, Scout")]
    [DataRow(5, 6, "Standard, Scout, Launcher")]
    [DataRow(15, 10, "Standard, Scout, Launcher, Carrier")]
    [DataRow(1, 21, "Standard, Launcher, Bastion, Mortar")]
    [DataRow(25, 21, "Standard, Scout, Launcher, Bastion, Carrier, Mortar, Ghost")]
    public void Tanks_AreUnlocked_ByLevelAndWave(int level, int bestWave, string expected)
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(PlayerProgression.XpForLevel(level), bestWave);

        Assert.AreEqual(expected, string.Join(", ", TankType.All.Where(game.IsUnlocked).Select(t => t.Name)));
    }

    [TestMethod]
    public void EveryTank_IsInTheOrderOfItsNumber_AndExplainsItself()
    {
        // The number of a tank in a frame is its place in the list of names
        CollectionAssert.AreEqual(Enum.GetValues<TankKind>(), TankType.All.Select(t => t.Kind).ToArray());
        foreach (var tank in TankType.All)
        {
            Assert.AreNotEqual("", tank.Description);
            Assert.AreEqual(tank.Kind == TankKind.Standard, tank.IsUnlocked(1, 0), tank.Name);
        }
        Assert.AreEqual("Reach level 5", TankType.Of(TankKind.Scout).Goal);
        Assert.AreEqual("Reach wave 6", TankType.Of(TankKind.Launcher).Goal);
    }

    [TestMethod]
    public void LockedTank_CannotBeChosen()
    {
        var game = new BattlefieldService(new Random(1));

        game.SelectTank(TankKind.Ghost);
        game.Start();

        Assert.AreEqual(TankKind.Standard, game.Player.Type.Kind);
    }

    [TestMethod]
    public void ChosenTank_IsForTheNextGame()
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(EveryLevel);
        game.SelectTank(TankKind.Scout);
        Assert.AreEqual(TankKind.Scout, game.Player.Type.Kind, "The menu already shows it");

        game.Start();
        game.SelectTank(TankKind.Ghost);
        Assert.AreEqual(TankKind.Scout, game.Player.Type.Kind);

        game.Start();
        Assert.AreEqual(TankKind.Ghost, game.Player.Type.Kind);
        Assert.AreEqual(TankKind.Ghost, game.TakeFrame().Player.OwnKind);
    }

    [TestMethod]
    public void NewTank_IsAnnounced_AfterTheMessageOfTheLevel()
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(PlayerProgression.XpForLevel(5) - 1);
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, []));
        game.AddTarget(-1000, 0); // keeps the wave going
        var enemy = game.AddTarget(300, 0, hp: 1);
        game.AddShot(Team.Player, enemy.X, enemy.Y);

        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual("Level 5!", game.Banner);
        Assert.AreEqual(TankKind.Scout, game.NewTanks.Single().Kind);
        game.Run(2.1);
        Assert.AreEqual("New tank: Scout", game.Banner);
        game.Run(4.1);
        Assert.AreEqual("", game.Banner);

        game.Start();
        Assert.IsEmpty(game.NewTanks);
    }

    [TestMethod]
    public void NewTank_IsAnnouncedAgain_WhenAnotherMessageCameInBetween()
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(PlayerProgression.XpForLevel(5) - 1);
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, []));
        game.SkipToWave(5);
        game.Enemies.Clear();
        var last = game.AddTarget(300, 0, hp: 1);
        game.AddShot(Team.Player, last.X, last.Y);
        game.Update(TestGame.FrameTime, default);
        Assert.AreEqual(TankKind.Scout, game.NewTanks.Single().Kind);

        // The next wave brings a tank as well, and its own message
        game.SkipToWave(6);
        game.Player.ShieldTime = 1000;
        Assert.StartsWith("Wave 6", game.Banner);
        for (int i = 0; i < 600 && !game.Banner.StartsWith("New"); i++) game.Update(TestGame.FrameTime, default);

        Assert.AreEqual("New tank: Scout and Launcher", game.Banner);
    }

    [TestMethod]
    public void NewTank_ComesWithAWave_ButOnlyOnce()
    {
        var game = TestGame.Start();
        game.SkipToWave(5);
        Assert.IsFalse(game.NewTanks.Any(t => t.Wave > 0));
        game.SkipToWave(6);
        Assert.AreEqual(1, game.NewTanks.Count(t => t.Kind == TankKind.Launcher));
        Assert.AreEqual(6, game.BestWave);

        game.Start();
        game.SkipToWave(6);
        Assert.IsFalse(game.NewTanks.Any(t => t.Kind == TankKind.Launcher));
    }

    [TestMethod]
    public void TanksFromEarlierVisits_AreNotAnnounced()
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(PlayerProgression.XpForLevel(16), 12);
        game.Start();

        game.SkipToWave(7);

        Assert.IsEmpty(game.NewTanks);
        Assert.AreEqual(12, game.BestWave);
    }

    // --- What the tanks can do ---

    [TestMethod]
    [DataRow(TankKind.Scout, 0.75, 1.25)]
    [DataRow(TankKind.Bastion, 1.3, 0.8)]
    [DataRow(TankKind.Ghost, 0.7, 1.0)]
    public void HealthAndSpeed_AreDifferent(TankKind kind, double health, double speed)
    {
        var player = StartWith(kind).Player;

        Assert.AreEqual(Standard.MaxHp * health, player.MaxHp, 0.51);
        Assert.AreEqual(player.MaxHp, player.Hp);
        Assert.AreEqual(Standard.EffectiveSpeed * speed, player.EffectiveSpeed, 0.01);
    }

    [TestMethod]
    [DataRow(TankKind.Launcher)]
    [DataRow(TankKind.Carrier)]
    [DataRow(TankKind.Mortar)]
    public void AnotherGun_DoesNotChangeTheDrones(TankKind kind)
    {
        var player = StartWith(kind).Player;

        Assert.AreNotEqual(Standard.ShellDamage, player.ShellDamage);
        Assert.AreEqual(Standard.DroneDamage, player.DroneDamage);
        Assert.AreEqual(Standard.DroneFireInterval, player.DroneFireInterval);
    }

    [TestMethod]
    public void Launcher_HasMoreMissiles()
    {
        var game = StartWith(TankKind.Launcher);
        Assert.AreEqual(BattlefieldService.StartMissiles + 2, game.Player.Missiles);

        game.SkipToWave(1);

        Assert.AreEqual(BattlefieldService.StartMissiles + 3, game.Player.Missiles);
    }

    [TestMethod]
    public void Carrier_StartsEveryWaveWithADrone_ButNotWithASecondOne()
    {
        var game = StartWith(TankKind.Carrier);
        Assert.IsEmpty(game.Drones);

        game.SkipToWave(1);
        Assert.HasCount(1, game.Drones);
        game.Drones.Clear();
        game.AddTarget(-1000, 0);
        game.Run(1);
        Assert.IsEmpty(game.Drones);

        for (int wave = 2; wave <= 4; wave++)
        {
            game.SkipToWave(wave);
            Assert.IsNotEmpty(game.Drones);
        }
    }

    [TestMethod]
    [DataRow(TankKind.Bastion, true)]
    [DataRow(TankKind.Standard, false)]
    public void Bastion_RamsAnEnemy(TankKind kind, bool isDamaged)
    {
        var game = StartWith(kind);
        var enemy = game.AddTarget(80, 0, hp: 1000);

        game.Run(0.5, new PlayerInput(1, 0, 0, 0, false));

        Assert.AreEqual(isDamaged ? 1000 - game.Player.Type.RamDamage : 1000, enemy.Hp);
    }

    [TestMethod]
    public void Bastion_DoesNothing_WhenItStandsStillOrDrivesAway()
    {
        var game = StartWith(TankKind.Bastion);
        var enemy = game.AddTarget(42, 0);

        game.Update(TestGame.FrameTime, default);
        game.Run(0.5, new PlayerInput(-1, 0, 0, 0, false));

        Assert.AreEqual(100, enemy.Hp);
    }

    [TestMethod]
    public void Mortar_AlsoDamagesTheEnemiesAroundItsTarget()
    {
        var game = StartWith(TankKind.Mortar);
        var target = game.AddTarget(200, 0, hp: 100);
        var neighbour = game.AddTarget(200, 55, hp: 100);
        var farAway = game.AddTarget(200, -120, hp: 100);

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 0, true));
        int damage = game.Projectiles.Single().Damage;
        game.Run(0.6);

        Assert.AreEqual(100 - damage, target.Hp);
        Assert.AreEqual(100 - damage / 2, neighbour.Hp);
        Assert.AreEqual(100, farAway.Hp);
        Assert.IsTrue(game.HasEvent(GameEventType.Blast));
    }

    [TestMethod]
    public void MortarShell_ExplodesAgainstAWall()
    {
        var game = StartWith(TankKind.Mortar, new Obstacle(1450, 1200, 50, 100));
        var beside = game.AddTarget(180, -80, hp: 100); // next to the place where the shell comes down
        var behind = game.AddTarget(270, 0, hp: 100);

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 0, true));
        game.Run(0.6);

        Assert.IsTrue(game.HasEvent(GameEventType.Blast));
        Assert.IsEmpty(game.Projectiles);
        Assert.AreEqual(100, behind.Hp, "The wall gives cover");
        Assert.AreEqual(100, beside.Hp, "Too far away");
    }

    [TestMethod]
    public void MortarShell_IsNotStoppedByAShot_AndItsBlastGoesThroughArmor()
    {
        var game = StartWith(TankKind.Mortar);
        var heavy = game.AddTarget(200, 0, EnemyBehavior.Heavy, hp: 100);
        heavy.Angle = heavy.BarrelAngle = Math.PI; // faces the player
        game.AddShot(Team.Enemy, game.Player.X + 100, game.Player.Y);

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 0, true));
        int damage = game.Projectiles.Single(p => p.OwnerTeam == Team.Player).Damage;
        game.Run(0.6);

        Assert.AreEqual(100 - damage / 2, heavy.Hp);
    }

    [TestMethod]
    public void Ghost_DisappearsAfterAHit_AndNotAgainRightAway()
    {
        var game = StartWith(TankKind.Ghost);
        game.AddTarget(-1000, 0); // keeps the wave going

        HitPlayer(game);
        Assert.IsTrue(game.Player.IsHidden);
        Assert.IsTrue(game.TakeFrame().Player.Cloaked);

        game.Run(game.Player.Type.HideTime + 0.1);
        Assert.IsFalse(game.Player.IsHidden);
        HitPlayer(game);
        Assert.IsFalse(game.Player.IsHidden);

        game.Run(6);
        HitPlayer(game);
        Assert.IsTrue(game.Player.IsHidden);
    }

    [TestMethod]
    public void OtherTanks_StayVisibleAfterAHit()
    {
        var game = StartWith(TankKind.Standard);

        HitPlayer(game);

        Assert.IsFalse(game.Player.IsHidden);
    }

    [TestMethod]
    public void Enemies_LookForAGhost_WhereTheySawItLast()
    {
        var game = StartWith(TankKind.Ghost);
        var enemy = game.AddTarget(240, 0);
        enemy.Speed = 90;
        enemy.FireTimer = 0;
        var (x, y) = (game.Player.X, game.Player.Y);
        game.Player.Hide(3);

        game.Run(2.9, new PlayerInput(0, -1, 0, 0, false));

        Assert.AreEqual((x, y), game.Player.SeenAt);
        Assert.IsFalse(game.HasEvent(GameEventType.EnemyFire));
        Assert.IsLessThan(70, Math.Abs(enemy.X - x));
        Assert.IsLessThan(30, Math.Abs(enemy.Y - y));

        game.Run(0.2);
        Assert.AreEqual((game.Player.X, game.Player.Y), game.Player.SeenAt);
        game.Run(6);
        Assert.IsTrue(game.HasEvent(GameEventType.EnemyFire), "It attacks again");
    }

    [TestMethod]
    public void Missiles_LoseAGhost()
    {
        var game = StartWith(TankKind.Ghost);
        game.AddTarget(-1000, 0);
        game.Player.Hide(3);
        var missile = game.AddShot(Team.Enemy, game.Player.X + 300, game.Player.Y + 100, angle: Math.PI, speed: 100);
        (missile.IsMissile, missile.Target, missile.TurnSpeed) = (true, game.Player, 2);

        game.Run(1);

        Assert.AreEqual(Math.PI, missile.Angle);
    }

    private static void HitPlayer(BattlefieldService game)
    {
        game.AddShot(Team.Enemy, game.Player.X, game.Player.Y);
        game.Update(TestGame.FrameTime, default);
    }
}
