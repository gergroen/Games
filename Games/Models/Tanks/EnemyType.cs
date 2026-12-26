namespace Games.Models.Tanks;

/// <summary>What sets a kind of enemy apart. The factors are relative to a normal tank of the same wave.</summary>
public sealed record EnemyType(
    double Radius = Tank.DefaultRadius,
    double HpFactor = 1,
    double SpeedFactor = 1,
    double FireIntervalFactor = 1,
    double TurnSpeed = 7,
    double BarrelTurnSpeed = 3.2, // radians per second, so moving sideways helps the player
    int ShotDamage = Projectile.DefaultDamage,
    int ScoreFactor = 1)
{
    private static readonly EnemyType Normal = new();
    private static readonly EnemyType Kamikaze = new(Radius: 14, HpFactor: 0.6, SpeedFactor: 1.65);
    private static readonly EnemyType MineLayer = new(SpeedFactor: 1.2);
    private static readonly EnemyType Heavy = new(Radius: 23, HpFactor: 1.5, SpeedFactor: 0.55, FireIntervalFactor: 1.6, TurnSpeed: 0.6, BarrelTurnSpeed: 1.1, ShotDamage: 15, ScoreFactor: 2);
    private static readonly EnemyType Boss = new(Radius: 40, SpeedFactor: 0.6, TurnSpeed: 1.5, ScoreFactor: 5);

    /// <summary>A tank that turns this slowly first turns and then drives, so the player can get behind it.</summary>
    public bool IsSluggish => TurnSpeed < 3;

    public static EnemyType Of(EnemyBehavior behavior) => behavior switch
    {
        EnemyBehavior.Kamikaze => Kamikaze,
        EnemyBehavior.MineLayer => MineLayer,
        EnemyBehavior.Heavy => Heavy,
        EnemyBehavior.Boss => Boss,
        _ => Normal
    };
}
