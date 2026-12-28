using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// The tank battle simulation. It knows nothing about the screen; input comes in and a
/// <see cref="FrameState"/> goes out. This part has what every game needs: the player, upgrades and power-ups.
/// The other parts are Waves (survival), Campaign (missions in an open world), Combat (everything that shoots
/// or explodes) and Airstrike.
/// </summary>
public partial class BattlefieldService
{
    /// <summary>The size of the battlefield in survival; the world of the campaign is bigger.</summary>
    public const double WorldSize = 2500;

    /// <summary>A longer frame (a hidden tab, a hiccup) is cut off here, so nothing jumps across the map.</summary>
    public const double MaxFrameTime = 0.1;

    /// <summary>Longer frames are split up. In one step a shot must not pass through a tank or a wall.</summary>
    private const double MaxStep = 1 / 20.0;

    private const int UpgradeCards = 3;
    private const int HullBonus = 25;
    private const int PlatingBonus = 20;
    private const int RepairPerKill = 4;

    private const int MaxPowerUps = 4;
    private const double PowerUpLifetime = 30;
    private const double PowerUpDropChance = 0.2;
    private const int PowerUpXp = 5;

    private readonly Random _random;
    private readonly List<GameEvent> _events = [];
    private readonly HashSet<TankType> _unlocked = [];
    private double _powerUpTimer;
    private double _bannerTimer;
    private int _announcedTanks, _tanksInBanner; // how many of the new tanks
    private int _choicesLeft;
    private int _nextId = 1;

    public BattlefieldService() : this(new Random()) { }

    public BattlefieldService(Random random)
    {
        _random = random;
        Map = MapGenerator.Generate(random, WorldSize);
        Player = CreatePlayer(0, StartTank);
    }

    public ObstacleMap Map { get; private set; }
    public int MapId { get; private set; } = 1;
    public GamePhase Phase { get; private set; } = GamePhase.Ready;
    public PlayerTank Player { get; private set; }
    public List<EnemyTank> Enemies { get; } = [];
    public List<AllyTank> Allies { get; } = [];
    public List<Projectile> Projectiles { get; } = [];
    public List<Mine> Mines { get; } = [];
    public List<Strike> Strikes { get; } = [];
    public List<PowerUp> PowerUps { get; } = [];
    public List<Drone> Drones { get; } = [];

    public GameMode Mode { get; private set; }
    public int Score { get; private set; }

    /// <summary>How strong the enemies are: the number of the wave, or something like that in the campaign.</summary>
    private int Threat => Campaign?.Threat ?? Wave;

    /// <summary>The world in which a new game starts.</summary>
    public World StartWorld { get; private set; }

    /// <summary>The tank for the next game.</summary>
    public TankType StartTank { get; private set; } = TankType.Of(TankKind.Standard);

    /// <summary>The tanks that the player got during this game.</summary>
    public List<TankType> NewTanks { get; } = [];

    /// <summary>The upgrades that the player can choose from while the phase is Upgrading.</summary>
    public IReadOnlyList<Upgrade> UpgradeChoices { get; private set; } = [];
    public int UpgradesLeft => _choicesLeft;

    /// <summary>Short message for the player, such as "Wave 3", with an optional explanation.</summary>
    public string Banner { get; private set; } = "";
    public string BannerHint { get; private set; } = "";

    /// <summary>Restores what the player reached in earlier visits. Only has an effect before the game starts.</summary>
    public void LoadProgress(int xp, int bestWave = 0, CampaignProgress? campaign = null)
    {
        if (Phase != GamePhase.Ready) return;
        BestWave = bestWave;
        _campaignProgress = campaign;
        Player = CreatePlayer(xp, StartTank);
    }

    /// <summary>Chooses between survival and the campaign. That is only possible before a game.</summary>
    public void SelectMode(GameMode mode)
    {
        if (Phase != GamePhase.Ready || mode == Mode) return;
        Mode = mode;
        if (mode == GameMode.Campaign) OpenCampaign();
        else CloseCampaign();
    }

    /// <summary>Stops the game and goes back to the start, where the player can choose another mode.</summary>
    public void Quit()
    {
        Phase = GamePhase.Ready;
        Clear();
        if (Mode == GameMode.Campaign) OpenCampaign();
        else SetMap(MapGenerator.Generate(_random, WorldSize, StartWorld));
        Player = CreatePlayer(Player.Xp, StartTank);
        Wave = 0;
        Score = 0;
    }

