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

        Run(game, PlayerProgression.DroneTime(1) - 1, new PlayerInput(0.3, 0, 0, 0, false));
        Assert.HasCount(1, game.TakeFrame().Drones);
        var drone = game.Drones.Single();
        double distance = Math.Sqrt(Math.Pow(drone.X - game.Player.X, 2) + Math.Pow(drone.Y - game.Player.Y, 2));
        Assert.IsLessThan(70, distance);

        Run(game, 1.1);
        Assert.IsEmpty(game.Drones);
        Assert.IsEmpty(game.TakeFrame().Drones);
    }

    [TestMethod]
    public void NewGame_StartsWithoutTheOldPowerUps()
    {
        var game = StartGameWithDrone();
        game.Player.Missiles = 5;

        game.Start();

        Assert.IsEmpty(game.Drones);
        Assert.AreEqual(BattlefieldService.StartMissiles, game.Player.Missiles);
    }

    [TestMethod]
    public void AnotherPowerUp_AddsASecondDrone()
    {
        var game = StartGameWithDrone();
        AddTarget(game, -1000, -1000);
        for (int count = 2; count <= 3; count++)
        {
            Run(game, 5);
            Collect(game, PowerUpType.Drone);

            Assert.HasCount(Math.Min(count, BattlefieldService.MaxDrones), game.Drones);
            foreach (var drone in game.Drones) Assert.AreEqual(PlayerProgression.DroneTime(1), drone.RemainingTime, 0.1);
        }

        Run(game, 3);
        double apart = EnemyAi.AngleDifference(game.Drones[0].OrbitAngle, game.Drones[1].OrbitAngle);
        Assert.AreEqual(Math.PI, Math.Abs(apart), 0.01, "They fly on opposite sides of the player");
    }

    [TestMethod]
    public void Drone_GetsBetterWithTheLevelOfThePlayer()
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(PlayerProgression.XpForLevel(11));
        game.Start(new ObstacleMap(BattlefieldService.WorldSize, []));
        var enemy = AddTarget(game, 420, 0); // too far away for a drone at level 1
        enemy.Hp = enemy.MaxHp = 10_000;

        Collect(game, PowerUpType.Drone);

        Assert.AreEqual(20, game.Drones[0].RemainingTime, 0.1);
        Assert.IsLessThan(new BattlefieldService().Player.DroneFireInterval, game.Player.DroneFireInterval);
        Run(game, 4);
        Assert.IsLessThan(10_000, enemy.Hp);
    }

    [TestMethod]
    [DataRow(UpgradeType.HeavyShells, true, false)]
    [DataRow(UpgradeType.DoubleBarrel, true, false)]
    [DataRow(UpgradeType.Ammunition, true, false)]
    [DataRow(UpgradeType.FastLoader, false, true)]
    public void Drone_DoesMoreDamage_WhenTheGunOfTheTankIsUpgraded(UpgradeType type, bool isStronger, bool isFaster)
    {
        int normal = DamageOfDrone(null);
        var player = new BattlefieldService().Player;
        var upgraded = new BattlefieldService().Player;
        for (int i = 0; i < 2; i++) upgraded.AddUpgrade(type);

        int shells = type == UpgradeType.DoubleBarrel ? 2 : 1;
        Assert.AreEqual(isStronger, upgraded.DroneDamage * shells > player.DroneDamage);
        Assert.AreEqual(isFaster, upgraded.DroneFireInterval < player.DroneFireInterval);
        Assert.IsGreaterThan(normal, DamageOfDrone(type));
    }

    [TestMethod]
    public void Ricochet_AlsoWorksForDrones()
    {
        var game = StartGameWithDrone();
        AddTarget(game, 200, 0);
        game.Player.AddUpgrade(UpgradeType.Ricochet);

        while (game.Projectiles.Count == 0) Run(game, 0.01);

        Assert.AreEqual(1, game.Projectiles[0].Bounces);
    }

    [TestMethod]
    public void RapidFire_AlsoWorksForDrones()
    {
        int normal = ShotsOfDrone(rapidFire: false), rapid = ShotsOfDrone(rapidFire: true);

        Assert.IsGreaterThan(normal * 1.7, rapid);

        static int ShotsOfDrone(bool rapidFire)
        {
            var game = StartGameWithDrone();
            AddTarget(game, 200, 0).Hp = 10_000;
            if (rapidFire) Collect(game, PowerUpType.FirePower);
            Run(game, 6);
            return game.TakeFrame().Events.Count(e => e.Type == GameEventType.DroneFire);
        }
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(1, 2)]
    [DataRow(2, 4)]
    public void DroneMissiles_AreFiredMoreOften_AtTheSecondLevel(int level, int expected)
    {
        var game = StartGameWithDrone();
        AddTarget(game, 200, 0).Hp = 10_000;
        for (int i = 0; i < level; i++) game.Player.AddUpgrade(UpgradeType.DroneMissiles);

        Run(game, 11.5);

        Assert.AreEqual(expected, game.TakeFrame().Events.Count(e => e.Type == GameEventType.MissileFire));
        Assert.AreEqual(BattlefieldService.StartMissiles, game.Player.Missiles, "They do not cost missiles of the player");
    }

    private static void Collect(BattlefieldService game, PowerUpType type)
    {
        game.PowerUps.Clear();
        game.PowerUps.Add(new PowerUp { X = game.Player.X, Y = game.Player.Y, Type = type, RemainingTime = 10 });
        game.Update(FrameTime, default);
    }

    /// <summary>The damage that a drone does in a few seconds with an upgrade.</summary>
    private static int DamageOfDrone(UpgradeType? type)
    {
        var game = StartGameWithDrone();
        var enemy = AddTarget(game, 200, 0);
        enemy.Hp = enemy.MaxHp = 10_000;
        for (int i = 0; type is { } upgrade && i < 2; i++) game.Player.AddUpgrade(upgrade);
        Run(game, 10);
        return 10_000 - enemy.Hp;
    }
}
