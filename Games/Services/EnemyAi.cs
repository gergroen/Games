using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Decides how an enemy tank drives, aims and shoots.</summary>
public static class EnemyAi
{
    private const double LookAhead = 60;
    private const double AimTolerance = 0.12;
    private const double SteerInterval = 0.1; // looking for a free direction is expensive on a phone
    private const double DetonationDistance = 46;
    private const double MineInterval = 2.6;
    private const double PostRadius = 45; // close enough to its post
    private const double PatrolPace = 0.55; // of its full speed

    /// <summary>
    /// The distance from which a tank opens fire. All of these are smaller than half the visible
    /// height or width (see VIEW_SIZE in renderer.js), so the player always sees who is shooting.
    /// </summary>
    public static double EngagementRange(EnemyBehavior behavior) => behavior switch
    {
        EnemyBehavior.Sniper or EnemyBehavior.Commander or EnemyBehavior.Bulldozer or EnemyBehavior.Howitzer or EnemyBehavior.Phantom => 330,
        EnemyBehavior.MegaTank or EnemyBehavior.MegaTurret or EnemyBehavior.Bunker => 335,
        EnemyBehavior.Shy or EnemyBehavior.Tower => 300,
        EnemyBehavior.Aggressive => 250,
        EnemyBehavior.Flanker => 250,
        _ => 230
    };

    /// <summary>Updates the enemy and returns what it does.</summary>
    /// <param name="target">Who it is after: the player or one of the allies.</param>
    public static EnemyAction Update(EnemyTank enemy, Tank target, ObstacleMap map, Random random, double dt)
    {
        var (targetX, targetY) = target.SeenAt;
        double dx = targetX - enemy.X, dy = targetY - enemy.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double toTarget = Math.Atan2(dy, dx);
        bool seesTarget = !target.IsHidden && map.HasLineOfSight(enemy.X, enemy.Y, targetX, targetY);

        enemy.WanderTimer -= dt;
        if (enemy.WanderTimer <= 0)
        {
            enemy.WanderAngle = random.NextDouble() * Math.PI * 2;
            enemy.WanderTimer = 0.8 + random.NextDouble() * 1.2;
        }

        bool canDrive = !enemy.Type.IsBuilding && enemy.Carrier is null && !(enemy.Behavior == EnemyBehavior.MegaTank && enemy.Speed == 0);
        if (canDrive && (!enemy.Type.IsBoss || !BossAi.TryMove(enemy, toTarget, map, dt)))
        {
            // Without a view it goes to where the target is, or was before hiding, and waits there
            bool hasArrived = target.IsHidden && distance < LookAhead;
            var (moveX, moveY) = seesTarget ? ChooseMove(enemy, distance, toTarget) : hasArrived ? (0, 0) : Direction(toTarget);
            Drive(enemy, moveX, moveY, map, dt);
        }

        double barrelTarget = seesTarget ? toTarget : enemy.Angle;
        enemy.BarrelAngle = RotateTowards(enemy.BarrelAngle, barrelTarget, enemy.Type.BarrelTurnSpeed * dt);
        if (enemy.Type.IsUnarmed) return EnemyAction.None;

        bool inRange = seesTarget && distance <= EngagementRange(enemy.Behavior);
        bool canHit = inRange && Math.Abs(AngleDifference(enemy.BarrelAngle, toTarget)) < AimTolerance;
        if (enemy.Type.IsBoss) return BossAi.Update(enemy, inRange, canHit, dt);
        switch (enemy.Behavior)
        {
            case EnemyBehavior.Kamikaze:
                return distance < DetonationDistance + target.Radius - Tank.DefaultRadius ? EnemyAction.Detonate : EnemyAction.None;
            case EnemyBehavior.MineLayer:
                enemy.AttackTimer -= dt;
                if (enemy.AttackTimer > 0 || !seesTarget || distance > 400) return EnemyAction.None;
                enemy.AttackTimer = MineInterval;
                return EnemyAction.LayMine;
        }

        enemy.FireTimer -= dt;
        if (enemy.FireTimer > 0 || !canHit) return EnemyAction.None;

        double interval = enemy.Behavior == EnemyBehavior.Sniper
            ? 1.4 + random.NextDouble() * 0.9
            : 0.9 + random.NextDouble() * 0.7;
        enemy.FireTimer = interval * enemy.FireIntervalFactor * enemy.Type.FireIntervalFactor;
        return EnemyAction.Fire;
    }

