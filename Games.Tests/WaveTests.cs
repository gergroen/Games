using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class WaveTests
{
    [TestMethod]
    [DataRow(EnemyBehavior.Kamikaze, Waves.KamikazeWave)]
    [DataRow(EnemyBehavior.MineLayer, Waves.MineLayerWave)]
    [DataRow(EnemyBehavior.Heavy, Waves.HeavyWave)]
    public void NewEnemies_AreIntroduced_WithAnExplanation(EnemyBehavior behavior, int firstWave)
    {
        for (int seed = 0; seed < 30; seed++)
        {
            for (int wave = 1; wave < firstWave; wave++) Assert.DoesNotContain(behavior, Waves.Compose(wave, new Random(seed)));
            Assert.HasCount(1, Waves.Compose(firstWave, new Random(seed)).Where(b => b == behavior));
        }
        Assert.AreNotEqual("", Waves.Hint(firstWave));
    }

    [TestMethod]
    public void EveryFifthWave_HasOneBoss()
    {
        for (int wave = 1; wave <= 60; wave++)
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var enemies = Waves.Compose(wave, new Random(seed));
                Assert.HasCount(Waves.EnemyCount(wave), enemies);
                Assert.HasCount(wave % 5 == 0 ? 1 : 0, enemies.Where(b => EnemyType.Of(b).IsBoss));
            }
        }
    }

    [TestMethod]
    public void Bosses_TakeTurns_AndComeBackAsVeterans()
    {
        var expected = new[] { EnemyBehavior.Commander, EnemyBehavior.Bulldozer, EnemyBehavior.Howitzer, EnemyBehavior.Phantom, EnemyBehavior.Commander };
        var bosses = new[] { 5, 10, 15, 20, 25 }.Select(Waves.BossOf).ToArray();

        CollectionAssert.AreEqual(expected, bosses);
        Assert.IsFalse(Waves.IsVeteranBoss(20));
        Assert.IsTrue(Waves.IsVeteranBoss(25));
        Assert.HasCount(4, new[] { 5, 10, 15, 20 }.Select(Waves.Hint).Where(hint => hint != "").Distinct());
    }

    [TestMethod]
    public void Enemies_NeverStopGettingStronger()
    {
        for (int wave = 1; wave < 200; wave++)
        {
            Assert.IsGreaterThan(Waves.EnemyHp(wave), Waves.EnemyHp(wave + 1));
            Assert.IsGreaterThanOrEqualTo(Waves.DamageFactor(wave), Waves.DamageFactor(wave + 1));
            if (Waves.IsBossWave(wave)) Assert.IsGreaterThan(Waves.BossHp(wave), Waves.BossHp(wave + 5));
        }
        Assert.AreEqual(1, Waves.DamageFactor(20));
        Assert.IsGreaterThan(1.5, Waves.DamageFactor(40));
        Assert.IsGreaterThan(0, Waves.BossHp(100_000), "No overflow");
    }

    [TestMethod]
    [DataRow(1, 90)]
    [DataRow(41, 69)] // 21 times 5.5% more
    public void HitsHurtMore_InLateWaves(int wave, int expectedHp)
    {
        var game = TestGame.Start();
        game.SkipToWave(wave);
        game.Enemies.Clear();
        game.AddTarget(600, 0);
        game.Projectiles.Clear();
        int armor = game.Player.UpgradeLevel(UpgradeType.Armor);
        (game.Player.MaxHp, game.Player.Hp) = (100, 100);
        game.AddShot(Team.Enemy, game.Player.X, game.Player.Y);

        game.Update(TestGame.FrameTime, default);

        double damage = (100 - expectedHp) * Math.Pow(0.8, armor);
        Assert.AreEqual(100 - damage, game.Player.Hp, 0.51);
    }
}

[TestClass]
public class BossTests
{
    public static IEnumerable<object[]> Bosses => Enum.GetValues<EnemyBehavior>().Where(b => EnemyType.Of(b).IsBoss).Select(b => new object[] { b });

    private static EnemyTank AddBoss(BattlefieldService game, double dx = 280, EnemyBehavior behavior = EnemyBehavior.Commander)
    {
        var boss = game.AddTarget(dx, 0, behavior, hp: 600);
        boss.Angle = boss.BarrelAngle = Math.PI;
        boss.AttackTimer = 2;
        return boss;
    }

    /// <summary>Lets the boss start this attack in the next frame, without a warning.</summary>
    private static void StartAttack(EnemyTank boss, EnemyAction attack)
    {
        boss.AttackCount = 0;
        while (BossAi.NextAttack(boss) != attack) boss.AttackCount++;
        boss.AttackTimer = 0;
    }

