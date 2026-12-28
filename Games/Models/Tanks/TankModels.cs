using System.Text.Json.Serialization;

namespace Games.Models.Tanks;

[JsonConverter(typeof(JsonStringEnumConverter<Team>))]
public enum Team { Player, Enemy }

[JsonConverter(typeof(JsonStringEnumConverter<EnemyBehavior>))]
public enum EnemyBehavior
{
    Aggressive, Shy, Circler, Sniper, Wanderer, Flanker, Kamikaze, MineLayer, Heavy, Commander, Bulldozer, Howitzer, Phantom,

    // Only in the campaign. The track and the turret are parts of a mega tank; the others are buildings
    MegaTank, MegaTrack, MegaTurret, Bunker, Tower, Generator, Radar, Gate
}

/// <summary>Who fights on the side of the player: a truck of a convoy, or a tank that was freed.</summary>
public enum AllyKind { Truck, Friend }

/// <summary>Where the battle takes place. Every world has its own look and its own effect on the battle.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<World>))]
public enum World { Grassland, Desert, Snow, Night }

[JsonConverter(typeof(JsonStringEnumConverter<PowerUpType>))]
public enum PowerUpType { Health, Shield, FirePower, Speed, Missiles, Drone, Airstrike }

[JsonConverter(typeof(JsonStringEnumConverter<GamePhase>))]
public enum GamePhase { Ready, Playing, Paused, Upgrading, GameOver }

[JsonConverter(typeof(JsonStringEnumConverter<GameEventType>))]
public enum GameEventType
{
    PlayerFire, EnemyFire, MissileFire, DroneFire, JetFire, Airstrike, MineLaid,
    Hit, ArmorHit, WallHit, Blast, Explosion, Kill, PlayerHit,
    PowerUp, UpgradeChosen, LevelUp,
    WaveStart, WaveCleared, BossStart, BossWarning, Charge, Crash, Barrage, Cloak, Reinforcement, BossKill, GameOver,
    Radio, Alarm, MissionStart, MissionComplete, MissionFailed
}

/// <summary>What an enemy does besides driving and aiming. The ones after Detonate are the special attacks of the bosses.</summary>
public enum EnemyAction
{
    None, Fire, LayMine, Detonate,
    MissileSalvo, ShellRing, CallReinforcements, Charge, ScatterMines, Barrage, ShellSpiral, Cloak, ShellFan
}

/// <summary>Something that happened during a frame and that the renderer or the audio reacts to.</summary>
public readonly record struct GameEvent(GameEventType Type, double X, double Y);

/// <summary>Combined player input for one frame. Move and aim are vectors; a zero aim keeps the barrel where it is.
/// Fire is true while the button is held, Missile and Airstrike only in the frame in which the button was pressed.</summary>
public readonly record struct PlayerInput(double MoveX, double MoveY, double AimX, double AimY, bool Fire, bool Missile = false, bool Airstrike = false);

/// <summary>Everything a tank cannot drive through. A tree is a palm in the desert and a pine in the snow.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ObstacleKind>))]
public enum ObstacleKind { Wall, House, Barn, Hedge, IceBlock, Sandbags, Fence, Silo, HayBale, Tree, Rock, Cactus, Igloo, Water }

/// <summary>Something solid on the battlefield. X and Y are the top-left corner; a round one fills the circle inside.</summary>
public readonly record struct Obstacle(double X, double Y, double Width, double Height, ObstacleKind Kind = ObstacleKind.Wall)
{
    public bool IsRound => Kind >= ObstacleKind.Silo;

    /// <summary>Shots fly over water and through a fence, and tanks can see each other across it.</summary>
    public bool StopsShots => Kind is not (ObstacleKind.Water or ObstacleKind.Fence);

    public static Obstacle Round(ObstacleKind kind, double centerX, double centerY, double radius) =>
        new(centerX - radius, centerY - radius, 2 * radius, 2 * radius, kind);
}

/// <summary>Soft sand slows tanks down and on ice they hardly have any grip. The other kinds are only there to look at.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GroundKind>))]
public enum GroundKind { Sand, Ice, Grass, Field, Road }

/// <summary>A piece of ground that is different. X and Y are the top-left corner; sand, ice and grass are round.</summary>
public readonly record struct GroundPatch(double X, double Y, double Width, double Height, GroundKind Kind)
{
    public static GroundPatch Round(GroundKind kind, double centerX, double centerY, double radius) =>
        new(centerX - radius, centerY - radius, 2 * radius, 2 * radius, kind);
}

public abstract class Tank
{
    public const double DefaultRadius = 18;

    /// <summary>A badly damaged tank still drives at this share of its speed.</summary>
    public const double MinSpeedFactor = 0.6;

