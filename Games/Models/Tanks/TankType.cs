using System.Text.Json.Serialization;

namespace Games.Models.Tanks;

[JsonConverter(typeof(JsonStringEnumConverter<TankKind>))]
public enum TankKind { Standard, Scout, Launcher, Bastion, Carrier, Mortar, Ghost }

/// <summary>A tank that the player can drive. Each one is good at something else; none is simply better than the others.</summary>
/// <param name="Level">The level at which the player gets it.</param>
/// <param name="Wave">The wave that the player has to reach once to get it.</param>
public sealed record TankType(TankKind Kind, string Name, string Description, int Level = 0, int Wave = 0)
{
    public double Radius { get; init; } = Tank.DefaultRadius;
    public double HpFactor { get; init; } = 1;
    public double SpeedFactor { get; init; } = 1;

    // Only for the gun; drones and missiles are as good as those of any other tank
    public double DamageFactor { get; init; } = 1;
    public double FireIntervalFactor { get; init; } = 1;

    /// <summary>How far the shells explode around them; zero for normal shells.</summary>
    public double BlastRadius { get; init; }

    /// <summary>How many more missiles than normal it has at the start.</summary>
    public int ExtraMissiles { get; init; }
    public int MissilesPerWave { get; init; }

    /// <summary>A drone joins at the start of every wave, unless there is one already.</summary>
    public bool BringsDrone { get; init; }

    /// <summary>The damage to an enemy that it drives into.</summary>
    public int RamDamage { get; init; }

    /// <summary>How long the enemies lose sight of it after a hit, in seconds.</summary>
    public double HideTime { get; init; }

    public bool IsUnlocked(int level, int bestWave) => level >= Level && bestWave >= Wave;

    /// <summary>What the player has to do to get it.</summary>
    public string Goal => Wave > 0 ? $"Reach wave {Wave}" : $"Reach level {Level}";

    public static IReadOnlyList<TankType> All { get; } =
    [
        new(TankKind.Standard, "Standard", "Good at everything"),
        new(TankKind.Scout, "Scout", "25% faster and smaller, but 25% less health", Level: 5) { Radius = 15, SpeedFactor = 1.25, HpFactor = 0.75 },
        new(TankKind.Launcher, "Launcher", "Two extra missiles, and one more every wave or mission, but a 20% weaker gun", Wave: 6) { ExtraMissiles = 2, MissilesPerWave = 1, DamageFactor = 0.8 },
        new(TankKind.Bastion, "Bastion", "30% more health and it rams enemies, but 20% slower", Wave: 11) { Radius = 22, HpFactor = 1.3, SpeedFactor = 0.8, RamDamage = 25 },
        new(TankKind.Carrier, "Carrier", "Starts every wave or mission with a drone, but has a 40% weaker gun", Level: 15) { BringsDrone = true, DamageFactor = 0.6 },
        new(TankKind.Mortar, "Mortar", "Its shells explode, but it fires half as often", Wave: 21) { BlastRadius = 65, DamageFactor = 1.5, FireIntervalFactor = 2 },
        new(TankKind.Ghost, "Ghost", "Enemies lose sight of it after a hit, but 30% less health", Level: 25) { HideTime = 2.5, HpFactor = 0.7 }
    ];

    public static TankType Of(TankKind kind) => All.Single(t => t.Kind == kind);
}
