namespace Games.Models.Tanks;

/// <summary>Everything the JavaScript renderer needs to draw one frame.</summary>
public sealed record FrameState(
    GamePhase Phase,
    int MapId,
    TankView Player,
    TankView[] Enemies,
    ShotView[] Shots,
    PowerUpView[] PowerUps,
    DroneView? Drone,
    GameEvent[] Events);

public sealed record TankView(int Id, double X, double Y, double Angle, double BarrelAngle, int Hp, int MaxHp, string Kind, bool Shielded);

public sealed record ShotView(double X, double Y, double Angle, Team Team, bool Missile);

public sealed record DroneView(double X, double Y, double Angle);

public sealed record PowerUpView(double X, double Y, PowerUpType Type, double RemainingTime);

/// <summary>The static part of the battlefield; only sent when a new map is generated.</summary>
public sealed record MapState(int Id, double Size, IReadOnlyList<Obstacle> Obstacles);
