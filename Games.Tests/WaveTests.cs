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
        for (int wave = 1; wave <= 30; wave++)
        {
            var enemies = Waves.Compose(wave, new Random(wave));
            Assert.HasCount(Waves.EnemyCount(wave), enemies);
            Assert.HasCount(wave % 5 == 0 ? 1 : 0, enemies.Where(b => b == EnemyBehavior.Boss));
        }
        Assert.IsGreaterThan(Waves.BossHp(5), Waves.BossHp(10));
    }
}

[TestClass]
public class BossTests
{
    private static EnemyTank AddBoss(BattlefieldService game, double dx = 280)
    {
        var boss = game.AddTarget(dx, 0, EnemyBehavior.Boss, hp: 600);
        boss.BarrelAngle = Math.PI;
        boss.AttackTimer = 2;
        return boss;
    }

    [TestMethod]
    public void Boss_AnnouncesEverySpecialAttack()
    {
        var player = new PlayerTank { X = 1250, Y = 1250, Hp = 100, MaxHp = 100 };
        var boss = new EnemyTank { Behavior = EnemyBehavior.Boss, X = 1530, Y = 1250, BarrelAngle = Math.PI, Hp = 600, MaxHp = 600 };
        var map = new ObstacleMap(BattlefieldService.WorldSize, []);
        var attacks = new List<EnemyAction>();
        double warned = 0;

        for (double time = 0; time < 30; time += TestGame.FrameTime)
        {
            bool wasWarning = boss.IsWarning;
            var action = EnemyAi.Update(boss, player, map, new Random(1), TestGame.FrameTime);
            if (action is not (EnemyAction.None or EnemyAction.Fire))
            {
                Assert.IsTrue(wasWarning);
                Assert.IsGreaterThan(BossAi.WarningTime - 0.1, warned);
                attacks.Add(action);
            }
            warned = boss.IsWarning ? warned + TestGame.FrameTime : 0;
        }

        Assert.Contains(EnemyAction.MissileSalvo, attacks);
        Assert.Contains(EnemyAction.ShellRing, attacks);
        Assert.Contains(EnemyAction.CallReinforcements, attacks);
    }

    [TestMethod]
    public void Boss_DoesNotAttack_WhenThePlayerCannotSeeIt()
    {
        var game = TestGame.Start(new Obstacle(1380, 900, 50, 700));
        AddBoss(game);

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
    public void DefeatedBoss_GivesABigReward_AndTakesItsHelpersAlong()
    {
        var game = TestGame.Start();
        game.SkipToWave(5);
        var boss = game.Enemies.Single(e => e.Behavior == EnemyBehavior.Boss);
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
