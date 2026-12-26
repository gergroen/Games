using System.Text.Json.Serialization;

namespace Games.Models.Tanks;

[JsonConverter(typeof(JsonStringEnumConverter<Team>))]
public enum Team { Player, Enemy }

[JsonConverter(typeof(JsonStringEnumConverter<EnemyBehavior>))]
public enum EnemyBehavior { Aggressive, Shy, Circler, Sniper, Wanderer, Flanker }

[JsonConverter(typeof(JsonStringEnumConverter<PowerUpType>))]
public enum PowerUpType { Health, Shield, FirePower, Speed, Missiles, Drone }

[JsonConverter(typeof(JsonStringEnumConverter<GamePhase>))]
public enum GamePhase { Ready, Playing, Paused, GameOver }

[JsonConverter(typeof(JsonStringEnumConverter<GameEventType>))]
public enum GameEventType { PlayerFire, EnemyFire, MissileFire, DroneFire, Hit, WallHit, Explosion, Kill, PlayerHit, PowerUp, WaveStart, WaveCleared, LevelUp, GameOver }

/// <summary>Something that happened during a frame and that the renderer or the audio reacts to.</summary>
public readonly record struct GameEvent(GameEventType Type, double X, double Y);

/// <summary>Combined player input for one frame. Move and aim are vectors; a zero aim keeps the barrel where it is.
/// Fire is true while the button is held, Missile only in the frame in which the button was pressed.</summary>
public readonly record struct PlayerInput(double MoveX, double MoveY, double AimX, double AimY, bool Fire, bool Missile = false);

/// <summary>A solid wall. X and Y are the top-left corner.</summary>
public readonly record struct Obstacle(double X, double Y, double Width, double Height);

public abstract class Tank
{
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

    public bool IsAlive => Hp > 0;

    public virtual double EffectiveSpeed =>
        Speed * (MinSpeedFactor + (1 - MinSpeedFactor) * Math.Clamp((double)Hp / MaxHp, 0, 1));
}

public class PlayerTank : Tank
{
    public int Xp { get; set; }
    public int Level { get; set; } = 1;
    public double FireInterval { get; set; }

    /// <summary>The number of anti-tank missiles that are left.</summary>
    public int Missiles { get; set; }

    // Remaining time of the power-up effects, in seconds
    public double ShieldTime { get; set; }
    public double FirePowerTime { get; set; }
    public double SpeedBoostTime { get; set; }

    public override double EffectiveSpeed => base.EffectiveSpeed * (SpeedBoostTime > 0 ? 1.5 : 1);
    public double EffectiveFireInterval => FirePowerTime > 0 ? FireInterval * 0.5 : FireInterval;
}

public class EnemyTank : Tank
{
    public EnemyBehavior Behavior { get; set; }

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
}

public class Projectile
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double Speed { get; set; }
    public double RemainingRange { get; set; }
    public Team OwnerTeam { get; set; }
    public int Damage { get; set; } = 10;

    /// <summary>A missile steers towards its target and explodes.</summary>
    public bool IsMissile { get; set; }
    public EnemyTank? Target { get; set; }
    public bool IsSpent { get; set; }
}

/// <summary>The attack drone that temporarily helps the player.</summary>
public class Drone
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double OrbitAngle { get; set; }
    public double FireTimer { get; set; }
    public double RemainingTime { get; set; }
}

public class PowerUp
{
    public int Id { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public PowerUpType Type { get; set; }
    public double RemainingTime { get; set; }
}