    public bool IsUnlocked(TankType tank) => tank.IsUnlocked(Player.Level, BestWave);

    /// <summary>Chooses the tank for the next game, if the player already has it.</summary>
    public void SelectTank(TankKind kind)
    {
        var tank = TankType.Of(kind);
        if (!IsUnlocked(tank)) return;
        StartTank = tank;
        if (Phase == GamePhase.Ready) Player = CreatePlayer(Player.Xp, tank);
    }

    /// <summary>Chooses the world for the next game. Before the first game it is shown right away.</summary>
    public void SelectWorld(World world)
    {
        StartWorld = world;
        if (Phase == GamePhase.Ready && Mode == GameMode.Survival && Map.World != world) SetMap(MapGenerator.Generate(_random, WorldSize, world));
    }

    /// <summary>Starts a new game on a new map, or goes on with the campaign. XP and level are kept.</summary>
    public void Start()
    {
        if (Mode == GameMode.Campaign) StartCampaign();
        else Start(MapGenerator.Generate(_random, WorldSize, StartWorld));
    }

    /// <summary>What every new game starts with, whatever the mode.</summary>
    private void Begin(ObstacleMap map)
    {
        SetMap(map);
        Clear();
        Player = CreatePlayer(Player.Xp, StartTank);
        NewTanks.Clear();
        _unlocked.UnionWith(TankType.All.Where(IsUnlocked));
        _fireTimer = 0;
        _missileTimer = 0;
        _ramTimer = 0;
        _hideTimer = 0;
        _powerUpTimer = 6;
        Score = 0;
        _announcedTanks = 0;
        Phase = GamePhase.Playing;
    }

    /// <summary>Takes everything of a game away.</summary>
    private void Clear()
    {
        Enemies.Clear();
        Allies.Clear();
        Drones.Clear();
        _events.Clear();
        UpgradeChoices = [];
        _choicesLeft = 0;
        (Banner, BannerHint) = ("", "");
    }

    public void Pause()
    {
        if (Phase == GamePhase.Playing) Phase = GamePhase.Paused;
    }

    public void Resume()
    {
        if (Phase == GamePhase.Paused) Phase = GamePhase.Playing;
    }

    public void Update(double dt, PlayerInput input)
    {
        double remaining = Math.Clamp(dt, 0, MaxFrameTime);
        while (remaining > 1e-6 && Phase == GamePhase.Playing)
        {
            double step = Math.Min(remaining, MaxStep);
            Step(step, input);
            remaining -= step;
        }
    }

    /// <summary>Returns what the renderer needs, including the events since the previous call.</summary>
    public FrameState TakeFrame()
    {
        var frame = new FrameState(
            Phase,
            MapId,
            Campaign?.Darkness ?? (Map.World == World.Night ? 1 : 0),
            ToView(Player, null) with { Shielded = Player.ShieldTime > 0, Cloaked = Player.IsHidden, OwnKind = Player.Type.Kind },
            [.. Enemies.Where(e => !e.IsAsleep).Select(e => ToView(e, e.Behavior) with
            {
                Boss = e.Type.IsBoss && e.IsAwake, Shielded = e.IsProtected, Warning = e.IsWarning, Cloaked = e.IsCloaked, Stunned = e.StunTime > 0
            })],
            [.. Allies.Select(a => ToView(a, null) with { Ally = a.Kind })],
            [.. Projectiles.Select(p => new ShotView(p.X, p.Y, p.Angle, p.OwnerTeam, p.IsMissile, p.IsFromAir))],
            [.. PowerUps.Select(p => new PowerUpView(p.X, p.Y, p.Type, p.RemainingTime))],
            [.. Mines.Select(m => new MineView(m.X, m.Y, m.IsArmed))],
            [.. Strikes.Select(s => new StrikeView(s.X, s.Y, StrikeRadius, Math.Min(1, s.Age / s.Delay)))],
            [.. Drones.Select(d => new DroneView(d.X, d.Y, d.Angle))],
            [.. Jets.Select(j => new JetView(j.X, j.Y, j.Angle))],
            Campaign is null ? [] : [.. Campaign.Markers],
            [.. _events]);
        _events.Clear();
        return frame;
    }

