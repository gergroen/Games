using Games.Models.Tanks;

namespace Games.Services;

/// <summary>The walls and the ground of the battlefield, and how tanks move on it.</summary>
public sealed class ObstacleMap(double size, IReadOnlyList<Obstacle> obstacles, World world = World.Grassland, IReadOnlyList<SandPit>? sandPits = null)
{
    public const double SandSpeedFactor = 0.55;
    private const double SnowGrip = 2.2; // per second: how quickly a tank gets the speed its driver wants
    private const int SandPitCount = 16;

    private const int TargetCount = 26;
    private const double EdgeMargin = 130;
    private const double MinGap = 110; // wide enough for tanks to pass, so every spot stays reachable
    private const double ClearCenterRadius = 260;

    // An array, because WebAssembly goes through it thousands of times per second
    private readonly Obstacle[] _obstacles = [.. obstacles];
    private readonly SandPit[] _sandPits = [.. sandPits ?? []];

    public double Size { get; } = size;
    public World World { get; } = world;
    public IReadOnlyList<Obstacle> Obstacles => _obstacles;
    public IReadOnlyList<SandPit> SandPits => _sandPits;

    public static ObstacleMap Generate(Random random, double size, World world = World.Grassland)
    {
        var placed = new List<Obstacle>();
        double center = size / 2;

        for (int attempt = 0; attempt < 600 && placed.Count < TargetCount; attempt++)
        {
            double length = 150 + random.NextDouble() * 170;
            double thickness = 44 + random.NextDouble() * 16;
            double block = 80 + random.NextDouble() * 60;
            var (width, height) = random.Next(3) switch
            {
                0 => (length, thickness),
                1 => (thickness, length),
                _ => (block, block)
            };

            var candidate = new Obstacle(
                Math.Round(EdgeMargin + random.NextDouble() * (size - 2 * EdgeMargin - width)),
                Math.Round(EdgeMargin + random.NextDouble() * (size - 2 * EdgeMargin - height)),
                Math.Round(width),
                Math.Round(height));

            if (Overlaps(candidate, center, center, ClearCenterRadius)) continue;
            if (placed.Any(other => IsCloserThan(candidate, other, MinGap))) continue;
            placed.Add(candidate);
        }

        return new ObstacleMap(size, placed, world, world == World.Desert ? GenerateSandPits(random, size) : null);
    }

    private static List<SandPit> GenerateSandPits(Random random, double size)
    {
        var pits = new List<SandPit>();
        for (int attempt = 0; attempt < 300 && pits.Count < SandPitCount; attempt++)
        {
            var pit = new SandPit(
                Math.Round(EdgeMargin + random.NextDouble() * (size - 2 * EdgeMargin)),
                Math.Round(EdgeMargin + random.NextDouble() * (size - 2 * EdgeMargin)),
                Math.Round(75 + random.NextDouble() * 60));
            bool isFree = !pits.Any(other => Distance(pit, other.X, other.Y) < pit.Radius + other.Radius + 60)
                && Distance(pit, size / 2, size / 2) > pit.Radius + 60;
            if (isFree) pits.Add(pit);
        }
        return pits;

        static double Distance(SandPit pit, double x, double y) => Math.Sqrt((pit.X - x) * (pit.X - x) + (pit.Y - y) * (pit.Y - y));
    }

    public bool IsInSand(double x, double y)
    {
        foreach (ref readonly var pit in _sandPits.AsSpan())
        {
            if ((pit.X - x) * (pit.X - x) + (pit.Y - y) * (pit.Y - y) < pit.Radius * pit.Radius) return true;
        }
        return false;
    }

