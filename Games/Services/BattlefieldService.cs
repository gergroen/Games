using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// The tank battle simulation. It knows nothing about the screen; input comes in and a
/// <see cref="FrameState"/> goes out. This part has the course of the game: the player, waves,
/// upgrades and power-ups. Everything that shoots or explodes is in BattlefieldService.Combat.cs,
/// except the airstrike, which has its own file.
/// </summary>
public partial class BattlefieldService
{
    public const double WorldSize = 2500;

    /// <summary>A longer frame (a hidden tab, a hiccup) is cut off here, so nothing jumps across the map.</summary>
    public const double MaxFrameTime = 0.1;

    /// <summary>Longer frames are split up. In one step a shot must not pass through a tank or a wall.</summary>
    private const double MaxStep = 1 / 20.0;

    /// <summary>The pause before the player chooses an upgrade, and again before the next wave.</summary>
    private const double IntermissionDuration = 1.5;
    private const double WaveHealFactor = 0.3;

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
    public List<Projectile> Projectiles { get; } = [];
    public List<Mine> Mines { get; } = [];
    public List<Strike> Strikes { get; } = [];
    public List<PowerUp> PowerUps { get; } = [];
    public List<Drone> Drones { get; } = [];

    public int Wave { get; private set; }
    public int Score { get; private set; }

    /// <summary>The world in which a new game starts.</summary>
    public World StartWorld { get; private set; }

    /// <summary>The tank for the next game.</summary>
    public TankType StartTank { get; private set; } = TankType.Of(TankKind.Standard);

    /// <summary>The highest wave that the player ever reached.</summary>
    public int BestWave { get; private set; }

    /// <summary>The tanks that the player got during this game.</summary>
    public List<TankType> NewTanks { get; } = [];

    /// <summary>The upgrades that the player can choose from while the phase is Upgrading.</summary>
    public IReadOnlyList<Upgrade> UpgradeChoices { get; private set; } = [];
    public int UpgradesLeft => _choicesLeft;

    /// <summary>Time until the next wave or upgrade; zero while a wave is being fought.</summary>
    public double IntermissionTime { get; private set; }

    /// <summary>Short message for the player, such as "Wave 3", with an optional explanation.</summary>
    public string Banner { get; private set; } = "";
    public string BannerHint { get; private set; } = "";

    /// <summary>Restores what the player reached in earlier visits. Only has an effect before the game starts.</summary>
    public void LoadProgress(int xp, int bestWave = 0)
    {
        if (Phase != GamePhase.Ready) return;
        BestWave = bestWave;
        Player = CreatePlayer(xp, StartTank);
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
        if (Phase == GamePhase.Ready && Map.World != world) SetMap(MapGenerator.Generate(_random, WorldSize, world));
    }

    /// <summary>Starts a new game on a new map. XP and level are kept.</summary>
    public void Start() => Start(MapGenerator.Generate(_random, WorldSize, StartWorld));