    private void Step(double dt, PlayerInput input)
    {
        UpdatePlayer(dt, input);
        UpdateDrones(dt);
        UpdateJets(dt);
        UpdateAllies(dt);
        UpdateEnemies(dt);
        SeparateTanks();
        UpdateProjectiles(dt);
        ResolveHits();
        UpdateMines(dt);
        UpdateStrikes(dt);
        RemoveSpent();
        if (Phase != GamePhase.Playing) return;
        UpdatePowerUps(dt);
        if (Mode == GameMode.Campaign) UpdateCampaign(dt);
        else UpdateWave(dt);

        _bannerTimer -= dt;
        if (_bannerTimer > 0) return;
        (Banner, BannerHint) = ("", "");
        _announcedTanks = _tanksInBanner;
        if (_announcedTanks == NewTanks.Count) return;
        ShowBanner($"New tank: {string.Join(" and ", NewTanks.Skip(_announcedTanks).Select(t => t.Name))}", 4, "Choose it before your next game");
        _tanksInBanner = NewTanks.Count;
    }

    /// <summary>Goes to another battlefield; everything that lies or flies around stays behind.</summary>
    private void SetMap(ObstacleMap map)
    {
        Map = map;
        MapId++;
        Projectiles.Clear();
        Mines.Clear();
        Strikes.Clear();
        PowerUps.Clear();
        Jets.Clear();
    }

    // --- Player ---

    private PlayerTank CreatePlayer(int xp, TankType type)
    {
        var start = Campaign?.World[PlaceId.Base].Center ?? new Point(WorldSize / 2, WorldSize / 2);
        var player = new PlayerTank
        {
            Type = type,
            X = start.X,
            Y = start.Y,
            Angle = -Math.PI / 2,
            BarrelAngle = -Math.PI / 2,
            Xp = xp,
            Missiles = StartMissiles + type.ExtraMissiles
        };
        foreach (var upgrade in Campaign?.Progress.Upgrades ?? []) player.AddUpgrade(upgrade);
        ApplyLevel(player, PlayerProgression.LevelForXp(xp));
        player.Hp = player.MaxHp;
        return player;
    }

    private static void ApplyLevel(PlayerTank player, int level)
    {
        player.Level = level;
        player.MaxHp = (int)Math.Round(PlayerProgression.MaxHp(level) * player.Type.HpFactor)
            + HullBonus * player.UpgradeLevel(UpgradeType.Hull) + PlatingBonus * player.UpgradeLevel(UpgradeType.Plating);
        player.Speed = PlayerProgression.Speed(level) * player.Type.SpeedFactor;
        player.FireInterval = PlayerProgression.FireInterval(level);
    }

    private void UpdatePlayer(double dt, PlayerInput input)
    {
        if (!Player.IsAlive) return; // in the campaign it comes back
        Player.ShieldTime = Math.Max(0, Player.ShieldTime - dt);
        Player.FirePowerTime = Math.Max(0, Player.FirePowerTime - dt);
        Player.SpeedBoostTime = Math.Max(0, Player.SpeedBoostTime - dt);
        Player.HideTime = Math.Max(0, Player.HideTime - dt);
        _hideTimer -= dt;
        _ramTimer -= dt;

        // Never faster than full speed, also not diagonally
        double magnitude = Math.Sqrt(input.MoveX * input.MoveX + input.MoveY * input.MoveY);
        double speed = Player.EffectiveSpeed / Math.Max(1, magnitude);
        Map.Drive(Player, input.MoveX * speed, input.MoveY * speed, dt);
        if (magnitude > 0.01) Player.Angle = EnemyAi.RotateTowards(Player.Angle, Math.Atan2(input.MoveY, input.MoveX), 10 * dt);

        if (input.AimX != 0 || input.AimY != 0) Player.BarrelAngle = Math.Atan2(input.AimY, input.AimX);

        _fireTimer -= dt;
        if (input.Fire && _fireTimer <= 0)
        {
            FirePlayerShells();
            _fireTimer = Player.EffectiveFireInterval;
        }

        _missileTimer -= dt;
        if (input.Missile && _missileTimer <= 0) FireMissile();
        if (input.Airstrike) CallAirstrike();
    }

    internal void HealPlayer(int hp) => Player.Hp = Math.Min(Player.MaxHp, Player.Hp + hp);

    internal void AddMissiles(int count) => Player.Missiles = Math.Min(MissileCapacity, Player.Missiles + count);

    private void AddAirstrike() => Player.Airstrikes = Math.Min(MaxAirstrikes, Player.Airstrikes + 1);

