using System.Text.Json.Serialization;

namespace Games.Models.Tanks;

/// <summary>The browser remembers the names of those that were chosen in a campaign.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UpgradeType>))]
public enum UpgradeType { DoubleBarrel, Ricochet, HeavyShells, FastLoader, Armor, Hull, Engine, DroneBattery, DroneMissiles, MissileRack, RepairCrew, Ammunition, Plating, Scouts, SupplyDrop }

/// <summary>An improvement that the player can choose after a wave or a mission. It lasts until the end of the game or the campaign.</summary>
/// <param name="MaxLevel">How often it can be chosen. The endless ones only appear when the others run out.</param>
public sealed record Upgrade(UpgradeType Type, string Name, string Description, int MaxLevel = Upgrade.Endless)
{
    private const int Endless = int.MaxValue;

    public bool IsEndless => MaxLevel == Endless;

    public static IReadOnlyList<Upgrade> All { get; } =
    [
        new(UpgradeType.DoubleBarrel, "Double barrel", "Two shells per shot, 40% more damage, also for drones", 1),
        new(UpgradeType.Ricochet, "Ricochet", "Shells bounce off a wall once more, also those of drones", 2),
        new(UpgradeType.HeavyShells, "Heavy shells", "30% more damage per shell, also for drones", 3),
        new(UpgradeType.FastLoader, "Fast loader", "You and your drones fire 15% faster", 3),
        new(UpgradeType.Armor, "Thicker armor", "Take 20% less damage", 3),
        new(UpgradeType.Hull, "Stronger hull", "25 more health, repaired at once", 3),
        new(UpgradeType.Engine, "Tuned engine", "Drive 10% faster", 3),
        new(UpgradeType.DroneBattery, "Drone battery", "A drone joins you now, and drones stay 10 seconds longer", 2),
        new(UpgradeType.DroneMissiles, "Drone missiles", "A drone joins you now. Drones also fire missiles, at level 2 twice as often", 2),
        new(UpgradeType.MissileRack, "Missile rack", "Two missiles before every wave or mission, and room for two more", 2),
        new(UpgradeType.RepairCrew, "Repair crew", "Repairs 4 health for every tank you destroy", 2),
        new(UpgradeType.Ammunition, "Better ammunition", "10% more damage with all your weapons"),
        new(UpgradeType.Plating, "Extra plating", "20 more health, repaired at once"),
        new(UpgradeType.Scouts, "Field scouts", "They find power-ups 15% sooner"),
        new(UpgradeType.SupplyDrop, "Supply drop", "Right now: a full repair, all your missiles and an airstrike")
    ];

    public static Upgrade Of(UpgradeType type) => All.Single(u => u.Type == type);
}
