using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class EnemyAiTests
{
    private const double FrameTime = 1 / 60.0;

    public static IEnumerable<object[]> Behaviors => Enum.GetValues<EnemyBehavior>().Select(b => new object[] { b });

    public static IEnumerable<object[]> BehaviorsAndWorlds =>
        from behavior in Enum.GetValues<EnemyBehavior>().Where(IsVehicle) from world in Enum.GetValues<World>() select new object[] { behavior, world };

    /// <summary>The others stay in their place or belong to a mega tank, which stays in its arena.</summary>
    private static bool IsVehicle(EnemyBehavior behavior) =>
        !EnemyType.Of(behavior).IsBuilding && behavior is not (EnemyBehavior.MegaTank or EnemyBehavior.MegaTrack or EnemyBehavior.MegaTurret);

    [TestMethod]
    [DynamicData(nameof(BehaviorsAndWorlds))]
    public void Enemy_ReachesThePlayer_OnEveryMap(EnemyBehavior behavior, World world)
    {
        // Includes the shy and sniper tanks, which used to wait until the player came close.
        for (int seed = 0; seed < 25; seed++)
        {
            var random = new Random(seed);
            var map = MapGenerator.Generate(random, BattlefieldService.WorldSize, world);
            var player = new PlayerTank { X = 1250, Y = 1250, Hp = 100, MaxHp = 100 };
            var enemy = new EnemyTank { Behavior = behavior, X = 60, Y = 60, Speed = 100, Hp = 100, MaxHp = 100, Side = seed % 2 == 0 ? 1 : -1 };

            var action = EnemyAction.None;
            for (double time = 0; time < 45 && action == EnemyAction.None; time += FrameTime)
            {
                action = EnemyAi.Update(enemy, player, map, random, FrameTime);
                Assert.IsTrue(map.IsFree(enemy.X, enemy.Y, enemy.Radius - 0.1), $"Inside a wall on map {seed}");
            }

            Assert.AreNotEqual(EnemyAction.None, action, $"{behavior} never got to attack on map {seed}; stopped at {enemy.X:F0}, {enemy.Y:F0}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Behaviors))]
    public void Enemy_OnlyShoots_InRangeAndInSight(EnemyBehavior behavior)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var random = new Random(seed);
            var map = MapGenerator.Generate(random, BattlefieldService.WorldSize);
            var player = new PlayerTank { X = 1250, Y = 1250, Hp = 100, MaxHp = 100 };
            var enemy = new EnemyTank { Behavior = behavior, X = 2400, Y = 1700, Speed = 100, Hp = 100, MaxHp = 100 };

            for (double time = 0; time < 30; time += FrameTime)
            {
                bool inSight = map.HasLineOfSight(enemy.X, enemy.Y, player.X, player.Y);
                if (EnemyAi.Update(enemy, player, map, random, FrameTime) != EnemyAction.Fire) continue;
                double distance = Math.Sqrt(Math.Pow(enemy.X - player.X, 2) + Math.Pow(enemy.Y - player.Y, 2));
                Assert.IsLessThanOrEqualTo(EnemyAi.EngagementRange(behavior) + 5, distance);
                Assert.IsTrue(inSight, $"Shot through a wall on map {seed}");
            }
        }
    }

    [TestMethod]
    public void Enemy_DoesNotShoot_ThroughAWall()
    {
        var map = new ObstacleMap(BattlefieldService.WorldSize, [new Obstacle(1100, 1000, 50, 500)]);
        var player = new PlayerTank { X = 1250, Y = 1250, Hp = 100, MaxHp = 100 };
        var enemy = new EnemyTank { X = 1000, Y = 1250, Hp = 100, MaxHp = 100, Speed = 0 };

        for (int i = 0; i < 600; i++) Assert.AreEqual(EnemyAction.None, EnemyAi.Update(enemy, player, map, new Random(1), FrameTime));
    }

    [TestMethod]
    [DataRow(0, 1, 0.5, 0.5)]
    [DataRow(0, 0.2, 0.5, 0.2)]
    [DataRow(3, -3, 0.1, 3.1)] // the short way passes through pi
    public void RotateTowards_TakesTheShortestWay(double current, double target, double maxStep, double expected) =>
        Assert.AreEqual(expected, EnemyAi.RotateTowards(current, target, maxStep), 1e-9);
}
