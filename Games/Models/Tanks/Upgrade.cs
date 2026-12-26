namespace Games.Models.Tanks;

public enum UpgradeType { DoubleBarrel, Ricochet, HeavyShells, FastLoader, Armor, Hull, Engine, DroneBattery, MissileRack, RepairCrew }

/// <summary>An improvement that the player can choose after a wave. It lasts until the end of the game.</summary>
public sealed record Upgrade(UpgradeType Type, string Name, string Description, int MaxLevel)
{
    public static IReadOnlyList<Upgrade> All { get; } =
    [
        new(UpgradeType.DoubleBarrel, "Double barrel", "Two shells per shot, 40% more damage", 1),
        new(UpgradeType.Ricochet, "Ricochet", "Your shells bounce off a wall once more", 2),
        new(UpgradeType.HeavyShells, "Heavy shells", "30% more damage per shell", 3),
        new(UpgradeType.FastLoader, "Fast loader", "Fire 15% faster", 3),
        new(UpgradeType.Armor, "Thicker armor", "Take 20% less damage", 3),
        new(UpgradeType.Hull, "Stronger hull", "25 more health, repaired at once", 3),
        new(UpgradeType.Engine, "Tuned engine", "Drive 10% faster", 3),
        new(UpgradeType.DroneBattery, "Drone battery", "A drone joins you now and always stays 10 seconds longer", 2),
        new(UpgradeType.MissileRack, "Missile rack", "Two missiles before every wave, and room for two more", 2),
        new(UpgradeType.RepairCrew, "Repair crew", "Repairs 4 health for every tank you destroy", 2)
    ];

    public static Upgrade Of(UpgradeType type) => All.Single(u => u.Type == type);
}