    /// <summary>
    /// Lets a guard that sees nobody drive along its posts, and lets a building look around. With only one post it stays there.
    /// </summary>
    public static void Guard(EnemyTank enemy, ObstacleMap map, double dt)
    {
        if (enemy.Type.IsBuilding)
        {
            enemy.BarrelAngle += 0.4 * enemy.Side * dt;
            return;
        }

        var (x, y) = enemy.Post![enemy.PostIndex % enemy.Post.Count];
        double dx = x - enemy.X, dy = y - enemy.Y, distance = Math.Sqrt(dx * dx + dy * dy);
        bool hasArrived = distance < PostRadius;
        if (hasArrived && enemy.Post.Count > 1) enemy.PostIndex++;
        else if (hasArrived && Math.Abs(enemy.VelocityX) + Math.Abs(enemy.VelocityY) < 1
            && Math.Abs(AngleDifference(enemy.BarrelAngle, enemy.Angle)) < 0.01) return; // it stands still, as most guards do
        var (moveX, moveY) = hasArrived ? (0, 0) : Scale((dx / distance, dy / distance), PatrolPace);
        Drive(enemy, moveX, moveY, map, dt);
        enemy.BarrelAngle = RotateTowards(enemy.BarrelAngle, enemy.Angle, enemy.Type.BarrelTurnSpeed * dt);
    }

    private static (double X, double Y) ChooseMove(EnemyTank enemy, double distance, double toTarget)
    {
        var forward = Direction(toTarget);
        var sideways = Direction(toTarget + enemy.Side * Math.PI / 2);
        var back = (X: -forward.X, Y: -forward.Y);

        switch (enemy.Behavior)
        {
            case EnemyBehavior.Aggressive:
                return distance > 130 ? forward : Scale(sideways, 0.8);
            case EnemyBehavior.Shy:
                if (distance > 280) return forward;
                return distance < 200 ? back : Scale(sideways, 0.6);
            case EnemyBehavior.Kamikaze:
                return forward;
            case EnemyBehavior.Heavy:
                return distance > 170 ? forward : (0, 0);
            case EnemyBehavior.MegaTank:
                return distance > 260 ? forward : (0, 0);
            case EnemyBehavior.Commander:
                return distance > 210 ? forward : Scale(sideways, 0.6);
            case EnemyBehavior.Bulldozer:
                return distance > 160 ? forward : Scale(sideways, 0.8);
            case EnemyBehavior.Howitzer:
                if (distance > 310) return forward;
                return distance < 220 ? back : Scale(sideways, 0.5);
            case EnemyBehavior.Circler:
            case EnemyBehavior.MineLayer:
            case EnemyBehavior.Phantom:
                double pull = Math.Clamp((distance - (enemy.Behavior == EnemyBehavior.Circler ? 180 : 220)) / 60, -1, 1);
                return (sideways.X + forward.X * pull, sideways.Y + forward.Y * pull);
            case EnemyBehavior.Sniper:
                if (distance > 310) return forward;
                return distance < 230 ? back : (0, 0);
            case EnemyBehavior.Wanderer:
                var wander = Direction(enemy.WanderAngle);
                double approach = distance > 210 ? 1 : distance < 110 ? -0.7 : 0;
                return (wander.X * 0.8 + forward.X * approach, wander.Y * 0.8 + forward.Y * approach);
            default: // Flanker
                double closeIn = distance > 200 ? 1.2 : 0;
                return (sideways.X + forward.X * closeIn, sideways.Y + forward.Y * closeIn);
        }
    }

