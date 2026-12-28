using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Lets freed tanks follow the player and shoot at enemies on the way.</summary>
public static class AllyAi
{
    public const double Speed = 165;

    private const double Range = 330;
    private const double FireInterval = 0.8;
    private const double AimTolerance = 0.05;
    private const double BarrelTurnSpeed = 5;
    private const double TurnSpeed = 8;
    private const double Spacing = 62; // between two tanks of the row
    private const double CatchUpDistance = 260;
    private const double CatchUpFactor = 1.35;

    public static int Damage(int threat) => 6 + threat / 2;

    /// <summary>Drives after the player, one tank behind the other.</summary>
    /// <param name="place">How many tanks are in front of it in the row.</param>
    public static void Follow(AllyTank ally, int place, PlayerTank player, PathFinder path, ObstacleMap map, double dt)
    {
        double distance = BattlefieldService.Distance(ally, player);
        if (distance < Spacing * (place + 1) && map.HasLineOfSight(ally.X, ally.Y, player.X, player.Y))
        {
            map.Drive(ally, 0, 0, dt);
            return;
        }

        var next = path.NextPoint(ally);
        double angle = Math.Atan2(next.Y - ally.Y, next.X - ally.X);
        double speed = ally.EffectiveSpeed * (distance > CatchUpDistance ? CatchUpFactor : 1);
        ally.Angle = EnemyAi.RotateTowards(ally.Angle, angle, TurnSpeed * dt);
        map.Drive(ally, Math.Cos(angle) * speed, Math.Sin(angle) * speed, dt);
    }

    /// <summary>Turns the barrel to the nearest enemy. Returns true when it fires.</summary>
    public static bool Aim(AllyTank ally, IReadOnlyList<EnemyTank> enemies, ObstacleMap map, double dt)
    {
        ally.FireTimer -= dt;
        EnemyTank? nearest = null;
        double nearestDistance = Range;
        foreach (var enemy in enemies)
        {
            if (!enemy.IsTarget || enemy.IsAsleep) continue;
            double distance = BattlefieldService.Distance(ally, enemy);
            if (distance >= nearestDistance || !map.HasLineOfSight(ally.X, ally.Y, enemy.X, enemy.Y)) continue;
            nearest = enemy;
            nearestDistance = distance;
        }

        double wanted = nearest is null ? ally.Angle : Math.Atan2(nearest.Y - ally.Y, nearest.X - ally.X);
        ally.BarrelAngle = EnemyAi.RotateTowards(ally.BarrelAngle, wanted, BarrelTurnSpeed * dt);
        if (nearest is null || ally.FireTimer > 0 || Math.Abs(EnemyAi.AngleDifference(ally.BarrelAngle, wanted)) > AimTolerance) return false;
        ally.FireTimer = FireInterval;
        return true;
    }
}