    internal void Start(ObstacleMap map)
    {
        SetMap(map);
        Player = CreatePlayer(Player.Xp, StartTank);
        NewTanks.Clear();
        _unlocked.UnionWith(TankType.All.Where(IsUnlocked));
        Enemies.Clear();
        _events.Clear();
        Drones.Clear();
        UpgradeChoices = [];
        _choicesLeft = 0;
        _fireTimer = 0;
        _missileTimer = 0;
        _ramTimer = 0;
        _hideTimer = 0;
        _powerUpTimer = 6;
        Wave = 0;
        Score = 0;
        IntermissionTime = IntermissionDuration;
        _announcedTanks = 0;
        ShowBanner("Get ready!", 1.5, WorldHint(map.World));
        Phase = GamePhase.Playing;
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
            ToView(Player, null) with { Shielded = Player.ShieldTime > 0, Cloaked = Player.IsHidden, OwnKind = Player.Type.Kind },
            [.. Enemies.Select(e => ToView(e, e.Behavior) with { Boss = e.Type.IsBoss, Warning = e.IsWarning, Cloaked = e.IsCloaked, Stunned = e.StunTime > 0 })],
            [.. Projectiles.Select(p => new ShotView(p.X, p.Y, p.Angle, p.OwnerTeam, p.IsMissile, p.IsFromAir))],
            [.. PowerUps.Select(p => new PowerUpView(p.X, p.Y, p.Type, p.RemainingTime))],
            [.. Mines.Select(m => new MineView(m.X, m.Y, m.IsArmed))],
            [.. Strikes.Select(s => new StrikeView(s.X, s.Y, StrikeRadius, Math.Min(1, s.Age / s.Delay)))],
            [.. Drones.Select(d => new DroneView(d.X, d.Y, d.Angle))],
            [.. Jets.Select(j => new JetView(j.X, j.Y, j.Angle))],
            [.. _events]);
        _events.Clear();
        return frame;
    }

    private void Step(double dt, PlayerInput input)
    {
        UpdatePlayer(dt, input);
        UpdateDrones(dt);
        UpdateJets(dt);
        UpdateEnemies(dt);
        SeparateTanks();
        UpdateProjectiles(dt);
        ResolveHits();
        UpdateMines(dt);
        UpdateStrikes(dt);
        RemoveSpent();
        if (Phase != GamePhase.Playing) return;
        UpdatePowerUps(dt);
        UpdateWave(dt);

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

    private static PlayerTank CreatePlayer(int xp, TankType type)
    {
        var player = new PlayerTank
        {
            Type = type,
            X = WorldSize / 2,
            Y = WorldSize / 2,
            Angle = -Math.PI / 2,
            BarrelAngle = -Math.PI / 2,
            Xp = xp,
            Missiles = StartMissiles + type.ExtraMissiles
        };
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

    private void HealPlayer(int hp) => Player.Hp = Math.Min(Player.MaxHp, Player.Hp + hp);

    private void AddMissiles(int count) => Player.Missiles = Math.Min(MissileCapacity, Player.Missiles + count);

    private void AddAirstrike() => Player.Airstrikes = Math.Min(MaxAirstrikes, Player.Airstrikes + 1);

    private void AddXp(int xp)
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

    // --- Waves ---

    private void UpdateWave(double dt)
    {
        if (Enemies.Count > 0) return;

        if (IntermissionTime <= 0)
        {
            ClearWave();
            return;
        }

        IntermissionTime -= dt;
        if (IntermissionTime > 0) return;
        IntermissionTime = 0;
        if (_choicesLeft > 0) OfferUpgrades();
        else StartWave(Wave + 1);
    }

    private void ClearWave()
    {
        bool wasBoss = Waves.IsBossWave(Wave);
        Score += 100 * Wave;
        HealPlayer(wasBoss ? Player.MaxHp : (int)(Player.MaxHp * WaveHealFactor));
        if (wasBoss) AddMissiles(MissileCapacity);

        // Nobody is defeated by an enemy that is already gone
        Projectiles.RemoveAll(p => p.OwnerTeam == Team.Enemy);
        Mines.Clear();
        Strikes.Clear();

        _choicesLeft = wasBoss ? 2 : 1;
        IntermissionTime = IntermissionDuration;
        ShowBanner(wasBoss ? "Boss defeated!" : $"Wave {Wave} cleared!", IntermissionDuration);
        AddEvent(GameEventType.WaveCleared, Player.X, Player.Y);
    }

    private void StartWave(int wave)
    {
        Wave = wave;
        BestWave = Math.Max(BestWave, wave);
        AddMissiles(2 * Player.UpgradeLevel(UpgradeType.MissileRack) + Player.Type.MissilesPerWave);
        if (Player.Type.BringsDrone && Drones.Count == 0) LaunchDrone();

        foreach (var behavior in Waves.Compose(wave, _random))
        {
            var (x, y) = FindFreeSpot(600, 1050, 120, EnemyType.Of(behavior).Radius);
            AddEnemy(behavior, x, y);
        }

        bool isBoss = Waves.IsBossWave(wave);
        string hint = Waves.Hint(wave);
        ShowBanner(isBoss ? $"Wave {wave}: the {Waves.BossOf(wave)}" : $"Wave {wave}", hint == "" ? 2 : 4, hint);
        AddEvent(isBoss ? GameEventType.BossStart : GameEventType.WaveStart, Player.X, Player.Y);
        UnlockTanks();
    }

    private void AddEnemy(EnemyBehavior behavior, double x, double y)
    {
        var type = EnemyType.Of(behavior);
        double angle = Math.Atan2(Player.Y - y, Player.X - x);
        int hp = (int)((type.IsBoss ? Waves.BossHp(Wave) : Waves.EnemyHp(Wave)) * type.HpFactor);
        Enemies.Add(new EnemyTank
        {
            Id = _nextId++,
            X = x,
            Y = y,
            Angle = angle,
            BarrelAngle = angle,
            Behavior = behavior,
            IsVeteran = type.IsBoss && Waves.IsVeteranBoss(Wave),
            Side = _random.Next(2) == 0 ? -1 : 1,
            Speed = Math.Min(90 + 4 * (Wave - 1), 130) * type.SpeedFactor,
            Hp = hp,
            MaxHp = hp,
            FireTimer = 0.5 + _random.NextDouble() * 0.6,
            FireIntervalFactor = Math.Max(0.6, 1.7 - 0.15 * (Wave - 1))
        });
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

        ApplyUpgrade(UpgradeChoices[index].Type);
        AddEvent(GameEventType.UpgradeChosen, Player.X, Player.Y);
        _choicesLeft--;
        if (_choicesLeft > 0) OfferUpgrades();
        else FinishUpgrading();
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

    /// <summary>Continues with the next wave; after a boss that is in another world.</summary>
    private void FinishUpgrading()
    {
        _choicesLeft = 0;
        UpgradeChoices = [];
        IntermissionTime = IntermissionDuration;
        Phase = GamePhase.Playing;
        if (!Waves.IsBossWave(Wave)) return;

        var worlds = Enum.GetValues<World>();
        var world = worlds[((int)Map.World + 1) % worlds.Length];
        SetMap(MapGenerator.Generate(_random, WorldSize, world));
        (Player.X, Player.Y) = (WorldSize / 2, WorldSize / 2);
        (Player.VelocityX, Player.VelocityY) = (0, 0);
        IntermissionTime = 2 * IntermissionDuration;
        ShowBanner(world.ToString(), IntermissionTime, WorldHint(world));
    }

    private static string WorldHint(World world) => world switch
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
            if (!IsNear(powerUp.X, powerUp.Y, Player.X, Player.Y, 32)) continue;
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
    private (double X, double Y) FindFreeSpot(double minDistance, double maxDistance, double enemyClearance, double radius = Tank.DefaultRadius)
    {
        (double X, double Y)? fallback = null;
        for (int attempt = 0; attempt < 200 || fallback is null; attempt++)
        {
            double x = _random.NextDouble() * WorldSize, y = _random.NextDouble() * WorldSize;
            if (!Map.IsFree(x, y, radius + 12)) continue;

            double dx = x - Player.X, dy = y - Player.Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < minDistance) continue;
            fallback ??= (x, y);
            if (distance <= maxDistance && !Enemies.Any(e => IsNear(x, y, e.X, e.Y, enemyClearance))) return (x, y);
        }
        return fallback.Value;
    }

    private void ShowBanner(string text, double duration, string hint = "")
    {
        Banner = text;
        BannerHint = hint;
        _bannerTimer = duration;
        _tanksInBanner = _announcedTanks; // a message about a new tank that was still there comes back later
    }

    private void AddEvent(GameEventType type, double x, double y) => _events.Add(new GameEvent(type, x, y));

    private static bool IsNear(double x1, double y1, double x2, double y2, double distance) =>
        (x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2) < distance * distance;

    private static TankView ToView(Tank tank, EnemyBehavior? kind) => new(
        tank.Id, tank.X, tank.Y, tank.Angle, tank.BarrelAngle, tank.Radius, tank.Hp, tank.MaxHp, kind);
}
