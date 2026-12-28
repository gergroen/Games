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

    public const int MaxDrones = 2;
    private const double DroneBarrelOffset = 4;
    private const int DroneMissileDamage = 40;
    private const double DroneMissileInterval = 6; // at the first level of the upgrade

    private const double RamInterval = 0.6;
    private const double RamSpeed = 40; // towards the enemy; pushing slowly does nothing
    private const double HideInterval = 8;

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
    private const int ChargeDamage = 30;
    private const int ScatteredMines = 5;
    private const double SpiralTurn = 0.28; // between two volleys, in radians
    private const int FanShells = 5;
    private const double FanSpread = 0.2;

    private const int BarrageShells = 6;
    public const double StrikeDelay = 1.3; // for the first shell of a barrage; the others follow quickly
    private const double StrikeInterval = 0.16;
    private const double StrikeRadius = 62;
    private const int StrikeDamage = 18;

    private const int KillXp = 10;
    private const int BossXp = 100;
    private const int BossScore = 500;

    private double _fireTimer;
    private double _missileTimer;
    private double _ramTimer;
    private double _hideTimer;

    /// <summary>How many missiles the player can carry.</summary>
    public int MissileCapacity => MaxMissiles + 2 * Player.UpgradeLevel(UpgradeType.MissileRack);

    // --- Player and drones ---

    private void FirePlayerShells()
    {
        int damage = Player.ShellDamage, bounces = Player.UpgradeLevel(UpgradeType.Ricochet);
        double[] offsets = Player.UpgradeLevel(UpgradeType.DoubleBarrel) > 0 ? [-6, 6] : [0];
        foreach (double offset in offsets)
        {
            var shell = Fire(Player, Team.Player, Player.BarrelAngle, damage, offset);
            shell.Bounces = bounces;
            shell.BlastRadius = Player.Type.BlastRadius;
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

        Launch(Fire(Player, Team.Player, angle, Player.WeaponDamage(MissileDamage)), target);
    }

    /// <summary>Turns a shot of the player or a drone into a missile.</summary>
    private void Launch(Projectile missile, EnemyTank target)
    {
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
            if (distance > range || !enemy.IsTarget) continue;

            double offAim = Math.Abs(EnemyAi.AngleDifference(Player.BarrelAngle, Math.Atan2(dy, dx)));
            double score = distance + 400 * offAim + (Map.HasLineOfSight(Player.X, Player.Y, enemy.X, enemy.Y) ? 0 : 600);
            if (score >= bestScore) continue;
            best = enemy;
            bestScore = score;
        }
        return best;
    }

    /// <summary>Another drone joins, if there is room, and all of them stay for the full time again.</summary>
    private void LaunchDrone()
    {
        int count = Drones.Count;
        if (count < MaxDrones)
        {
            Drones.Add(new Drone
            {
                X = Player.X,
                Y = Player.Y,
                OrbitAngle = count == 0 ? Player.BarrelAngle : DronePlace(Drones[0].OrbitAngle, count, count + 1),
                MissileTimer = DroneMissileInterval * count / MaxDrones // one after the other
            });
        }

        double time = PlayerProgression.DroneTime(Player.Level) + 10 * Player.UpgradeLevel(UpgradeType.DroneBattery);
        foreach (var drone in Drones) drone.RemainingTime = time;
    }

    /// <summary>The drones spread evenly around the player, behind the first one.</summary>
    private static double DronePlace(double first, int index, int count) => first + index * Math.PI * 2 / count;

    private void UpdateDrones(double dt)
    {
        if (Drones.Count == 0) return;

        double first = Drones[0].OrbitAngle + DroneAi.OrbitSpeed * dt;
        int missiles = Player.UpgradeLevel(UpgradeType.DroneMissiles);
        for (int i = 0; i < Drones.Count; i++)
        {
            var drone = Drones[i];
            if (DroneAi.Update(drone, DronePlace(first, i, Drones.Count), Player, Enemies, Map, dt) is not { } target) continue;

            if (drone.FireTimer <= 0) FireDroneShells(drone);
            if (missiles == 0 || drone.MissileTimer > 0) continue;
            drone.MissileTimer = DroneMissileInterval / missiles;
            Launch(Fire(drone, Player.WeaponDamage(DroneMissileDamage)), target);
        }
        Drones.RemoveAll(d => d.RemainingTime <= 0);
    }

    private void FireDroneShells(Drone drone)
    {
        drone.FireTimer = Player.DroneFireInterval;
        double[] offsets = Player.UpgradeLevel(UpgradeType.DoubleBarrel) > 0 ? [-DroneBarrelOffset, DroneBarrelOffset] : [0];
        foreach (double offset in offsets)
        {
            var shell = Fire(drone, Player.DroneDamage, offset);
            shell.Bounces = Player.UpgradeLevel(UpgradeType.Ricochet);
        }
        AddEvent(GameEventType.DroneFire, drone.X, drone.Y);
    }

    // --- Enemies ---

    private void UpdateEnemies(double dt)
    {
        // Not foreach: a boss adds enemies
        for (int i = 0; i < Enemies.Count && Phase == GamePhase.Playing; i++)
        {
            var enemy = Enemies[i];
            if (!enemy.IsAlive) continue;

            var target = ChooseTarget(enemy);
            if (Campaign is not null && IsOnGuard(enemy, target, dt)) continue;

            bool wasWarning = enemy.IsWarning, wasStunned = enemy.StunTime > 0, wasCloaked = enemy.IsCloaked;
            switch (EnemyAi.Update(enemy, target, Map, _random, dt))
            {
                case EnemyAction.Fire:
                    var shell = Fire(enemy, Team.Enemy, enemy.BarrelAngle + (_random.NextDouble() - 0.5) * 0.14, enemy.Type.ShotDamage);
                    AddEvent(GameEventType.EnemyFire, shell.X, shell.Y);
                    break;
                case EnemyAction.LayMine: LayMine(enemy.X, enemy.Y); break;
                case EnemyAction.Detonate:
                    enemy.Hp = 0;
                    ExplodeKamikaze(enemy);
                    break;
                case EnemyAction.MissileSalvo: FireBossMissiles(enemy); break;
                case EnemyAction.ShellRing: FireShellRing(enemy); break;
                case EnemyAction.CallReinforcements: CallReinforcements(enemy); break;
                case EnemyAction.Charge: AddEvent(GameEventType.Charge, enemy.X, enemy.Y); break;
                case EnemyAction.ScatterMines: ScatterMines(enemy); break;
                case EnemyAction.Barrage: StartBarrage(enemy); break;
                case EnemyAction.ShellSpiral: FireSpiral(enemy); break;
                case EnemyAction.ShellFan: FireFan(enemy); break;
            }
            if (enemy.IsWarning && !wasWarning) AddEvent(GameEventType.BossWarning, enemy.X, enemy.Y);
            if (enemy.StunTime > 0 && !wasStunned) AddEvent(GameEventType.Crash, enemy.X, enemy.Y);
            if (enemy.IsCloaked != wasCloaked) AddEvent(GameEventType.Cloak, enemy.X, enemy.Y);
            if (enemy.ChargeTime > 0) RamPlayer(enemy);
        }
        foreach (var part in Enemies) if (part.Carrier is not null) MoveWithCarrier(part);
    }

    /// <summary>The nearest one it can see, but rather the player than an ally.</summary>
    private Tank ChooseTarget(EnemyTank enemy)
    {
        if (Allies.Count == 0) return Player;
        Tank best = Player;
        double bestDistance = Player.IsAlive ? 0.8 * Distance(enemy, Player) : double.MaxValue;
        foreach (var ally in Allies)
        {
            double distance = Distance(enemy, ally);
            if (!ally.IsAlive || ally.IsPassive || distance >= bestDistance) continue;
            best = ally;
            bestDistance = distance;
        }
        return best;
    }

    private static void MoveWithCarrier(EnemyTank part)
    {
        var carrier = part.Carrier!;
        double cos = Math.Cos(carrier.Angle), sin = Math.Sin(carrier.Angle);
        part.X = carrier.X + part.OffsetX * cos - part.OffsetY * sin;
        part.Y = carrier.Y + part.OffsetX * sin + part.OffsetY * cos;
        part.Angle = carrier.Angle;
    }

    private void LayMine(double x, double y)
    {
        if (Mines.Count >= MaxMines || Mines.Any(m => IsNear(m.X, m.Y, x, y, 60))) return;
        Mines.Add(new Mine { X = x, Y = y });
        AddEvent(GameEventType.MineLaid, x, y);
    }

    private void FireBossMissiles(EnemyTank boss)
    {
        int count = Math.Min(2 + Threat / Waves.BossInterval, 5);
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
            // Beside the boss, unless something is in the way
            double angle = boss.BarrelAngle + (i == 0 ? 1 : -1) * Math.PI / 2;
            double distance = boss.Radius + 35;
            double x = boss.X + Math.Cos(angle) * distance, y = boss.Y + Math.Sin(angle) * distance;
            if (!Map.IsFree(x, y, Tank.DefaultRadius)) (x, y) = FindFreeSpot(350, 700, 60);
            AddEnemy(i == 0 ? EnemyBehavior.Kamikaze : EnemyBehavior.Aggressive, x, y);
            AddEvent(GameEventType.Reinforcement, x, y);
        }
    }

    /// <summary>A charging boss that hits the player pushes the tank away and stops.</summary>
    private void RamPlayer(EnemyTank boss)
    {
        if (!IsNear(boss.X, boss.Y, Player.X, Player.Y, boss.Radius + Player.Radius + 4)) return;
        boss.ChargeTime = 0;
        Map.Move(Player, Math.Cos(boss.Angle) * 45, Math.Sin(boss.Angle) * 45);
        DamagePlayer(ChargeDamage, Player.X, Player.Y);
    }

    /// <summary>Throws mines around itself, most of them towards the player.</summary>
    private void ScatterMines(EnemyTank boss)
    {
        for (int i = 0; i < ScatteredMines; i++)
        {
            double angle = boss.BarrelAngle + (i - (ScatteredMines - 1) / 2.0) * 0.6;
            double distance = 90 + _random.NextDouble() * 100;
            double x = boss.X + Math.Cos(angle) * distance, y = boss.Y + Math.Sin(angle) * distance;
            if (Map.IsFree(x, y, MineRadius)) LayMine(x, y);
        }
    }

    private void FireSpiral(EnemyTank boss)
    {
        double angle = boss.BarrelAngle + Math.PI / 2 + boss.BurstsLeft * SpiralTurn * boss.Side;
        for (int i = 0; i < 2; i++) Fire(boss, Team.Enemy, angle + i * Math.PI, boss.Type.ShotDamage);
        AddEvent(GameEventType.EnemyFire, boss.X, boss.Y);
    }

    private void FireFan(EnemyTank boss)
    {
        for (int i = 0; i < FanShells; i++) Fire(boss, Team.Enemy, boss.BarrelAngle + (i - (FanShells - 1) / 2.0) * FanSpread, boss.Type.ShotDamage);
        AddEvent(GameEventType.EnemyFire, boss.X, boss.Y);
    }

    /// <summary>Aims at where the player is, at where the player is going and at a few places around that.</summary>
    private void StartBarrage(EnemyTank boss)
    {
        for (int i = 0; i < BarrageShells; i++)
        {
            double x = Player.X, y = Player.Y;
            if (i == 1) (x, y) = (x + Player.VelocityX * StrikeDelay, y + Player.VelocityY * StrikeDelay);
            if (i > 1)
            {
                double angle = _random.NextDouble() * Math.PI * 2, distance = 80 + _random.NextDouble() * 120;
                (x, y) = (x + Math.Cos(angle) * distance, y + Math.Sin(angle) * distance);
            }
            Strikes.Add(new Strike { X = x, Y = y, Delay = StrikeDelay + i * StrikeInterval });
        }
        AddEvent(GameEventType.Barrage, boss.X, boss.Y);
    }

    /// <summary>The shells of a barrage come down from above, so nothing gives cover.</summary>
    private void UpdateStrikes(double dt)
    {
        foreach (var strike in Strikes)
        {
            strike.Age += dt;
            if (strike.Age < strike.Delay) continue;
            AddEvent(GameEventType.Explosion, strike.X, strike.Y);
            BlastEnemies(strike.X, strike.Y, StrikeRadius, Enemies.Find(e => e.Type.IsBoss));
            if (IsNear(strike.X, strike.Y, Player.X, Player.Y, StrikeRadius)) DamagePlayer(StrikeDamage, strike.X, strike.Y);
            foreach (var ally in Allies) if (IsNear(strike.X, strike.Y, ally.X, ally.Y, StrikeRadius)) DamageAlly(ally, StrikeDamage);
        }
        Strikes.RemoveAll(s => s.Age >= s.Delay);
    }

    /// <summary>More than the size of the two biggest enemies together.</summary>
    private const double MaxTouchDistance = 170;

    private void SeparateTanks()
    {
        for (int i = 0; i < Enemies.Count; i++)
        {
            var enemy = Enemies[i];
            if (enemy.IsAsleep || enemy.Carrier is not null) continue;
            RamEnemy(enemy);
            if (Player.IsAlive) Separate(Player, enemy);
            foreach (var ally in Allies) Separate(ally, enemy);
            double x = enemy.X;
            for (int j = i + 1; j < Enemies.Count; j++)
            {
                // Most of them are far apart, so this looks at that first: the campaign has hundreds of pairs
                var other = Enemies[j];
                if (Math.Abs(other.X - x) < MaxTouchDistance && !other.IsAsleep && other.Carrier is null) Separate(enemy, other);
            }
        }
        for (int i = 0; i < Allies.Count; i++)
        {
            if (Player.IsAlive) Separate(Player, Allies[i]);
            for (int j = i + 1; j < Allies.Count; j++) Separate(Allies[i], Allies[j]);
        }
    }

    /// <summary>A building stays where it is, and a truck stays on its road.</summary>
    private static bool IsFixed(Tank tank) => tank is EnemyTank { Type.IsBuilding: true } or AllyTank { Kind: AllyKind.Truck };

    /// <summary>A tank with a blade damages an enemy that it drives into.</summary>
    private void RamEnemy(EnemyTank enemy)
    {
        if (Player.Type.RamDamage == 0 || _ramTimer > 0 || !enemy.IsAlive) return;
        double dx = enemy.X - Player.X, dy = enemy.Y - Player.Y, distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance > Player.Radius + enemy.Radius + 4) return;
        if (Player.VelocityX * dx + Player.VelocityY * dy < RamSpeed * distance) return;

        _ramTimer = RamInterval;
        AddEvent(GameEventType.ArmorHit, Player.X + dx / 2, Player.Y + dy / 2);
        DamageEnemy(enemy, Player.WeaponDamage(Player.Type.RamDamage));
    }

    private void Separate(Tank a, Tank b)
    {
        double minDistance = a.Radius + b.Radius + 2;
        double dx = b.X - a.X, dy = b.Y - a.Y;
        if (Math.Abs(dx) >= minDistance || Math.Abs(dy) >= minDistance) return;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance >= minDistance) return;
        if (distance < 0.01) (dx, dy, distance) = (1, 0, 1);

        // The bigger tank gives way less
        double push = minDistance - distance, share = b.Radius / (a.Radius + b.Radius);
        if (IsFixed(a)) (share, push) = (0, IsFixed(b) ? 0 : push);
        else if (IsFixed(b)) share = 1;
        Map.Move(a, -dx / distance * push * share, -dy / distance * push * share);
        Map.Move(b, dx / distance * push * (1 - share), dy / distance * push * (1 - share));
    }

    // --- Projectiles ---

    private Projectile Fire(Tank tank, Team team, double angle, int damage, double sideOffset = 0) =>
        Fire(tank.X, tank.Y, tank.Radius + MuzzleDistance, team, angle, damage, sideOffset);

    private Projectile Fire(Drone drone, int damage, double sideOffset = 0) =>
        Fire(drone.X, drone.Y, 0, Team.Player, drone.Angle, damage, sideOffset);

    private Projectile Fire(double x, double y, double muzzle, Team team, double angle, int damage, double sideOffset)
    {
        bool byPlayer = team == Team.Player;
        var projectile = new Projectile
        {
            X = x + Math.Cos(angle) * muzzle - Math.Sin(angle) * sideOffset,
            Y = y + Math.Sin(angle) * muzzle + Math.Cos(angle) * sideOffset,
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

            bool isStopped = !projectile.IsFromAir && Map.StopsShot(x, y);
            if (isStopped && projectile.Bounces > 0 && projectile.RemainingRange > 0)
            {
                projectile.Angle = Map.Bounce(projectile.X, projectile.Y, x, y);
                projectile.Bounces--;
                AddEvent(GameEventType.WallHit, projectile.X, projectile.Y);
                continue;
            }
            if (!isStopped) (projectile.X, projectile.Y) = (x, y);
            if (!isStopped && projectile.RemainingRange > 0) continue;

            projectile.IsSpent = true;
            if (projectile.IsMissile) ExplodeMissile(projectile, null);
            else if (projectile.BlastRadius > 0) ExplodeShell(projectile, null);
            else if (isStopped) AddEvent(GameEventType.WallHit, x, y);
        }
    }

    private void Steer(Projectile missile, double dt)
    {
        if (missile.OwnerTeam == Team.Player && missile.Target is not { IsAlive: true })
        {
            missile.Target = Enemies.Where(e => e.IsAlive && !e.IsProtected && !e.IsOutOfReach)
                .MinBy(e => Math.Pow(e.X - missile.X, 2) + Math.Pow(e.Y - missile.Y, 2));
        }
        if (missile.Target is not { } target || target == Player && Player.IsHidden) return;

        double toTarget = Math.Atan2(target.Y - missile.Y, target.X - missile.X);
        missile.Angle = EnemyAi.RotateTowards(missile.Angle, toTarget, missile.TurnSpeed * dt);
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
                if (!projectile.IsSpent) HitAlly(projectile);
            }
            else
            {
                HitEnemy(projectile);
                if (!projectile.IsSpent && !projectile.IsFromAir) HitMine(projectile);
            }
        }
    }

    /// <summary>Shots stop each other. The missiles, mortar shells and jets of the player are not stopped, but the missiles of a boss can be shot down.</summary>
    private void CollideShots(Projectile a, Projectile b)
    {
        if (a.IsSpent || b.IsSpent || a.OwnerTeam == b.OwnerTeam) return;
        var (byPlayer, byEnemy) = a.OwnerTeam == Team.Player ? (a, b) : (b, a);
        if (byPlayer.IsMissile || byPlayer.IsFromAir || byPlayer.BlastRadius > 0 || !IsNear(a.X, a.Y, b.X, b.Y, byEnemy.IsMissile ? 20 : 10)) return;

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

    private void HitAlly(Projectile projectile)
    {
        foreach (var ally in Allies)
        {
            if (!ally.IsAlive || ally.IsPassive || !IsNear(projectile.X, projectile.Y, ally.X, ally.Y, ally.Radius + HitMargin)) continue;
            projectile.IsSpent = true;
            AddEvent(projectile.IsMissile ? GameEventType.Explosion : GameEventType.Hit, projectile.X, projectile.Y);
            DamageAlly(ally, projectile.Damage);
            return;
        }
    }

    private void HitEnemy(Projectile projectile)
    {
        double margin = projectile.IsMissile || projectile.IsFromAir ? MissileHitMargin : HitMargin;
        foreach (var enemy in Enemies)
        {
            if (!enemy.IsAlive || enemy.IsOutOfReach || !IsNear(projectile.X, projectile.Y, enemy.X, enemy.Y, enemy.Radius + margin)) continue;

            projectile.IsSpent = true;
            if (projectile.IsMissile)
            {
                if (enemy.IsProtected) AddEvent(GameEventType.ArmorHit, projectile.X, projectile.Y);
                ExplodeMissile(projectile, enemy);
            }
            else if (IsStoppedByArmor(projectile, enemy))
            {
                AddEvent(GameEventType.ArmorHit, projectile.X, projectile.Y);
                if (projectile.BlastRadius > 0) ExplodeShell(projectile, null);
            }
            else
            {
                DamageEnemy(enemy, projectile.Damage);
                if (projectile.BlastRadius > 0) ExplodeShell(projectile, enemy);
                else if (enemy.IsAlive) AddEvent(GameEventType.Hit, projectile.X, projectile.Y);
            }
            return;
        }
    }

    /// <summary>A heavy tank is only vulnerable from behind and from above; a missile goes through its armor. Nothing goes through a protection.</summary>
    private static bool IsStoppedByArmor(Projectile projectile, EnemyTank enemy) => enemy.IsProtected ||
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
        BlastFriends(mine.X, mine.Y, MineBlastRadius, MineDamage);
    }

    // --- Explosions and damage ---

    /// <summary>Damages the enemy that was hit, and to a lesser extent the ones around it that have no cover.</summary>
    private void ExplodeMissile(Projectile missile, EnemyTank? hit)
    {
        AddEvent(GameEventType.Explosion, missile.X, missile.Y);
        if (missile.OwnerTeam == Team.Enemy) return;
        if (hit is not null) DamageEnemy(hit, missile.Damage);
        BlastEnemies(missile.X, missile.Y, BlastRadius, hit);
    }

    /// <summary>A mortar shell does half of its damage to the enemies around it, also through armor.</summary>
    private void ExplodeShell(Projectile shell, EnemyTank? hit)
    {
        AddEvent(GameEventType.Blast, shell.X, shell.Y);
        BlastEnemies(shell.X, shell.Y, shell.BlastRadius, hit, shell.Damage / 2);
    }

    /// <summary>A kamikaze explodes at the player, but also when it is destroyed on the way.</summary>
    private void ExplodeKamikaze(EnemyTank kamikaze)
    {
        AddEvent(GameEventType.Explosion, kamikaze.X, kamikaze.Y);
        BlastEnemies(kamikaze.X, kamikaze.Y, KamikazeBlastRadius, kamikaze);
        BlastFriends(kamikaze.X, kamikaze.Y, KamikazeBlastRadius, KamikazeDamage);
    }

    private void BlastEnemies(double x, double y, double radius, EnemyTank? except, int damage = BlastDamage)
    {
        foreach (var enemy in Enemies)
        {
            if (!enemy.IsAlive || enemy.IsProtected || enemy.IsOutOfReach || enemy == except) continue;
            double reach = radius + enemy.Radius - Tank.DefaultRadius;
            if (IsNear(x, y, enemy.X, enemy.Y, reach) && Map.HasLineOfSight(x, y, enemy.X, enemy.Y)) DamageEnemy(enemy, damage);
        }
    }

    private void BlastFriends(double x, double y, double radius, int damage)
    {
        if (IsNear(x, y, Player.X, Player.Y, radius) && Map.HasLineOfSight(x, y, Player.X, Player.Y)) DamagePlayer(damage, x, y);
        foreach (var ally in Allies)
        {
            if (IsNear(x, y, ally.X, ally.Y, radius) && Map.HasLineOfSight(x, y, ally.X, ally.Y)) DamageAlly(ally, damage);
        }
    }

    private void DamagePlayer(int damage, double x, double y)
    {
        if (!Player.IsAlive) return;
        Player.Hp = Math.Max(0, Player.Hp - Player.DamageTaken(WithThreat(damage)));
        AddEvent(GameEventType.PlayerHit, x, y);
        if (Player.IsAlive)
        {
            HidePlayer();
            return;
        }
        if (Mode == GameMode.Campaign)
        {
            LoseTank();
            return;
        }

        Phase = GamePhase.GameOver;
        (Banner, BannerHint) = ("", "");
        AddEvent(GameEventType.GameOver, Player.X, Player.Y);
    }

    private void DamageAlly(AllyTank ally, int damage)
    {
        if (!ally.IsAlive || ally.IsPassive) return;
        ally.Hp = Math.Max(0, ally.Hp - WithThreat(damage));
        if (!ally.IsAlive) AddEvent(GameEventType.Kill, ally.X, ally.Y);
    }

    private int WithThreat(int damage) => (int)Math.Round(damage * Waves.DamageFactor(Threat));

    /// <summary>A ghost disappears after a hit, but not again right away.</summary>
    private void HidePlayer()
    {
        if (Player.Type.HideTime == 0 || _hideTimer > 0) return;
        _hideTimer = HideInterval;
        Player.Hide(Player.Type.HideTime);
        AddEvent(GameEventType.Cloak, Player.X, Player.Y);
    }

    private void DamageEnemy(EnemyTank enemy, int damage)
    {
        if (enemy.IsProtected) return;
        enemy.AlertTime = GuardMemory;
        enemy.Hp = Math.Max(0, enemy.Hp - damage);
        if (enemy.IsAlive) return;

        bool isBoss = enemy.Type.IsBoss;
        AddEvent(isBoss ? GameEventType.BossKill : GameEventType.Kill, enemy.X, enemy.Y);
        Score += (50 + 10 * Threat) * enemy.Type.ScoreFactor + (isBoss ? BossScore : 0);
        if (Player.IsAlive) HealPlayer(RepairPerKill * Player.UpgradeLevel(UpgradeType.RepairCrew));
        AddXp(isBoss ? BossXp : KillXp);

        if (isBoss && Mode == GameMode.Survival) DestroyHelpers(Enemies);
        else if (_random.NextDouble() < PowerUpDropChance) AddPowerUp(enemy.X, enemy.Y);
        if (enemy.Behavior == EnemyBehavior.Kamikaze) ExplodeKamikaze(enemy);
    }

    /// <summary>A wave ends with the boss: whoever is left goes down with it, without a score.</summary>
    internal void DestroyHelpers(IEnumerable<EnemyTank> helpers)
    {
        foreach (var helper in helpers.Where(e => e.IsAlive))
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
        Allies.RemoveAll(a => !a.IsAlive);
    }
}