    internal void AddXp(int xp)
    {
        Player.Xp += xp;
        int level = PlayerProgression.LevelForXp(Player.Xp);
        if (level <= Player.Level) return;

        ApplyLevel(Player, level);
        HealPlayer(20);
        ShowBanner($"Level {level}!", 2);
        AddEvent(GameEventType.LevelUp, Player.X, Player.Y);
        UnlockTanks();
    }

    /// <summary>Call this when the level or the best wave has changed. The message comes when the current one is gone.</summary>
    private void UnlockTanks() => NewTanks.AddRange(TankType.All.Where(t => IsUnlocked(t) && _unlocked.Add(t)));

    // --- Enemies ---

    private EnemyTank AddEnemy(EnemyBehavior behavior, double x, double y, EnemyTank? carrier = null, double offsetX = 0, double offsetY = 0)
    {
        var type = EnemyType.Of(behavior);
        double angle = Math.Atan2(Player.Y - y, Player.X - x);
        int bossHp = Mode == GameMode.Campaign ? Waves.StrongholdHp(Threat) : Waves.BossHp(Threat);
        int hp = (int)((type.IsBoss ? bossHp : Waves.EnemyHp(Threat)) * type.HpFactor);
        var enemy = new EnemyTank
        {
            Id = _nextId++,
            X = x,
            Y = y,
            Angle = angle,
            BarrelAngle = angle,
            Behavior = behavior,
            IsVeteran = type.IsBoss && Waves.IsVeteranBoss(Threat),
            Side = _random.Next(2) == 0 ? -1 : 1,
            SteerTimer = _nextId % 6 / 60.0, // so guards that wake up together do not all look for a way in the same frame
            Speed = Math.Min(90 + 4 * (Threat - 1), 130) * type.SpeedFactor,
            Hp = hp,
            MaxHp = hp,
            FireTimer = 0.5 + _random.NextDouble() * 0.6,
            FireIntervalFactor = Math.Max(0.6, 1.7 - 0.15 * (Threat - 1)),
            Carrier = carrier,
            OffsetX = offsetX,
            OffsetY = offsetY
        };
        Enemies.Add(enemy);
        return enemy;
    }

    /// <summary>What the player gets at the start of a wave or a mission.</summary>
    internal void Resupply()
    {
        AddMissiles(2 * Player.UpgradeLevel(UpgradeType.MissileRack) + Player.Type.MissilesPerWave);
        if (Player.Type.BringsDrone && Drones.Count == 0) LaunchDrone();
    }

    // --- Upgrades ---

    private void OfferUpgrades()
    {
        var limited = Upgrade.All.Where(u => !u.IsEndless && Player.UpgradeLevel(u.Type) < u.MaxLevel).ToArray();
        var endless = Upgrade.All.Where(u => u.IsEndless).ToArray();
        _random.Shuffle(limited);
        _random.Shuffle(endless);
        UpgradeChoices = [.. limited.Concat(endless).Take(UpgradeCards)];
        Phase = GamePhase.Upgrading;
    }

    public void ChooseUpgrade(int index)
    {
        if (Phase != GamePhase.Upgrading || index < 0 || index >= UpgradeChoices.Count) return;

        var type = UpgradeChoices[index].Type;
        ApplyUpgrade(type);
        Campaign?.Keep(type);
        AddEvent(GameEventType.UpgradeChosen, Player.X, Player.Y);
        _choicesLeft--;
        if (_choicesLeft > 0)
        {
            OfferUpgrades();
            return;
        }
        UpgradeChoices = [];
        Phase = GamePhase.Playing;
        if (Mode == GameMode.Survival) PrepareNextWave();
    }

    private void ApplyUpgrade(UpgradeType type)
    {
        Player.AddUpgrade(type);
        ApplyLevel(Player, Player.Level); // for a bigger hull
        switch (type)
        {
            case UpgradeType.Hull: HealPlayer(HullBonus); break;
            case UpgradeType.Plating: HealPlayer(PlatingBonus); break;
            case UpgradeType.DroneBattery or UpgradeType.DroneMissiles: LaunchDrone(); break;
            case UpgradeType.SupplyDrop:
                HealPlayer(Player.MaxHp);
                AddMissiles(MissileCapacity);
                AddAirstrike();
                break;
        }
    }

    internal static string WorldHint(World world) => world switch
    {
        World.Desert => "Soft sand slows every tank down",
        World.Snow => "Careful, it is slippery, most of all on a frozen lake",
        World.Night => "Your headlight follows your barrel",
        _ => "Water stops tanks, but not shells"
    };

