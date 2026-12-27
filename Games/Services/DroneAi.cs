using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Flies the attack drones around the player and lets them aim at nearby enemies.</summary>
public static class DroneAi
{
    public const double OrbitSpeed = 1.8; // radians per second

    private const double OrbitRadius = 58;
    private const double SpreadSpeed = 1.5; // how fast it goes to another place in the circle, in radians per second
    private const double TurnSpeed = 8;
    private const double AimTolerance = 0.15;

    /// <summary>Updates a drone and returns the enemy that it has in its sights. It flies over everything, but its shots do not.</summary>
    /// <param name="place">The angle in the circle around the player where it belongs.</param>
    public static EnemyTank? Update(Drone drone, double place, PlayerTank player, IReadOnlyList<EnemyTank> enemies, ObstacleMap map, double dt)
    {
        drone.RemainingTime -= dt;
        drone.FireTimer -= dt;
        drone.MissileTimer -= dt;
        drone.OrbitAngle = EnemyAi.RotateTowards(drone.OrbitAngle + OrbitSpeed * dt, place, SpreadSpeed * dt);
        drone.X = player.X + Math.Cos(drone.OrbitAngle) * OrbitRadius;
        drone.Y = player.Y + Math.Sin(drone.OrbitAngle) * OrbitRadius;

        var target = FindTarget(drone, PlayerProgression.DroneRange(player.Level), enemies, map);
        double wanted = target is null
            ? drone.OrbitAngle + Math.PI / 2
            : Math.Atan2(target.Y - drone.Y, target.X - drone.X);
        drone.Angle = EnemyAi.RotateTowards(drone.Angle, wanted, TurnSpeed * dt);
        return Math.Abs(EnemyAi.AngleDifference(drone.Angle, wanted)) <= AimTolerance ? target : null;
    }

    private static EnemyTank? FindTarget(Drone drone, double range, IReadOnlyList<EnemyTank> enemies, ObstacleMap map)
    {
        EnemyTank? nearest = null;
        double nearestDistance = range * range;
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
