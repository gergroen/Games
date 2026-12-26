using Games.Models.Tanks;

namespace Games.Services;

/// <summary>The walls on the battlefield, with the collision and line-of-sight checks that go with them.</summary>
public sealed class ObstacleMap(double size, IReadOnlyList<Obstacle> obstacles)
{
    private const int TargetCount = 26;
    private const double EdgeMargin = 130;
    private const double MinGap = 110; // wide enough for tanks to pass, so every spot stays reachable
    private const double ClearCenterRadius = 260;

    // An array, because WebAssembly goes through it thousands of times per second
    private readonly Obstacle[] _obstacles = [.. obstacles];

    public double Size { get; } = size;
    public IReadOnlyList<Obstacle> Obstacles => _obstacles;

    public static ObstacleMap Generate(Random random, double size)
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

        return new ObstacleMap(size, placed);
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
    public void Move(Tank tank, double dx, double dy, double radius)
    {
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