    /// <summary>Drives in the direction of the move, around whatever is in the way. Its length is the share of the full speed.</summary>
    private static void Drive(EnemyTank enemy, double moveX, double moveY, ObstacleMap map, double dt)
    {
        double magnitude = Math.Sqrt(moveX * moveX + moveY * moveY);
        var type = enemy.Type;
        if (magnitude < 0.01)
        {
            map.Drive(enemy, 0, 0, dt);
            enemy.StuckTime = 0;
            // Keeps its strong side towards the player
            if (type.IsSluggish) enemy.Angle = RotateTowards(enemy.Angle, enemy.BarrelAngle, type.TurnSpeed * dt);
            return;
        }

        enemy.SteerTimer -= dt;
        if (enemy.SteerTimer <= 0)
        {
            enemy.SteerTimer = SteerInterval;
            enemy.Heading = FindClearHeading(enemy, enemy.Side, Math.Atan2(moveY, moveX), map);
        }

        double speed = enemy.EffectiveSpeed * Math.Min(1, magnitude);
        double startX = enemy.X, startY = enemy.Y;
        bool isFree = false;

        if (enemy.Heading is double angle)
        {
            enemy.Angle = RotateTowards(enemy.Angle, angle, type.TurnSpeed * dt);
            if (type.IsSluggish) speed *= Math.Max(0, Math.Cos(AngleDifference(enemy.Angle, angle)));
            isFree = map.Drive(enemy, Math.Cos(angle) * speed, Math.Sin(angle) * speed, dt);
        }
        else
        {
            map.Drive(enemy, 0, 0, dt);
        }
        double step = speed * dt;

        double moved = Math.Sqrt(Math.Pow(enemy.X - startX, 2) + Math.Pow(enemy.Y - startY, 2));
        enemy.StuckTime = !isFree && moved < step * 0.25 ? enemy.StuckTime + dt : 0; // on ice it can also be slow without being stuck
        if (enemy.StuckTime > 0.3)
        {
            enemy.Side = -enemy.Side;
            enemy.StuckTime = 0;
        }
    }

    /// <summary>
    /// Returns the direction closest to the wanted one that is not blocked. The preferred side is tried
    /// completely before the other one; otherwise a tank would keep turning around in front of a long wall.
    /// </summary>
    public static double? FindClearHeading(Tank tank, int preferredSide, double wanted, ObstacleMap map)
    {
        if (IsClear(tank, wanted, map)) return wanted;
        for (int side = preferredSide, i = 0; i < 2; side = -side, i++)
        {
            for (int degrees = 20; degrees <= 160; degrees += 20)
            {
                double angle = wanted + side * degrees * Math.PI / 180;
                if (IsClear(tank, angle, map)) return angle;
            }
        }
        return null;
    }

    private static bool IsClear(Tank tank, double angle, ObstacleMap map)
    {
        var (x, y) = Direction(angle);
        for (double distance = LookAhead / 3; distance <= LookAhead; distance += LookAhead / 3)
        {
            if (!map.IsFree(tank.X + x * distance, tank.Y + y * distance, tank.Radius)) return false;
        }
        return true;
    }

    public static double RotateTowards(double current, double target, double maxStep) =>
        current + Math.Clamp(AngleDifference(current, target), -maxStep, maxStep);

    /// <summary>The signed shortest rotation from one angle to another.</summary>
    public static double AngleDifference(double from, double to) => Math.IEEERemainder(to - from, Math.PI * 2);

    private static (double X, double Y) Direction(double angle) => (Math.Cos(angle), Math.Sin(angle));

    private static (double X, double Y) Scale((double X, double Y) v, double factor) => (v.X * factor, v.Y * factor);
}
