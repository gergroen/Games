using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Everything that shoots, explodes or does damage.</summary>
public partial class BattlefieldService
{
    private const double HitMargin = 3; // a shot is a bit wider than a point
    private const double MuzzleDistance = 8; // outside the tank
    private const double PlayerShellSpeed = 420;
    private const double EnemyShellSpeed = 270;
    private const double PlayerShellRange = 620;
    private const double EnemyShellRange = 480;

    public const int StartMissiles = 1;
    public const int MaxMissiles = 6;
    private const int MissilesPerPowerUp = 3;
    private const int MissileDamage = 80;
    private const double MissileHitMargin = 8; // also for the shots of a jet, which are fast
    private const double MissileSpeed = 340;
    private const double MissileRange = 800;
    private const double MissileTurnSpeed = 5; // radians per second
    private const double MissileInterval = 0.4;

    private const int BlastDamage = 40;
    private const double BlastRadius = 85;

    private const int DroneDamage = 5;

    private const int KamikazeDamage = 25;
    private const double KamikazeBlastRadius = 75;

    public const int MineDamage = 20;
    private const int MaxMines = 14;
    private const double MineRadius = 14;
    private const double MineTriggerRadius = 34;
    private const double MineBlastRadius = 70;

    /// <summary>From behind means: the shot goes in roughly the same direction as the tank faces.</summary>
    private const double BackArmorAngle = 1.35;

    private const int BossMissileDamage = 15;
    private const double BossMissileSpeed = 190;
    private const double BossMissileRange = 720;
    private const double BossMissileTurnSpeed = 1.4;
    private const int BossRingShells = 14;
    private const int MaxBossHelpers = 4;

    private const int KillXp = 10;
    private const int BossXp = 100;
    private const int BossScore = 500;

    private double _fireTimer;
    private double _missileTimer;

    /// <summary>How many missiles the player can carry.</summary>
    public int MissileCapacity => MaxMissiles + 2 * Player.UpgradeLevel(UpgradeType.MissileRack);

    // --- Player and drone ---

    private void FirePlayerShells()
    {
        int damage = Player.ShellDamage, bounces = Player.UpgradeLevel(UpgradeType.Ricochet);
        double[] offsets = Player.UpgradeLevel(UpgradeType.DoubleBarrel) > 0 ? [-6, 6] : [0];
        foreach (double offset in offsets)
        {
            var shell = Fire(Player, Team.Player, Player.BarrelAngle, damage, offset);
            shell.Bounces = bounces;
        }
        AddEvent(GameEventType.PlayerFire, Projectiles[^1].X, Projectiles[^1].Y);
    }

    /// <summary>Launches a missile at the enemy that fits the aim best. Without an enemy in range it is not wasted.</summary>
    private void FireMissile()
    {
        if (Player.Missiles == 0 || FindTarget(MissileRange) is not { } target) return;

        // Roughly in the direction of the barrel, but never away from the target
        double toTarget = Math.Atan2(target.Y - Player.Y, target.X - Player.X);
        double angle = EnemyAi.RotateTowards(toTarget, Player.BarrelAngle, 0.6);
        Player.Missiles--;
        _missileTimer = MissileInterval;

        var missile = Fire(Player, Team.Player, angle, MissileDamage);
        missile.Speed = MissileSpeed;
        missile.RemainingRange = MissileRange;
        missile.IsMissile = true;
        missile.Target = target;
        missile.TurnSpeed = MissileTurnSpeed;
        AddEvent(GameEventType.MissileFire, missile.X, missile.Y);
    }

