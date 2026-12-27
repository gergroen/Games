using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Flies the attack drone around the player and lets it shoot at nearby enemies.</summary>
public static class DroneAi
{
    public const double Duration = 15;

    private const double OrbitRadius = 58;
    private const double OrbitSpeed = 1.8; // radians per second
    private const double Range = 320;
    private const double FireInterval = 0.4;
    private const double TurnSpeed = 8;
    private const double AimTolerance = 0.15;

    /// <summary>Updates the drone and returns true when it fires. It flies over everything, but its shots do not.</summary>
    public static bool Update(Drone drone, PlayerTank player, IReadOnlyList<EnemyTank> enemies, ObstacleMap map, double dt)
    {
        drone.RemainingTime -= dt;
        drone.OrbitAngle += OrbitSpeed * dt;
        drone.X = player.X + Math.Cos(drone.OrbitAngle) * OrbitRadius;
        drone.Y = player.Y + Math.Sin(drone.OrbitAngle) * OrbitRadius;

        var target = FindTarget(drone, enemies, map);
        double wanted = target is null
            ? drone.OrbitAngle + Math.PI / 2
            : Math.Atan2(target.Y - drone.Y, target.X - drone.X);
        drone.Angle = EnemyAi.RotateTowards(drone.Angle, wanted, TurnSpeed * dt);

        drone.FireTimer -= dt;
        if (target is null || drone.FireTimer > 0 || Math.Abs(EnemyAi.AngleDifference(drone.Angle, wanted)) > AimTolerance) return false;
        drone.FireTimer = FireInterval;
        return true;
    }

    private static EnemyTank? FindTarget(Drone drone, IReadOnlyList<EnemyTank> enemies, ObstacleMap map)
    {
        EnemyTank? nearest = null;
        double nearestDistance = Range * Range;
        foreach (var enemy in enemies)
        {
            double dx = enemy.X - drone.X, dy = enemy.Y - drone.Y;
            double distance = dx * dx + dy * dy;
            if (distance >= nearestDistance || enemy.IsCloaked || !map.HasLineOfSight(drone.X, drone.Y, enemy.X, enemy.Y)) continue;
            nearest = enemy;
            nearestDistance = distance;
        }
        return nearest;
    }
}