    public int Id { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double BarrelAngle { get; set; }
    public double Speed { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }

    // How fast it really moves; on snow this lags behind what the driver wants
    public double VelocityX { get; set; }
    public double VelocityY { get; set; }

    public bool IsAlive => Hp > 0;
    public virtual double Radius => DefaultRadius;

    /// <summary>The enemies do not know where it is.</summary>
    public virtual bool IsHidden => false;

    /// <summary>Where the enemies think that the tank is.</summary>
    public virtual (double X, double Y) SeenAt => (X, Y);

    public virtual double EffectiveSpeed =>
        Speed * (MinSpeedFactor + (1 - MinSpeedFactor) * Math.Clamp((double)Hp / MaxHp, 0, 1));
}

public class PlayerTank : Tank
{
    private readonly int[] _upgrades = new int[Upgrade.All.Count];
    private (double X, double Y) _lastSeen;

    public TankType Type { get; init; } = TankType.Of(TankKind.Standard);
    public override double Radius => Type.Radius;

    public int Xp { get; set; }
    public int Level { get; set; } = 1;
    public double FireInterval { get; set; }

    /// <summary>The number of anti-tank missiles that are left.</summary>
    public int Missiles { get; set; }

    /// <summary>The number of airstrikes that the player can call.</summary>
    public int Airstrikes { get; set; }

    // Remaining time of the power-up effects, in seconds
    public double ShieldTime { get; set; }
    public double FirePowerTime { get; set; }
    public double SpeedBoostTime { get; set; }

    /// <summary>How long the enemies still do not see the tank, in seconds.</summary>
    public double HideTime { get; set; }
    public override bool IsHidden => HideTime > 0;
    public override (double X, double Y) SeenAt => IsHidden ? _lastSeen : (X, Y);

    public void Hide(double duration)
    {
        _lastSeen = (X, Y);
        HideTime = duration;
    }

    public int UpgradeLevel(UpgradeType type) => _upgrades[(int)type];
    public void AddUpgrade(UpgradeType type) => _upgrades[(int)type]++;

    public override double EffectiveSpeed =>
        base.EffectiveSpeed * (SpeedBoostTime > 0 ? 1.5 : 1) * (1 + 0.1 * UpgradeLevel(UpgradeType.Engine));

    public double EffectiveFireInterval => LoadingTime * Type.FireIntervalFactor;

    private double LoadingTime =>
        FireInterval * (FirePowerTime > 0 ? 0.5 : 1) * Math.Pow(0.87, UpgradeLevel(UpgradeType.FastLoader));

    /// <summary>The damage of one shell; with a double barrel two of them are fired at once.</summary>
    public int ShellDamage => WeaponDamage(ShellPower * Type.DamageFactor);

    // A drone has a lighter version of the gun of a standard tank, so everything that improves the gun also improves the drone
    public int DroneDamage => WeaponDamage(ShellPower / 2);
    public double DroneFireInterval => LoadingTime / 0.875;

    private double ShellPower
    {
        get
        {
            double damage = Projectile.DefaultDamage + 3 * UpgradeLevel(UpgradeType.HeavyShells);
            return UpgradeLevel(UpgradeType.DoubleBarrel) > 0 ? damage * 0.7 : damage;
        }
    }

    /// <summary>The damage of any weapon with better ammunition.</summary>
    public int WeaponDamage(double damage) => (int)Math.Round(damage * (1 + 0.1 * UpgradeLevel(UpgradeType.Ammunition)));

    /// <summary>What is left of the damage of a hit after the armor and the shield.</summary>
    public int DamageTaken(int damage) => Math.Max(1, (int)Math.Round(
        damage * (ShieldTime > 0 ? 0.5 : 1) * Math.Pow(0.8, UpgradeLevel(UpgradeType.Armor)), MidpointRounding.AwayFromZero));
}

public class EnemyTank : Tank
{
    public EnemyBehavior Behavior { get; set; }
    public EnemyType Type => EnemyType.Of(Behavior);
    public override double Radius => Type.Radius;

    /// <summary>1 or -1: the side this tank strafes to and prefers when it drives around a wall.</summary>
    public int Side { get; set; } = 1;

    public double FireTimer { get; set; }
    public double FireIntervalFactor { get; set; } = 1;
    public double WanderTimer { get; set; }
    public double WanderAngle { get; set; }
    public double StuckTime { get; set; }

    /// <summary>The direction it drives in; null when every direction is blocked.</summary>
    public double? Heading { get; set; }

    /// <summary>Time until it looks for a new heading.</summary>
    public double SteerTimer { get; set; }

    /// <summary>Time until the next special attack of a boss, or the next mine of a minelayer.</summary>
    public double AttackTimer { get; set; } = 3;
    public int AttackCount { get; set; }

    // --- Only for a boss ---

