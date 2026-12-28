namespace Games.Models.Tanks;

/// <summary>Everything the JavaScript renderer needs to draw one frame.</summary>
/// <param name="Darkness">From 0, a clear day, to 1, a dark night.</param>
public sealed record FrameState(
    GamePhase Phase,
    int MapId,
    double Darkness,
    TankView Player,
    TankView[] Enemies,
    TankView[] Allies,
    ShotView[] Shots,
    PowerUpView[] PowerUps,
    MineView[] Mines,
    StrikeView[] Strikes,
    DroneView[] Drones,
    JetView[] Jets,
    MarkerView[] Markers,
    GameEvent[] Events);

/// <param name="Kind">The kind of enemy; the others have none.</param>
/// <param name="OwnKind">The kind of tank that the player drives.</param>
/// <param name="Ally">The kind of ally; the others have none.</param>
public sealed record TankView(
    int Id, double X, double Y, double Angle, double BarrelAngle, double Radius, int Hp, int MaxHp, EnemyBehavior? Kind,
    bool Boss = false, bool Shielded = false, bool Warning = false, bool Cloaked = false, bool Stunned = false,
    TankKind OwnKind = TankKind.Standard, AllyKind? Ally = null);

public sealed record ShotView(double X, double Y, double Angle, Team Team, bool Missile, bool FromAir);

public sealed record DroneView(double X, double Y, double Angle);

public sealed record JetView(double X, double Y, double Angle);

public sealed record MineView(double X, double Y, bool Armed);

/// <param name="Progress">From 0 to 1; then the shell comes down.</param>
public sealed record StrikeView(double X, double Y, double Radius, double Progress);

public sealed record PowerUpView(double X, double Y, PowerUpType Type, double RemainingTime);

/// <summary>Something that the player can drive to in the campaign.</summary>
/// <param name="Radius">The size of the ring on the ground; zero without one.</param>
/// <param name="IsTracked">The arrow points to it.</param>
public sealed record MarkerView(double X, double Y, MarkerKind Kind, double Radius, bool IsTracked);

/// <summary>The static part of the battlefield; only sent when a new map is generated.</summary>
/// <param name="Regions">Only for a map with more than one world.</param>
public sealed record MapState(
    int Id, double Size, World World, IReadOnlyList<Obstacle> Obstacles, IReadOnlyList<GroundPatch> Ground,
    Regions? Regions, IReadOnlyList<Point[]> Roads, IReadOnlyList<PlaceView> Places);

/// <summary>A name on the map.</summary>
public sealed record PlaceView(string Name, double X, double Y);
