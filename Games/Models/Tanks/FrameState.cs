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
    DroneView? Drone,
    JetView[] Jets,
    GameEvent[] Events);

public sealed record TankView(
    int Id, double X, double Y, double Angle, double BarrelAngle, double Radius,
    int Hp, int MaxHp, string Kind, bool Shielded, bool Warning);

public sealed record ShotView(double X, double Y, double Angle, Team Team, bool Missile, bool FromAir);

public sealed record DroneView(double X, double Y, double Angle);

public sealed record JetView(double X, double Y, double Angle);

public sealed record MineView(double X, double Y, bool Armed);

public sealed record PowerUpView(double X, double Y, PowerUpType Type, double RemainingTime);

/// <summary>The static part of the battlefield; only sent when a new map is generated.</summary>
public sealed record MapState(int Id, double Size, World World, IReadOnlyList<Obstacle> Obstacles, IReadOnlyList<GroundPatch> Ground);
