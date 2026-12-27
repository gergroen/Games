namespace Games.Models.Tanks;

/// <summary>Everything the JavaScript renderer needs to draw one frame.</summary>
public sealed record FrameState(
    GamePhase Phase,
    int MapId,
    TankView Player,
    TankView[] Enemies,
    ShotView[] Shots,
    PowerUpView[] PowerUps,
    MineView[] Mines,
    StrikeView[] Strikes,
    DroneView[] Drones,
    JetView[] Jets,
    GameEvent[] Events);

/// <param name="Kind">The kind of enemy; the player has none.</param>
/// <param name="OwnKind">The kind of tank that the player drives.</param>
public sealed record TankView(
    int Id, double X, double Y, double Angle, double BarrelAngle, double Radius, int Hp, int MaxHp, EnemyBehavior? Kind,
    bool Boss = false, bool Shielded = false, bool Warning = false, bool Cloaked = false, bool Stunned = false,
    TankKind OwnKind = TankKind.Standard);

public sealed record ShotView(double X, double Y, double Angle, Team Team, bool Missile, bool FromAir);

public sealed record DroneView(double X, double Y, double Angle);

public sealed record JetView(double X, double Y, double Angle);

public sealed record MineView(double X, double Y, bool Armed);

/// <param name="Progress">From 0 to 1; then the shell comes down.</param>
public sealed record StrikeView(double X, double Y, double Radius, double Progress);

public sealed record PowerUpView(double X, double Y, PowerUpType Type, double RemainingTime);

/// <summary>The static part of the battlefield; only sent when a new map is generated.</summary>
public sealed record MapState(int Id, double Size, World World, IReadOnlyList<Obstacle> Obstacles, IReadOnlyList<GroundPatch> Ground);