    /// <summary>The enemy that fits the aim of the player best.</summary>
    private EnemyTank? FindTarget(double range)
    {
        EnemyTank? best = null;
        double bestScore = double.MaxValue;
        foreach (var enemy in Enemies)
        {
            double dx = enemy.X - Player.X, dy = enemy.Y - Player.Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance > range) continue;

            double offAim = Math.Abs(EnemyAi.AngleDifference(Player.BarrelAngle, Math.Atan2(dy, dx)));
            double score = distance + 400 * offAim + (Map.HasLineOfSight(Player.X, Player.Y, enemy.X, enemy.Y) ? 0 : 600);
            if (score >= bestScore) continue;
            best = enemy;
            bestScore = score;
        }
        return best;
    }

    private void LaunchDrone()
    {
        Drone ??= new Drone { X = Player.X, Y = Player.Y, OrbitAngle = Player.BarrelAngle };
        Drone.RemainingTime = DroneAi.Duration + 10 * Player.UpgradeLevel(UpgradeType.DroneBattery);
    }

    private void UpdateDrone(double dt)
    {
        if (Drone is null) return;
        if (DroneAi.Update(Drone, Player, Enemies, Map, dt))
        {
            Projectiles.Add(new Projectile
            {
                X = Drone.X,
                Y = Drone.Y,
                Angle = Drone.Angle,
                Speed = PlayerShellSpeed,
                RemainingRange = PlayerShellRange,
                OwnerTeam = Team.Player,
                Damage = DroneDamage
            });
            AddEvent(GameEventType.DroneFire, Drone.X, Drone.Y);
        }
        if (Drone.RemainingTime <= 0) Drone = null;
    }

    // --- Enemies ---

    private void UpdateEnemies(double dt)
    {
        // Not foreach: a boss adds enemies
        for (int i = 0; i < Enemies.Count && Phase == GamePhase.Playing; i++)
        {
            var enemy = Enemies[i];
            if (!enemy.IsAlive) continue;

            bool wasWarning = enemy.IsWarning;
            switch (EnemyAi.Update(enemy, Player, Map, _random, dt))
            {
                case EnemyAction.Fire:
                    var shell = Fire(enemy, Team.Enemy, enemy.BarrelAngle + (_random.NextDouble() - 0.5) * 0.14, enemy.Type.ShotDamage);
                    AddEvent(GameEventType.EnemyFire, shell.X, shell.Y);
                    break;
                case EnemyAction.LayMine: LayMine(enemy); break;
                case EnemyAction.Detonate:
                    enemy.Hp = 0;
                    ExplodeKamikaze(enemy);
                    break;
                case EnemyAction.MissileSalvo: FireBossMissiles(enemy); break;
                case EnemyAction.ShellRing: FireShellRing(enemy); break;
                case EnemyAction.CallReinforcements: CallReinforcements(enemy); break;
            }
            if (enemy.IsWarning && !wasWarning) AddEvent(GameEventType.BossWarning, enemy.X, enemy.Y);
        }
    }

    private void LayMine(EnemyTank enemy)
    {
        if (Mines.Count >= MaxMines || Mines.Any(m => IsNear(m.X, m.Y, enemy.X, enemy.Y, 60))) return;
        Mines.Add(new Mine { X = enemy.X, Y = enemy.Y });
        AddEvent(GameEventType.MineLaid, enemy.X, enemy.Y);
    }

    private void FireBossMissiles(EnemyTank boss)
    {
        int count = Math.Min(2 + Wave / Waves.BossInterval, 5);
        for (int i = 0; i < count; i++)
        {
            var missile = Fire(boss, Team.Enemy, boss.BarrelAngle + (i - (count - 1) / 2.0) * 0.6, BossMissileDamage);
            missile.Speed = BossMissileSpeed;
            missile.RemainingRange = BossMissileRange;
            missile.IsMissile = true;
            missile.Target = Player;
            missile.TurnSpeed = BossMissileTurnSpeed;
        }
        AddEvent(GameEventType.MissileFire, boss.X, boss.Y);
    }

    private void FireShellRing(EnemyTank boss)
    {
        for (int i = 0; i < BossRingShells; i++) Fire(boss, Team.Enemy, boss.BarrelAngle + (i + 0.5) * Math.PI * 2 / BossRingShells, boss.Type.ShotDamage);
        AddEvent(GameEventType.EnemyFire, boss.X, boss.Y);
    }

    private void CallReinforcements(EnemyTank boss)
    {
        int count = Math.Min(2, MaxBossHelpers - Enemies.Count(e => e.IsAlive && e != boss));
        for (int i = 0; i < count; i++)
        {
            // Beside the boss, unless there is a wall
            double angle = boss.BarrelAngle + (i == 0 ? 1 : -1) * Math.PI / 2;
            double x = boss.X + Math.Cos(angle) * 75, y = boss.Y + Math.Sin(angle) * 75;
            if (!Map.IsFree(x, y, Tank.DefaultRadius)) (x, y) = FindFreeSpot(350, 700, 60);
            AddEnemy(i == 0 ? EnemyBehavior.Kamikaze : EnemyBehavior.Aggressive, x, y);
            AddEvent(GameEventType.Reinforcement, x, y);
        }
    }

    private void SeparateTanks()
    {
        for (int i = 0; i < Enemies.Count; i++)
        {
            Separate(Player, Enemies[i]);
            for (int j = i + 1; j < Enemies.Count; j++) Separate(Enemies[i], Enemies[j]);
        }
    }

    private void Separate(Tank a, Tank b)
    {
        double minDistance = a.Radius + b.Radius + 2;
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance >= minDistance) return;
        if (distance < 0.01) (dx, dy, distance) = (1, 0, 1);

        // The bigger tank gives way less
        double push = minDistance - distance, share = b.Radius / (a.Radius + b.Radius);
        Map.Move(a, -dx / distance * push * share, -dy / distance * push * share);
        Map.Move(b, dx / distance * push * (1 - share), dy / distance * push * (1 - share));
    }

    // --- Projectiles ---

    private Projectile Fire(Tank tank, Team team, double angle, int damage, double sideOffset = 0)
    {
        bool byPlayer = team == Team.Player;
        double muzzle = tank.Radius + MuzzleDistance;
        var projectile = new Projectile
        {
            X = tank.X + Math.Cos(angle) * muzzle - Math.Sin(angle) * sideOffset,
            Y = tank.Y + Math.Sin(angle) * muzzle + Math.Cos(angle) * sideOffset,
            Angle = angle,
            Speed = byPlayer ? PlayerShellSpeed : EnemyShellSpeed,
            RemainingRange = byPlayer ? PlayerShellRange : EnemyShellRange,
            OwnerTeam = team,
            Damage = damage
        };
        Projectiles.Add(projectile);
        return projectile;
    }

    private void UpdateProjectiles(double dt)
    {
        foreach (var projectile in Projectiles)
        {
            if (projectile.IsMissile) Steer(projectile, dt);

            double distance = projectile.Speed * dt;
            double x = projectile.X + Math.Cos(projectile.Angle) * distance;
            double y = projectile.Y + Math.Sin(projectile.Angle) * distance;
            projectile.RemainingRange -= distance;

            bool hitsWall = !projectile.IsFromAir && !Map.IsFree(x, y, 1);
            if (hitsWall && projectile.Bounces > 0 && projectile.RemainingRange > 0)
            {
                Bounce(projectile, x, y);
                continue;
            }
            if (!hitsWall) (projectile.X, projectile.Y) = (x, y);
            if (!hitsWall && projectile.RemainingRange > 0) continue;

            projectile.IsSpent = true;
            if (projectile.IsMissile) ExplodeMissile(projectile, null);
            else if (hitsWall) AddEvent(GameEventType.WallHit, x, y);
        }
    }

    private void Steer(Projectile missile, double dt)
    {
        if (missile.OwnerTeam == Team.Player && missile.Target is not { IsAlive: true })
        {
            missile.Target = Enemies.Where(e => e.IsAlive)
                .MinBy(e => Math.Pow(e.X - missile.X, 2) + Math.Pow(e.Y - missile.Y, 2));
        }
        if (missile.Target is not { } target) return;

        double toTarget = Math.Atan2(target.Y - missile.Y, target.X - missile.X);
        missile.Angle = EnemyAi.RotateTowards(missile.Angle, toTarget, missile.TurnSpeed * dt);
    }

    /// <summary>Mirrors the direction on the side of the wall that was hit; x and y are where the shot would have gone.</summary>
    private void Bounce(Projectile projectile, double x, double y)
    {
        bool flipX = !Map.IsFree(x, projectile.Y, 1), flipY = !Map.IsFree(projectile.X, y, 1);
        if (!flipX && !flipY) flipX = flipY = true; // exactly on a corner

        double dx = Math.Cos(projectile.Angle) * (flipX ? -1 : 1), dy = Math.Sin(projectile.Angle) * (flipY ? -1 : 1);
        projectile.Angle = Math.Atan2(dy, dx);
        projectile.Bounces--;
        AddEvent(GameEventType.WallHit, projectile.X, projectile.Y);
    }

    private void ResolveHits()
    {
        for (int i = 0; i < Projectiles.Count; i++)
        {
            for (int j = i + 1; j < Projectiles.Count; j++) CollideShots(Projectiles[i], Projectiles[j]);
        }

        foreach (var projectile in Projectiles)
        {
            if (projectile.IsSpent) continue;
            if (projectile.OwnerTeam == Team.Enemy)
            {
                HitPlayer(projectile);
            }
            else
            {
                HitEnemy(projectile);
                if (!projectile.IsSpent && !projectile.IsFromAir) HitMine(projectile);
            }
        }
    }

    /// <summary>Shots stop each other. The missiles and jets of the player are not stopped, but the missiles of a boss can be shot down.</summary>
    private void CollideShots(Projectile a, Projectile b)
    {
        if (a.IsSpent || b.IsSpent || a.OwnerTeam == b.OwnerTeam) return;
        var (byPlayer, byEnemy) = a.OwnerTeam == Team.Player ? (a, b) : (b, a);
        if (byPlayer.IsMissile || byPlayer.IsFromAir || !IsNear(a.X, a.Y, b.X, b.Y, byEnemy.IsMissile ? 20 : 10)) return;

        a.IsSpent = b.IsSpent = true;
        AddEvent(byEnemy.IsMissile ? GameEventType.Explosion : GameEventType.Hit, byEnemy.X, byEnemy.Y);
    }

    private void HitPlayer(Projectile projectile)
    {
        if (!Player.IsAlive || !IsNear(projectile.X, projectile.Y, Player.X, Player.Y, Player.Radius + HitMargin)) return;

        projectile.IsSpent = true;
        if (projectile.IsMissile) AddEvent(GameEventType.Explosion, projectile.X, projectile.Y);
        DamagePlayer(projectile.Damage, projectile.X, projectile.Y);
    }

    private void HitEnemy(Projectile projectile)
    {
        double margin = projectile.IsMissile || projectile.IsFromAir ? MissileHitMargin : HitMargin;
        foreach (var enemy in Enemies)
        {
            if (!enemy.IsAlive || !IsNear(projectile.X, projectile.Y, enemy.X, enemy.Y, enemy.Radius + margin)) continue;

            projectile.IsSpent = true;
            if (projectile.IsMissile)
            {
                ExplodeMissile(projectile, enemy);
            }
            else if (IsStoppedByArmor(projectile, enemy))
            {
                AddEvent(GameEventType.ArmorHit, projectile.X, projectile.Y);
            }
            else
            {
                DamageEnemy(enemy, projectile.Damage);
                if (enemy.IsAlive) AddEvent(GameEventType.Hit, projectile.X, projectile.Y);
            }
            return;
        }
    }

    /// <summary>A heavy tank is only vulnerable from behind and from above; a missile goes through its armor.</summary>
    private static bool IsStoppedByArmor(Projectile projectile, EnemyTank enemy) =>
        enemy.Behavior == EnemyBehavior.Heavy && !projectile.IsFromAir && Math.Abs(EnemyAi.AngleDifference(projectile.Angle, enemy.Angle)) > BackArmorAngle;

    // --- Mines ---

    private void HitMine(Projectile projectile)
    {
        foreach (var mine in Mines)
        {
            if (mine.IsSpent || !IsNear(projectile.X, projectile.Y, mine.X, mine.Y, MineRadius)) continue;
            projectile.IsSpent = true;
            ExplodeMine(mine);
            return;
        }
    }

    private void UpdateMines(double dt)
    {
        foreach (var mine in Mines)
        {
            mine.Age += dt;
            if (!mine.IsSpent && mine.IsArmed && IsNear(mine.X, mine.Y, Player.X, Player.Y, MineTriggerRadius)) ExplodeMine(mine);
        }
    }

    private void ExplodeMine(Mine mine)
    {
        mine.IsSpent = true;
        AddEvent(GameEventType.Explosion, mine.X, mine.Y);
        BlastEnemies(mine.X, mine.Y, MineBlastRadius, null);
        BlastPlayer(mine.X, mine.Y, MineBlastRadius, MineDamage);
    }

    // --- Explosions and damage ---

    /// <summary>Damages the enemy that was hit, and to a lesser extent the ones around it that are not behind a wall.</summary>
    private void ExplodeMissile(Projectile missile, EnemyTank? hit)
    {
        AddEvent(GameEventType.Explosion, missile.X, missile.Y);
        if (missile.OwnerTeam == Team.Enemy) return;
        if (hit is not null) DamageEnemy(hit, missile.Damage);
        BlastEnemies(missile.X, missile.Y, BlastRadius, hit);
    }

    /// <summary>A kamikaze explodes at the player, but also when it is destroyed on the way.</summary>
    private void ExplodeKamikaze(EnemyTank kamikaze)
    {
        AddEvent(GameEventType.Explosion, kamikaze.X, kamikaze.Y);
        BlastEnemies(kamikaze.X, kamikaze.Y, KamikazeBlastRadius, kamikaze);
        BlastPlayer(kamikaze.X, kamikaze.Y, KamikazeBlastRadius, KamikazeDamage);
    }

    private void BlastEnemies(double x, double y, double radius, EnemyTank? except)
    {
        foreach (var enemy in Enemies)
        {
            if (!enemy.IsAlive || enemy == except) continue;
            double reach = radius + enemy.Radius - Tank.DefaultRadius;
            if (IsNear(x, y, enemy.X, enemy.Y, reach) && Map.HasLineOfSight(x, y, enemy.X, enemy.Y)) DamageEnemy(enemy, BlastDamage);
        }
    }

    private void BlastPlayer(double x, double y, double radius, int damage)
    {
        if (IsNear(x, y, Player.X, Player.Y, radius) && Map.HasLineOfSight(x, y, Player.X, Player.Y)) DamagePlayer(damage, x, y);
    }

    private void DamagePlayer(int damage, double x, double y)
    {
        if (!Player.IsAlive) return;
        Player.Hp = Math.Max(0, Player.Hp - Player.DamageTaken(damage));
        AddEvent(GameEventType.PlayerHit, x, y);
        if (Player.IsAlive) return;

        Phase = GamePhase.GameOver;
        (Banner, BannerHint) = ("", "");
        AddEvent(GameEventType.GameOver, Player.X, Player.Y);
    }

    private void DamageEnemy(EnemyTank enemy, int damage)
    {
        enemy.Hp = Math.Max(0, enemy.Hp - damage);
        if (enemy.IsAlive) return;

        bool isBoss = enemy.Behavior == EnemyBehavior.Boss;
        AddEvent(isBoss ? GameEventType.BossKill : GameEventType.Kill, enemy.X, enemy.Y);
        Score += (50 + 10 * Wave) * enemy.Type.ScoreFactor + (isBoss ? BossScore : 0);
        if (Player.IsAlive) HealPlayer(RepairPerKill * Player.UpgradeLevel(UpgradeType.RepairCrew));
        AddXp(isBoss ? BossXp : KillXp);

        if (isBoss) DestroyHelpers();
        else if (_random.NextDouble() < PowerUpDropChance) AddPowerUp(enemy.X, enemy.Y);
        if (enemy.Behavior == EnemyBehavior.Kamikaze) ExplodeKamikaze(enemy);
    }

    /// <summary>The wave ends with the boss: whoever is left goes down with it, without a score.</summary>
    private void DestroyHelpers()
    {
        foreach (var helper in Enemies.Where(e => e.IsAlive))
        {
            helper.Hp = 0;
            AddEvent(GameEventType.Kill, helper.X, helper.Y);
        }
    }

    private void RemoveSpent()
    {
        Projectiles.RemoveAll(p => p.IsSpent);
        Mines.RemoveAll(m => m.IsSpent);
        Enemies.RemoveAll(e => !e.IsAlive);
    }
}
