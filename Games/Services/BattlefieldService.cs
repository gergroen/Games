using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// The tank battle simulation: waves, projectiles, collisions, power-ups and score.
/// It knows nothing about the screen; input comes in and a <see cref="FrameState"/> goes out.
/// </summary>
public class BattlefieldService
{
    public const double WorldSize = 2500;
    public const double TankRadius = 18;

    /// <summary>A longer frame (a hidden tab, a hiccup) is cut off here, so nothing jumps across the map.</summary>
    public const double MaxFrameTime = 0.1;

    /// <summary>Longer frames are split up. In one step a shot must not pass through a tank or a wall.</summary>
    private const double MaxStep = 1 / 20.0;

    private const double HitRadius = 21;
    private const double MuzzleDistance = 26;
    private const int ProjectileDamage = 10;
    private const double PlayerProjectileSpeed = 420;
    private const double EnemyProjectileSpeed = 270;
    private const double PlayerProjectileRange = 620;
    private const double EnemyProjectileRange = 480;

    private const double IntermissionDuration = 3;
    private const double WaveHealFactor = 0.3;

    private const int MaxPowerUps = 4;
    private const double PowerUpLifetime = 30;
    private const double PowerUpDropChance = 0.2;
    private const int KillXp = 10;
    private const int PowerUpXp = 5;

    private readonly Random _random;
    private readonly List<GameEvent> _events = [];
    private double _fireTimer;
    private double _powerUpTimer;
    private double _bannerTimer;
    private int _nextId = 1;

    public BattlefieldService() : this(new Random()) { }

    public BattlefieldService(Random random)
    {
        _random = random;
        Map = ObstacleMap.Generate(random, WorldSize);
        Player = CreatePlayer(0);
    }

    public ObstacleMap Map { get; private set; }
    public int MapId { get; private set; } = 1;
    public GamePhase Phase { get; private set; } = GamePhase.Ready;
    public PlayerTank Player { get; private set; }
    public List<EnemyTank> Enemies { get; } = [];
    public List<Projectile> Projectiles { get; } = [];
    public List<PowerUp> PowerUps { get; } = [];

    public int Wave { get; private set; }
    public int Score { get; private set; }

    /// <summary>Time until the next wave; zero while a wave is being fought.</summary>
    public double IntermissionTime { get; private set; }

    /// <summary>Short message for the player, such as "Wave 3".</summary>
    public string Banner { get; private set; } = "";

    /// <summary>Restores XP from an earlier visit. Only has an effect before the game starts.</summary>
    public void LoadXp(int xp)
    {
        if (Phase == GamePhase.Ready) Player = CreatePlayer(xp);
    }

    /// <summary>Starts a new game on a new map. XP and level are kept.</summary>
    public void Start() => Start(ObstacleMap.Generate(_random, WorldSize));