    /// <summary>It shows that a special attack is coming.</summary>
    public bool IsWarning { get; set; }

    /// <summary>It was beaten before and comes back with one more attack.</summary>
    public bool IsVeteran { get; set; }

    // Remaining time of what it is doing, in seconds
    public double ChargeTime { get; set; }
    public double StunTime { get; set; }
    public double CloakTime { get; set; }

    /// <summary>An attack that goes on for a while: how many volleys are left and when the next one comes.</summary>
    public EnemyAction Burst { get; set; }
    public int BurstsLeft { get; set; }
    public double BurstTimer { get; set; }

    /// <summary>Hard to see, and nothing can lock on to it.</summary>
    public bool IsCloaked => CloakTime > 0;

    // --- Only in the campaign ---

    /// <summary>The places that it guards, one after the other. Without them it hunts the player.</summary>
    public IReadOnlyList<(double X, double Y)>? Post { get; set; }
    public int PostIndex { get; set; }

    /// <summary>How long a guard still remembers that it saw someone, in seconds.</summary>
    public double AlertTime { get; set; }

    /// <summary>It fights: it hunts the player, or it is a guard that has seen someone.</summary>
    public bool IsAwake => Carrier?.IsAwake ?? (Post is null || AlertTime > 0);

    /// <summary>It is so far away that nothing about it has to be calculated or drawn.</summary>
    public bool IsAsleep { get; set; }

    /// <summary>Nothing hurts it until the player has destroyed something else first.</summary>
    public bool IsProtected { get; set; }

    /// <summary>Shots fly over it: the hull of a mega tank while its turrets are still there.</summary>
    public bool IsOutOfReach { get; set; }

    /// <summary>The tank that this is a part of, and where it sits on that tank.</summary>
    public EnemyTank? Carrier { get; init; }
    public double OffsetX { get; init; }
    public double OffsetY { get; init; }

    /// <summary>Something can lock on to it, and that makes sense.</summary>
    public bool IsTarget => IsAlive && !IsCloaked && !IsProtected && !IsOutOfReach;

    public override double EffectiveSpeed => base.EffectiveSpeed * (IsCloaked ? 2.2 : 1);
}

/// <summary>A tank or a truck on the side of the player.</summary>
public class AllyTank : Tank
{
    public AllyKind Kind { get; init; }
    public override double Radius => Kind == AllyKind.Truck ? 21 : DefaultRadius;

    public double FireTimer { get; set; }

    /// <summary>It never turns aside for a shot, so the enemies aim at where it is going to be.</summary>
    public override (double X, double Y) SeenAt => (X + 0.7 * VelocityX, Y + 0.7 * VelocityY);

    /// <summary>It takes no part in the battle, because it is locked up or already safe. Nobody shoots at it.</summary>
    public bool IsPassive { get; set; }
}

public class Projectile
{
    public const int DefaultDamage = 10;

    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double Speed { get; set; }
    public double RemainingRange { get; set; }
    public Team OwnerTeam { get; set; }
    public int Damage { get; set; } = DefaultDamage;

    /// <summary>How many times it can still bounce off a wall or anything else.</summary>
    public int Bounces { get; set; }

    /// <summary>A missile steers towards its target and explodes.</summary>
    public bool IsMissile { get; set; }
    public Tank? Target { get; set; }
    public double TurnSpeed { get; set; } // radians per second

    /// <summary>A shell of a mortar explodes: how far that reaches. Zero for the other shots.</summary>
    public double BlastRadius { get; set; }

    /// <summary>Fired by a jet: it flies over obstacles, mines and other shots and hits armor from above.</summary>
    public bool IsFromAir { get; set; }
    public bool IsSpent { get; set; }
}

/// <summary>A mine on the ground. It goes off when the player comes close or shoots at it.</summary>
public class Mine
{
    public const double ArmTime = 0.8;

    public double X { get; set; }
    public double Y { get; set; }
    public double Age { get; set; }
    public bool IsSpent { get; set; }

    public bool IsArmed => Age >= ArmTime;
}

/// <summary>A place where a shell of a barrage is about to come down. The player sees it in time.</summary>
public class Strike
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Delay { get; set; }
    public double Age { get; set; }
}

/// <summary>An attack drone that temporarily helps the player.</summary>
public class Drone
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double OrbitAngle { get; set; }
    public double FireTimer { get; set; }
    public double MissileTimer { get; set; }
    public double RemainingTime { get; set; }
}

/// <summary>A jet of an airstrike. It flies over everything in a straight line.</summary>
public class Jet
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double RemainingRange { get; set; }
    public double GunTimer { get; set; }
    public double MissileTimer { get; set; }
    public int Missiles { get; set; }
}

public class PowerUp
{
    public int Id { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public PowerUpType Type { get; set; }
    public double RemainingTime { get; set; }
}
