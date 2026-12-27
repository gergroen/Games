using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class UpgradeTests
{
    private static BattlefieldService StartWith(params UpgradeType[] upgrades)
    {
        var game = TestGame.Start();
        foreach (var type in upgrades) game.Player.AddUpgrade(type);
        return game;
    }

    [TestMethod]
    public void ClearingAWave_OffersThreeDifferentUpgrades_AndWaitsForAChoice()
    {
        var game = TestGame.Start();
        game.SkipToWave(1);
        game.Enemies.Clear();
        game.Run(2);

        Assert.AreEqual(GamePhase.Upgrading, game.Phase);
        Assert.HasCount(3, game.UpgradeChoices.Distinct());
        game.Run(10);
        Assert.AreEqual(1, game.Wave);

        var chosen = game.UpgradeChoices[1].Type;
        game.ChooseUpgrade(5); // does not exist
        Assert.AreEqual(GamePhase.Upgrading, game.Phase);
        game.ChooseUpgrade(1);
        Assert.AreEqual(GamePhase.Playing, game.Phase);
        Assert.AreEqual(1, game.Player.UpgradeLevel(chosen));

        game.Run(2);
        Assert.AreEqual(2, game.Wave);
    }

    [TestMethod]
    public void Upgrades_NeverRunOut()
    {
        var game = TestGame.Start();
        for (int wave = 1; wave < 42; wave++)
        {
            game.SkipToWave(wave);
            game.Enemies.Clear();
            game.Run(2);
            Assert.AreEqual(GamePhase.Upgrading, game.Phase);
            Assert.HasCount(3, game.UpgradeChoices.Distinct());

            // The endless ones only fill the empty places
            var limited = Upgrade.All.Where(u => !u.IsEndless && game.Player.UpgradeLevel(u.Type) < u.MaxLevel).ToList();
            Assert.HasCount(Math.Min(3, limited.Count), game.UpgradeChoices.Where(limited.Contains));
        }

        foreach (var upgrade in Upgrade.All.Where(u => !u.IsEndless)) Assert.AreEqual(upgrade.MaxLevel, game.Player.UpgradeLevel(upgrade.Type), upgrade.Name);
        Assert.IsGreaterThanOrEqualTo(20, Upgrade.All.Where(u => u.IsEndless).Sum(u => game.Player.UpgradeLevel(u.Type)));
    }

    [TestMethod]
    public void Ammunition_ImprovesEveryWeapon()
    {
        var game = StartWith([.. Enumerable.Repeat(UpgradeType.Ammunition, 5)]);
        var enemy = game.AddTarget(300, 0, hp: 1000);

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 0, true, Missile: true));

        Assert.AreEqual(15, game.Projectiles.Single(p => !p.IsMissile).Damage);
        Assert.AreEqual(120, game.Projectiles.Single(p => p.IsMissile).Damage);
        game.Run(2);
        Assert.AreEqual(1000 - 135, enemy.Hp);
    }

    [TestMethod]
    public void SupplyDrop_AndPlating_HelpAtOnce()
    {
        var game = TestGame.Start();
        game.SkipToWave(26);
        while (!(game.Player.UpgradeLevel(UpgradeType.SupplyDrop) > 0 && game.Player.UpgradeLevel(UpgradeType.Plating) > 0))
        {
            game.SkipToWave(game.Wave + 1);
            game.Enemies.Clear();
            game.Run(2);
            var player = game.Player;
            (player.Hp, player.Missiles, player.Airstrikes) = (10, 0, 0);
            int maxHp = player.MaxHp;
            int index = Math.Max(0, game.UpgradeChoices.ToList().FindIndex(u => u.Type is UpgradeType.SupplyDrop or UpgradeType.Plating && player.UpgradeLevel(u.Type) == 0));
            var type = game.UpgradeChoices[index].Type;

            game.ChooseUpgrade(index);

            if (type == UpgradeType.SupplyDrop) Assert.AreEqual((maxHp, game.MissileCapacity, 1), (player.Hp, player.Missiles, player.Airstrikes));
            if (type == UpgradeType.Plating) Assert.AreEqual((maxHp + 20, 30), (player.MaxHp, player.Hp));
        }
    }

    [TestMethod]
    public void EveryUpgrade_HasADescription()
    {
        foreach (var type in Enum.GetValues<UpgradeType>()) Assert.AreNotEqual("", Upgrade.Of(type).Description);
    }

    [TestMethod]
    public void NewGame_StartsWithoutUpgrades()
    {
        var game = StartWith(UpgradeType.Armor, UpgradeType.Hull);

        game.Start();

        foreach (var type in Enum.GetValues<UpgradeType>()) Assert.AreEqual(0, game.Player.UpgradeLevel(type));
        Assert.AreEqual(100, game.Player.MaxHp);
    }

    [TestMethod]
    public void DoubleBarrel_FiresTwoShells_WithMoreDamageTogether()
    {
        var game = StartWith(UpgradeType.DoubleBarrel);

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 0, true));

        Assert.HasCount(2, game.Projectiles);
        Assert.AreEqual(14, game.Projectiles.Sum(p => p.Damage));
        Assert.AreNotEqual(game.Projectiles[0].Y, game.Projectiles[1].Y);
    }

    [TestMethod]
    [DataRow(0, 0)] // without the upgrade it stops at the wall
    [DataRow(1, 1)]
    public void Ricochet_ReflectsAShell(int level, int shellsLeft)
    {
        var game = TestGame.Start(new Obstacle(1400, 1000, 50, 700));
        for (int i = 0; i < level; i++) game.Player.AddUpgrade(UpgradeType.Ricochet);

        game.Update(TestGame.FrameTime, new PlayerInput(0, 0, 1, 1, true)); // to the bottom right
        game.Run(0.8);

        Assert.HasCount(shellsLeft, game.Projectiles);
        if (level == 0) return;
        Assert.AreEqual(Math.PI * 3 / 4, game.Projectiles[0].Angle, 1e-9); // to the bottom left
        Assert.AreEqual(0, game.Projectiles[0].Bounces);
    }

    [TestMethod]
    [DataRow(0, 90)]
    [DataRow(1, 92)]
    [DataRow(3, 95)]
    public void Armor_ReducesDamage(int level, int expectedHp)
    {
        var game = StartWith([.. Enumerable.Repeat(UpgradeType.Armor, level)]);
        game.AddShot(Team.Enemy, game.Player.X, game.Player.Y);

        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual(expectedHp, game.Player.Hp);
    }

    [TestMethod]
    public void ShellSpeedAndEngine_MakeTheTankBetter()
    {
        var normal = TestGame.Start().Player;
        var better = StartWith(UpgradeType.HeavyShells, UpgradeType.FastLoader, UpgradeType.Engine).Player;

        Assert.IsGreaterThan(normal.ShellDamage, better.ShellDamage);
        Assert.IsLessThan(normal.EffectiveFireInterval, better.EffectiveFireInterval);
        Assert.IsGreaterThan(normal.EffectiveSpeed, better.EffectiveSpeed);
    }

    [TestMethod]
    public void RepairCrew_RepairsForEveryKill()
    {
        var game = StartWith(UpgradeType.RepairCrew);
        game.Player.Hp = 50;
        var enemy = game.AddTarget(500, 0, hp: 10);
        game.AddShot(Team.Player, enemy.X, enemy.Y);

        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual(54, game.Player.Hp);
    }

    [TestMethod]
    [DataRow(UpgradeType.Hull)]
    [DataRow(UpgradeType.DroneBattery)]
    [DataRow(UpgradeType.DroneMissiles)]
    [DataRow(UpgradeType.MissileRack)]
    public void Upgrade_WorksRightAfterTheChoice(UpgradeType type)
    {
        var game = TestGame.Start();
        for (int wave = 1; game.Player.UpgradeLevel(type) == 0; wave++)
        {
            game.SkipToWave(wave);
            game.Enemies.Clear();
            game.Run(2);
            while (game.Phase == GamePhase.Upgrading)
            {
                int index = game.UpgradeChoices.ToList().FindIndex(u => u.Type == type);
                if (index < 0)
                {
                    game.ChooseUpgrade(0);
                    continue;
                }

                (game.Player.Hp, game.Player.Missiles) = (10, 0);
                int maxHp = game.Player.MaxHp;
                game.ChooseUpgrade(index);
                if (type == UpgradeType.Hull) Assert.AreEqual((maxHp + 25, 35), (game.Player.MaxHp, game.Player.Hp));
                if (type is UpgradeType.DroneBattery or UpgradeType.DroneMissiles)
                {
                    int batteries = game.Player.UpgradeLevel(UpgradeType.DroneBattery);
                    Assert.AreEqual(PlayerProgression.DroneTime(game.Player.Level) + 10 * batteries, game.Drones[^1].RemainingTime);
                }
                if (type != UpgradeType.MissileRack) return;
                game.SkipToWave(wave + 1);
                Assert.AreEqual(2, game.Player.Missiles);
                return;
            }
        }
        Assert.Fail("Never offered");
    }
}