    internal void Start(ObstacleMap map)
    {
        Map = map;
        MapId++;
        Player = CreatePlayer(Player.Xp);
        Enemies.Clear();
        Projectiles.Clear();
        PowerUps.Clear();
        _events.Clear();
        _fireTimer = 0;
        _powerUpTimer = 6;
        Wave = 0;
        Score = 0;
        IntermissionTime = 1.5;
        ShowBanner("Get ready!", 1.5);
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
            ToView(Player, "Player", Player.ShieldTime > 0),
            [.. Enemies.Select(e => ToView(e, e.Behavior.ToString(), false))],
            [.. Projectiles.Select(p => new ShotView(Math.Round(p.X, 1), Math.Round(p.Y, 1), Math.Round(p.Angle, 3), p.OwnerTeam))],
            [.. PowerUps.Select(p => new PowerUpView(p.X, p.Y, p.Type, Math.Round(p.RemainingTime, 1)))],
            [.. _events]);
        _events.Clear();
        return frame;
    }

    private void Step(double dt, PlayerInput input)
    {
        UpdatePlayer(dt, input);
        UpdateEnemies(dt);
        SeparateTanks();
        UpdateProjectiles(dt);
        ResolveHits();
        if (Phase != GamePhase.Playing) return;
        UpdatePowerUps(dt);
        UpdateWave(dt);

        _bannerTimer -= dt;
        if (_bannerTimer <= 0) Banner = "";
    }

    // --- Player ---

    private static PlayerTank CreatePlayer(int xp)
    {
        int level = PlayerProgression.LevelForXp(xp);
        var player = new PlayerTank { X = WorldSize / 2, Y = WorldSize / 2, Angle = -Math.PI / 2, BarrelAngle = -Math.PI / 2, Xp = xp };
        ApplyLevel(player, level);
        player.Hp = player.MaxHp;
        return player;
    }

    private static void ApplyLevel(PlayerTank player, int level)
    {
        player.Level = level;
        player.MaxHp = PlayerProgression.MaxHp(level);
        player.Speed = PlayerProgression.Speed(level);
        player.FireInterval = PlayerProgression.FireInterval(level);
    }

    private void UpdatePlayer(double dt, PlayerInput input)
    {
        Player.ShieldTime = Math.Max(0, Player.ShieldTime - dt);
        Player.FirePowerTime = Math.Max(0, Player.FirePowerTime - dt);
        Player.SpeedBoostTime = Math.Max(0, Player.SpeedBoostTime - dt);

        double magnitude = Math.Sqrt(input.MoveX * input.MoveX + input.MoveY * input.MoveY);
        if (magnitude > 0.01)
        {
            // Never faster than full speed, also not diagonally
            double distance = Player.EffectiveSpeed * dt / Math.Max(1, magnitude);
            Map.Move(Player, input.MoveX * distance, input.MoveY * distance, TankRadius);
            Player.Angle = EnemyAi.RotateTowards(Player.Angle, Math.Atan2(input.MoveY, input.MoveX), 10 * dt);
        }

        if (input.AimX != 0 || input.AimY != 0) Player.BarrelAngle = Math.Atan2(input.AimY, input.AimX);

        _fireTimer -= dt;
        if (input.Fire && _fireTimer <= 0)
        {
            Fire(Player, Team.Player, 0);
            _fireTimer = Player.EffectiveFireInterval;
        }
    }

    private void AddXp(int xp)
    {
        Player.Xp += xp;
        int level = PlayerProgression.LevelForXp(Player.Xp);
        if (level <= Player.Level) return;

        ApplyLevel(Player, level);
        Player.Hp = Math.Min(Player.MaxHp, Player.Hp + 20);
        ShowBanner($"Level {level}!", 2);
        AddEvent(GameEventType.LevelUp, Player.X, Player.Y);
    }

    // --- Waves and enemies ---

    public static int EnemyCount(int wave) => Math.Min(2 + wave, 12);

    private void UpdateWave(double dt)
    {
        if (Enemies.Count > 0) return;

        if (IntermissionTime <= 0)
        {
            Score += 100 * Wave;
            Player.Hp = Math.Min(Player.MaxHp, Player.Hp + (int)(Player.MaxHp * WaveHealFactor));
            IntermissionTime = IntermissionDuration;
            ShowBanner($"Wave {Wave} cleared!", 2);
            AddEvent(GameEventType.WaveCleared, Player.X, Player.Y);
            return;
        }

        IntermissionTime -= dt;
        if (IntermissionTime <= 0)
        {
            IntermissionTime = 0;
            StartWave(Wave + 1);
        }
    }

    private void StartWave(int wave)
    {
        Wave = wave;
        var behaviors = AvailableBehaviors(wave);
        int hp = Math.Min(40 + 10 * (wave - 1), 140);

        for (int i = 0; i < EnemyCount(wave); i++)
        {
            var (x, y) = FindFreeSpot(600, 1050, 120);
            double angle = Math.Atan2(Player.Y - y, Player.X - x);
            Enemies.Add(new EnemyTank
            {
                Id = _nextId++,
                X = x,
                Y = y,
                Angle = angle,
                BarrelAngle = angle,
                Behavior = behaviors[_random.Next(behaviors.Length)],
                Side = _random.Next(2) == 0 ? -1 : 1,
                Speed = Math.Min(90 + 4 * (wave - 1), 130),
                Hp = hp,
                MaxHp = hp,
                FireTimer = 0.5 + _random.NextDouble() * 0.6,
                FireIntervalFactor = Math.Max(0.6, 1.7 - 0.15 * (wave - 1))
            });
        }

        ShowBanner($"Wave {wave}", 2);
        AddEvent(GameEventType.WaveStart, Player.X, Player.Y);
    }

    /// <summary>Each of the first waves introduces new behaviour, so the player can get to know it.</summary>
    private static EnemyBehavior[] AvailableBehaviors(int wave) => wave switch
    {
        1 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer],
        2 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler],
        3 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler, EnemyBehavior.Flanker, EnemyBehavior.Shy],
        _ => Enum.GetValues<EnemyBehavior>()
    };

    private void UpdateEnemies(double dt)
    {
        foreach (var enemy in Enemies)
        {
            if (EnemyAi.Update(enemy, Player, Map, _random, dt))
            {
                Fire(enemy, Team.Enemy, (_random.NextDouble() - 0.5) * 0.14);
            }
        }
    }

    private void SeparateTanks()
    {
        const double minDistance = TankRadius * 2 + 2;
        for (int i = 0; i < Enemies.Count; i++)
        {
            Separate(Player, Enemies[i], minDistance);
            for (int j = i + 1; j < Enemies.Count; j++) Separate(Enemies[i], Enemies[j], minDistance);
        }
    }

    private void Separate(Tank a, Tank b, double minDistance)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance >= minDistance) return;
        if (distance < 0.01) (dx, dy, distance) = (1, 0, 1);

        double push = (minDistance - distance) / 2;
        Map.Move(a, -dx / distance * push, -dy / distance * push, TankRadius);
        Map.Move(b, dx / distance * push, dy / distance * push, TankRadius);
    }

    // --- Projectiles ---

    private void Fire(Tank tank, Team team, double spread)
    {
        double angle = tank.BarrelAngle + spread;
        bool byPlayer = team == Team.Player;
        var projectile = new Projectile
        {
            X = tank.X + Math.Cos(angle) * MuzzleDistance,
            Y = tank.Y + Math.Sin(angle) * MuzzleDistance,
            Angle = angle,
            Speed = byPlayer ? PlayerProjectileSpeed : EnemyProjectileSpeed,
            RemainingRange = byPlayer ? PlayerProjectileRange : EnemyProjectileRange,
            OwnerTeam = team
        };
        Projectiles.Add(projectile);
        AddEvent(byPlayer ? GameEventType.PlayerFire : GameEventType.EnemyFire, projectile.X, projectile.Y);
    }

    private void UpdateProjectiles(double dt)
    {
        foreach (var projectile in Projectiles)
        {
            double distance = projectile.Speed * dt;
            projectile.X += Math.Cos(projectile.Angle) * distance;
            projectile.Y += Math.Sin(projectile.Angle) * distance;
            projectile.RemainingRange -= distance;

            if (projectile.RemainingRange <= 0)
            {
                projectile.IsSpent = true;
            }
            else if (!Map.IsFree(projectile.X, projectile.Y, 1))
            {
                projectile.IsSpent = true;
                AddEvent(GameEventType.WallHit, projectile.X, projectile.Y);
            }
        }
    }

    private void ResolveHits()
    {
        for (int i = 0; i < Projectiles.Count; i++)
        {
            for (int j = i + 1; j < Projectiles.Count; j++)
            {
                var a = Projectiles[i];
                var b = Projectiles[j];
                if (a.IsSpent || b.IsSpent || a.OwnerTeam == b.OwnerTeam || !IsNear(a.X, a.Y, b.X, b.Y, 10)) continue;
                a.IsSpent = b.IsSpent = true;
                AddEvent(GameEventType.Hit, a.X, a.Y);
            }
        }

        foreach (var projectile in Projectiles)
        {
            if (projectile.IsSpent) continue;
            if (projectile.OwnerTeam == Team.Enemy) HitPlayer(projectile);
            else HitEnemy(projectile);
        }

        Projectiles.RemoveAll(p => p.IsSpent);
        Enemies.RemoveAll(e => !e.IsAlive);
    }

    private void HitPlayer(Projectile projectile)
    {
        if (!Player.IsAlive || !IsNear(projectile.X, projectile.Y, Player.X, Player.Y, HitRadius)) return;

        projectile.IsSpent = true;
        Player.Hp = Math.Max(0, Player.Hp - (Player.ShieldTime > 0 ? ProjectileDamage / 2 : ProjectileDamage));
        AddEvent(GameEventType.PlayerHit, projectile.X, projectile.Y);
        if (Player.IsAlive) return;

        Phase = GamePhase.GameOver;
        Banner = "";
        AddEvent(GameEventType.GameOver, Player.X, Player.Y);
    }

    private void HitEnemy(Projectile projectile)
    {
        foreach (var enemy in Enemies)
        {
            if (!enemy.IsAlive || !IsNear(projectile.X, projectile.Y, enemy.X, enemy.Y, HitRadius)) continue;

            projectile.IsSpent = true;
            enemy.Hp = Math.Max(0, enemy.Hp - ProjectileDamage);
            if (enemy.IsAlive)
            {
                AddEvent(GameEventType.Hit, projectile.X, projectile.Y);
                return;
            }

            AddEvent(GameEventType.Kill, enemy.X, enemy.Y);
            Score += 50 + 10 * Wave;
            AddXp(KillXp);
            if (_random.NextDouble() < PowerUpDropChance) AddPowerUp(enemy.X, enemy.Y);
            return;
        }
    }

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
        _powerUpTimer = 7 + _random.NextDouble() * 5;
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
            case PowerUpType.Health: Player.Hp = Math.Min(Player.MaxHp, Player.Hp + 30); break;
            case PowerUpType.Shield: Player.ShieldTime = 15; break;
            case PowerUpType.FirePower: Player.FirePowerTime = 12; break;
            case PowerUpType.Speed: Player.SpeedBoostTime = 10; break;
        }

        Score += 25;
        AddEvent(GameEventType.PowerUp, powerUp.X, powerUp.Y);
        AddXp(PowerUpXp);
    }

    // --- Helpers ---

    /// <summary>Finds a spot outside the walls, preferably at the given distance from the player.</summary>
    private (double X, double Y) FindFreeSpot(double minDistance, double maxDistance, double enemyClearance)
    {
        (double X, double Y)? fallback = null;
        for (int attempt = 0; attempt < 200 || fallback is null; attempt++)
        {
            double x = _random.NextDouble() * WorldSize, y = _random.NextDouble() * WorldSize;
            if (!Map.IsFree(x, y, TankRadius + 12)) continue;

            double dx = x - Player.X, dy = y - Player.Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < minDistance) continue;
            fallback ??= (x, y);
            if (distance <= maxDistance && !Enemies.Any(e => IsNear(x, y, e.X, e.Y, enemyClearance))) return (x, y);
        }
        return fallback.Value;
    }

    private void ShowBanner(string text, double duration)
    {
        Banner = text;
        _bannerTimer = duration;
    }

    private void AddEvent(GameEventType type, double x, double y) => _events.Add(new GameEvent(type, Math.Round(x, 1), Math.Round(y, 1)));

    private static bool IsNear(double x1, double y1, double x2, double y2, double distance) =>
        (x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2) < distance * distance;

    private static TankView ToView(Tank tank, string kind, bool shielded) => new(
        tank.Id, Math.Round(tank.X, 1), Math.Round(tank.Y, 1), Math.Round(tank.Angle, 3), Math.Round(tank.BarrelAngle, 3),
        tank.Hp, tank.MaxHp, kind, shielded);
}