    /// <summary>Drives a tank at the wanted velocity. Soft sand slows it down and on snow it slides.</summary>
    public void Drive(Tank tank, double velocityX, double velocityY, double dt)
    {
        if (IsInSand(tank.X, tank.Y))
        {
            velocityX *= SandSpeedFactor;
            velocityY *= SandSpeedFactor;
        }
        if (World == World.Snow)
        {
            double grip = 1 - Math.Exp(-SnowGrip * dt);
            velocityX = tank.VelocityX + (velocityX - tank.VelocityX) * grip;
            velocityY = tank.VelocityY + (velocityY - tank.VelocityY) * grip;
        }

        double startX = tank.X, startY = tank.Y;
        Move(tank, velocityX * dt, velocityY * dt);

        // Against a wall the speed is gone as well
        tank.VelocityX = (tank.X - startX) / dt;
        tank.VelocityY = (tank.Y - startY) / dt;
    }

    public bool IsFree(double x, double y, double radius)
    {
        if (x < radius || y < radius || x > Size - radius || y > Size - radius) return false;
        foreach (ref readonly var obstacle in _obstacles.AsSpan())
        {
            if (Overlaps(obstacle, x, y, radius)) return false;
        }
        return true;
    }

    /// <summary>Moves a tank and slides it along walls and the edge of the world.</summary>
    public void Move(Tank tank, double dx, double dy)
    {
        double radius = tank.Radius;
        double x = tank.X + dx, y = tank.Y + dy;
        foreach (ref readonly var obstacle in _obstacles.AsSpan())
        {
            PushOut(obstacle, ref x, ref y, radius);
        }
        tank.X = Math.Clamp(x, radius, Size - radius);
        tank.Y = Math.Clamp(y, radius, Size - radius);
    }

    public bool HasLineOfSight(double x1, double y1, double x2, double y2)
    {
        foreach (ref readonly var obstacle in _obstacles.AsSpan())
        {
            if (Intersects(obstacle, x1, y1, x2, y2)) return false;
        }
        return true;
    }

    private static bool Overlaps(in Obstacle o, double x, double y, double radius)
    {
        double dx = x - Math.Clamp(x, o.X, o.X + o.Width);
        double dy = y - Math.Clamp(y, o.Y, o.Y + o.Height);
        return dx * dx + dy * dy < radius * radius;
    }

    private static bool IsCloserThan(Obstacle a, Obstacle b, double gap) =>
        a.X < b.X + b.Width + gap && b.X < a.X + a.Width + gap &&
        a.Y < b.Y + b.Height + gap && b.Y < a.Y + a.Height + gap;

    private static void PushOut(in Obstacle o, ref double x, ref double y, double radius)
    {
        if (!Overlaps(o, x, y, radius)) return;

        double nearestX = Math.Clamp(x, o.X, o.X + o.Width);
        double nearestY = Math.Clamp(y, o.Y, o.Y + o.Height);
        double dx = x - nearestX, dy = y - nearestY;
        double distance = Math.Sqrt(dx * dx + dy * dy);

        if (distance > 0.001)
        {
            x = nearestX + dx / distance * radius;
            y = nearestY + dy / distance * radius;
            return;
        }

        // The centre is inside the wall: leave through the nearest side.
        double left = x - o.X, right = o.X + o.Width - x, top = y - o.Y, bottom = o.Y + o.Height - y;
        double nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
        if (nearest == left) x = o.X - radius;
        else if (nearest == right) x = o.X + o.Width + radius;
        else if (nearest == top) y = o.Y - radius;
        else y = o.Y + o.Height + radius;
    }

    /// <summary>Slab test of a line segment against a wall.</summary>
    private static bool Intersects(in Obstacle o, double x1, double y1, double x2, double y2)
    {
        double enter = 0, leave = 1;
        return Clip(x1, x2 - x1, o.X, o.X + o.Width, ref enter, ref leave)
            && Clip(y1, y2 - y1, o.Y, o.Y + o.Height, ref enter, ref leave);
    }

    private static bool Clip(double start, double delta, double min, double max, ref double enter, ref double leave)
    {
        if (Math.Abs(delta) < 1e-9) return start >= min && start <= max;
        double t1 = (min - start) / delta, t2 = (max - start) / delta;
        enter = Math.Max(enter, Math.Min(t1, t2));
        leave = Math.Min(leave, Math.Max(t1, t2));
        return enter <= leave;
    }
}