    [TestMethod]
    [DataRow(EnemyBehavior.Commander, false, new[] { EnemyAction.MissileSalvo, EnemyAction.ShellRing, EnemyAction.CallReinforcements })]
    [DataRow(EnemyBehavior.Bulldozer, false, new[] { EnemyAction.Charge, EnemyAction.ScatterMines, EnemyAction.ShellRing })]
    [DataRow(EnemyBehavior.Howitzer, false, new[] { EnemyAction.Barrage, EnemyAction.ShellSpiral })]
    [DataRow(EnemyBehavior.Phantom, false, new[] { EnemyAction.Cloak, EnemyAction.ShellFan, EnemyAction.MissileSalvo })]
    [DataRow(EnemyBehavior.Commander, true, new[] { EnemyAction.MissileSalvo, EnemyAction.ShellRing, EnemyAction.CallReinforcements, EnemyAction.Barrage })]
    [DataRow(EnemyBehavior.Howitzer, true, new[] { EnemyAction.Barrage, EnemyAction.ShellSpiral, EnemyAction.CallReinforcements })]
    public void Boss_AnnouncesEverySpecialAttack(EnemyBehavior behavior, bool isVeteran, EnemyAction[] expected)
    {
        var player = new PlayerTank { X = 1250, Y = 1250, Hp = 100, MaxHp = 100 };
        var boss = new EnemyTank { Behavior = behavior, IsVeteran = isVeteran, X = 1530, Y = 1250, Angle = Math.PI, BarrelAngle = Math.PI, Hp = 600, MaxHp = 600 };
        var map = new ObstacleMap(BattlefieldService.WorldSize, []);
        var attacks = new List<EnemyAction>();
        double warned = 0;

        for (double time = 0; time < 40; time += TestGame.FrameTime)
        {
            bool wasWarning = boss.IsWarning, isContinuing = boss.BurstsLeft > 0;
            var action = EnemyAi.Update(boss, player, map, new Random(1), TestGame.FrameTime);
            if (!isContinuing && action is not (EnemyAction.None or EnemyAction.Fire))
            {
                Assert.IsTrue(wasWarning);
                Assert.IsGreaterThan(BossAi.WarningTime - 0.1, warned);
                attacks.Add(action);
            }
            warned = boss.IsWarning ? warned + TestGame.FrameTime : 0;
        }

        CollectionAssert.AreEquivalent(expected, attacks.Distinct().ToArray());
    }

    [TestMethod]
    [DynamicData(nameof(Bosses))]
    public void Boss_DoesNotAttack_WhenThePlayerCannotSeeIt(EnemyBehavior behavior)
    {
        var game = TestGame.Start(new Obstacle(1380, 900, 50, 700));
        AddBoss(game, behavior: behavior);

        game.Run(15);

        Assert.AreEqual(100, game.Player.Hp);
        Assert.HasCount(1, game.Enemies);
        Assert.IsFalse(game.HasEvent(GameEventType.BossWarning));
    }

    [TestMethod]
    public void BossMissile_FollowsThePlayer_ButCanBeShotDown()
    {
        var game = TestGame.Start();
        AddBoss(game);
        game.Run(2.1);
        var missiles = game.Projectiles.Where(p => p.IsMissile).ToList();
        Assert.IsNotEmpty(missiles);
        Assert.IsTrue(missiles.All(m => m.Target == game.Player));

        game.AddShot(Team.Player, missiles[0].X, missiles[0].Y);
        game.Update(TestGame.FrameTime, default);

        Assert.IsTrue(missiles[0].IsSpent);
        Assert.IsTrue(game.HasEvent(GameEventType.Explosion));
    }

    [TestMethod]
    public void Boss_CallsALimitedNumberOfHelpers()
    {
        var game = TestGame.Start();
        var boss = AddBoss(game);
        for (int i = 0; i < 10; i++)
        {
            game.Player.Hp = 100;
            boss.AttackCount = 2; // the next attack calls for help
            boss.AttackTimer = 0;
            game.Update(TestGame.FrameTime, default);
            foreach (var helper in game.Enemies.Where(e => e != boss)) (helper.Speed, helper.FireTimer) = (0, 1000);
        }

        Assert.HasCount(5, game.Enemies);
    }

    [TestMethod]
    public void Bulldozer_ChargesInAStraightLine_AndRamsThePlayer()
    {
        var game = TestGame.Start();
        var boss = AddBoss(game, behavior: EnemyBehavior.Bulldozer);
        StartAttack(boss, EnemyAction.Charge);

        game.Run(0.8);

        Assert.AreEqual(70, game.Player.Hp, "It hits only once");
        Assert.IsLessThan(1250, game.Player.X);
        Assert.IsLessThanOrEqualTo(0, boss.ChargeTime);
        Assert.AreEqual(0, boss.StunTime);
    }

    [TestMethod]
    public void Bulldozer_CanBeDodged_AndIsStunnedByAWall()
    {
        var game = TestGame.Start(new Obstacle(1000, 1000, 50, 500)); // behind the player
        var boss = AddBoss(game, behavior: EnemyBehavior.Bulldozer);
        StartAttack(boss, EnemyAction.Charge);

        for (int i = 0; i < 90 && boss.StunTime == 0; i++) game.Update(TestGame.FrameTime, new PlayerInput(0, 1, 0, 0, false));

        Assert.AreEqual(100, game.Player.Hp);
        Assert.IsGreaterThan(1.9, boss.StunTime);
        Assert.IsTrue(game.HasEvent(GameEventType.Crash));

        double x = boss.X;
        boss.FireTimer = boss.AttackTimer = 0;
        game.Run(1.8);
        Assert.AreEqual(x, boss.X);
        Assert.HasCount(0, game.Projectiles);
        game.Run(0.5);
        Assert.AreEqual(0, boss.StunTime);
    }