    // --- Power-ups ---

    private void UpdatePowerUps(double dt)
    {
        foreach (var powerUp in PowerUps) powerUp.RemainingTime -= dt;
        PowerUps.RemoveAll(p => p.RemainingTime <= 0);

        for (int i = PowerUps.Count - 1; i >= 0; i--)
        {
            var powerUp = PowerUps[i];
            if (!Player.IsAlive || !IsNear(powerUp.X, powerUp.Y, Player.X, Player.Y, 32)) continue;
            PowerUps.RemoveAt(i);
            Collect(powerUp);
        }

        _powerUpTimer -= dt;
        if (_powerUpTimer > 0) return;
        _powerUpTimer = (7 + _random.NextDouble() * 5) * Math.Pow(0.85, Player.UpgradeLevel(UpgradeType.Scouts));
        var (x, y) = FindFreeSpot(200, 700, 0);
        AddPowerUp(x, y);
    }

    private void AddPowerUp(double x, double y)
    {
        if (PowerUps.Count >= MaxPowerUps) return;
        var types = Enum.GetValues<PowerUpType>();
        PowerUps.Add(new PowerUp { Id = _nextId++, X = Math.Round(x), Y = Math.Round(y), Type = types[_random.Next(types.Length)], RemainingTime = PowerUpLifetime });
    }

    private void Collect(PowerUp powerUp)
    {
        switch (powerUp.Type)
        {
            case PowerUpType.Health: HealPlayer(30); break;
            case PowerUpType.Shield: Player.ShieldTime = 15; break;
            case PowerUpType.FirePower: Player.FirePowerTime = 12; break;
            case PowerUpType.Speed: Player.SpeedBoostTime = 10; break;
            case PowerUpType.Missiles: AddMissiles(MissilesPerPowerUp); break;
            case PowerUpType.Drone:
                LaunchDrone();
                if (Drones.Count > 1) ShowBanner($"{Drones.Count} drones", 2);
                break;
            case PowerUpType.Airstrike:
                AddAirstrike();
                ShowBanner("Airstrike ready", 3, "Press Q, gamepad Y or the jet button");
                break;
        }

        Score += 25;
        AddEvent(GameEventType.PowerUp, powerUp.X, powerUp.Y);
        AddXp(PowerUpXp);
    }

    // --- Helpers ---

    /// <summary>Finds a spot where a tank fits, preferably at the given distance from the player.</summary>
    private (double X, double Y) FindFreeSpot(double minDistance, double maxDistance, double enemyClearance, double radius = Tank.DefaultRadius) =>
        FindFreeSpot(new Point(Player.X, Player.Y), minDistance, maxDistance, enemyClearance, radius);

    internal (double X, double Y) FindFreeSpot(Point center, double minDistance, double maxDistance, double enemyClearance, double radius = Tank.DefaultRadius)
    {
        double left = Math.Max(0, center.X - maxDistance), right = Math.Min(Map.Size, center.X + maxDistance);
        double top = Math.Max(0, center.Y - maxDistance), bottom = Math.Min(Map.Size, center.Y + maxDistance);
        (double X, double Y)? fallback = null;
        for (int attempt = 0; attempt < 200 || fallback is null; attempt++)
        {
            double x = left + _random.NextDouble() * (right - left), y = top + _random.NextDouble() * (bottom - top);
            double distance = center.DistanceTo(x, y);
            if (distance < minDistance || !Map.IsFree(x, y, radius + 12) || Campaign?.World.IsFenced(x, y) == true) continue;
            fallback ??= (x, y);
            if (distance <= maxDistance && !Enemies.Any(e => IsNear(x, y, e.X, e.Y, enemyClearance))) return (x, y);
        }
        return fallback.Value;
    }

    internal void ShowBanner(string text, double duration, string hint = "")
    {
        Banner = text;
        BannerHint = hint;
        _bannerTimer = duration;
        _tanksInBanner = _announcedTanks; // a message about a new tank that was still there comes back later
    }

    internal void AddEvent(GameEventType type, double x, double y) => _events.Add(new GameEvent(type, x, y));

    private static bool IsNear(double x1, double y1, double x2, double y2, double distance) =>
        (x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2) < distance * distance;

    private static TankView ToView(Tank tank, EnemyBehavior? kind) => new(
        tank.Id, tank.X, tank.Y, tank.Angle, tank.BarrelAngle, tank.Radius, tank.Hp, tank.MaxHp, kind);
}