    [TestMethod]
    public void Bulldozer_ScattersMines_AroundItself()
    {
        var game = TestGame.Start();
        var boss = AddBoss(game, behavior: EnemyBehavior.Bulldozer);
        StartAttack(boss, EnemyAction.ScatterMines);

        game.Update(TestGame.FrameTime, default);

        Assert.IsGreaterThan(2, game.Mines.Count);
        Assert.IsTrue(game.Mines.All(m => !m.IsArmed));
    }

    [TestMethod]
    public void Barrage_ComesDownBehindWalls_ButCanBeAvoided()
    {
        foreach (bool isDriving in new[] { false, true })
        {
            var game = TestGame.Start();
            var boss = AddBoss(game, behavior: EnemyBehavior.Howitzer);
            StartAttack(boss, EnemyAction.Barrage);
            game.Update(TestGame.FrameTime, default);
            Assert.AreEqual(game.Player.X, game.Strikes[0].X);
            Assert.HasCount(6, game.TakeFrame().Strikes);
            game.Strikes.RemoveRange(1, 5); // the others come down at random places
            boss.FireTimer = 1000;

            game.Run(BattlefieldService.StrikeDelay - 0.1, new PlayerInput(0, isDriving ? 1 : 0, 0, 0, false));
            Assert.AreEqual(100, game.Player.Hp);
            game.Run(0.2);

            Assert.AreEqual(isDriving ? 100 : 82, game.Player.Hp);
            Assert.HasCount(0, game.Strikes);
            Assert.IsTrue(game.HasEvent(GameEventType.Explosion));
        }
    }

    [TestMethod]
    [DataRow(EnemyBehavior.Howitzer, EnemyAction.ShellSpiral, 52)]
    [DataRow(EnemyBehavior.Phantom, EnemyAction.ShellFan, 15)]
    public void Bursts_FireAllTheirShells_AndThenStop(EnemyBehavior behavior, EnemyAction attack, int expected)
    {
        var game = TestGame.Start();
        game.Player.ShieldTime = 1000;
        game.Player.Hp = game.Player.MaxHp = 100_000;
        var boss = AddBoss(game, behavior: behavior);
        StartAttack(boss, attack);

        var shells = new HashSet<Projectile>();
        for (double time = 0; time < 3; time += TestGame.FrameTime)
        {
            game.Update(TestGame.FrameTime, default);
            shells.UnionWith(game.Projectiles);
            boss.FireTimer = 1000;
        }

        Assert.HasCount(expected, shells);
        Assert.AreEqual(0, boss.BurstsLeft);
    }

    [TestMethod]
    public void Phantom_Disappears_AndNothingLocksOnToIt()
    {
        var game = TestGame.Start();
        var boss = AddBoss(game, behavior: EnemyBehavior.Phantom);
        (boss.Speed, game.Player.Airstrikes) = (100, 1);
        StartAttack(boss, EnemyAction.Cloak);
        game.Update(TestGame.FrameTime, default);
        Assert.IsTrue(game.TakeFrame().Enemies[0].Cloaked);
        var (x, y) = (boss.X, boss.Y);

        game.Run(1, new PlayerInput(0, 0, 1, 0, false, Missile: true, Airstrike: true));

        Assert.HasCount(0, game.Projectiles);
        Assert.AreEqual((1, 1), (game.Player.Missiles, game.Player.Airstrikes), "They are not wasted");
        Assert.IsGreaterThan(80, Math.Sqrt(Math.Pow(boss.X - x, 2) + Math.Pow(boss.Y - y, 2)), "It moves quickly");

        game.AddShot(Team.Player, boss.X, boss.Y);
        game.Update(TestGame.FrameTime, default);
        Assert.IsLessThan(600, boss.Hp, "It can still be hit");

        game.Run(BossAi.CloakDuration - 1);
        Assert.IsFalse(boss.IsCloaked);
    }

    [TestMethod]
    public void DefeatedBoss_GivesABigReward_AndTakesItsHelpersAlong()
    {
        var game = TestGame.Start();
        game.SkipToWave(5);
        var boss = game.Enemies.Single(e => e.Type.IsBoss);
        Assert.IsGreaterThan(1, game.Enemies.Count);
        int score = game.Score;
        (game.Player.Hp, game.Player.Missiles, boss.Hp) = (20, 0, 5);
        game.Projectiles.Clear();
        game.AddShot(Team.Player, boss.X, boss.Y);

        game.Update(TestGame.FrameTime, default);

        Assert.HasCount(0, game.Enemies);
        Assert.IsGreaterThan(score + 1000, game.Score);
        Assert.AreEqual(game.Player.MaxHp, game.Player.Hp);
        Assert.AreEqual(game.MissileCapacity, game.Player.Missiles);

        game.Run(2);
        Assert.AreEqual(GamePhase.Upgrading, game.Phase);
        Assert.AreEqual(2, game.UpgradesLeft);
    }
}
