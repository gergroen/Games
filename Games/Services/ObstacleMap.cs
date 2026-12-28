using Games.Models.Tanks;

namespace Games.Services;

/// <summary>What stands and lies on the battlefield, and how tanks and shots move across it.</summary>
public sealed class ObstacleMap
{
    public const double SandSpeedFactor = 0.55;

    // Per second: how quickly a tank gets the speed its driver wants
    private const double SnowGrip = 2.2;
    private const double IceGrip = 0.8;

    private const double ShotRadius = 1;

    // WebAssembly looks for obstacles thousands of times per second. So the map is divided into cells that
    // know which obstacles are within reach of a tank in that cell; for most of them there are none.
    private const double CellSize = 125;
    private const double MaxReach = 90;
    private readonly int _cells;
    private readonly Shape[][] _near;

    private readonly Shape[] _all;
    private readonly GroundPatch[] _special;

    /// <param name="regions">Only for a map with more than one world; then "world" does not matter.</param>
    public ObstacleMap(
        double size, IReadOnlyList<Obstacle> obstacles, World world = World.Grassland, IReadOnlyList<GroundPatch>? ground = null, Regions? regions = null)
    {
        Size = size;
        World = world;
        Obstacles = obstacles;
        Ground = ground ?? [];
        Regions = regions;
        _all = [.. obstacles.Select(o => new Shape(o))];
        _cells = (int)Math.Ceiling(size / CellSize);
        _near = CreateCells();
        _special = [.. Ground.Where(g => g.Kind is GroundKind.Sand or GroundKind.Ice)];
    }

    public double Size { get; }
    public World World { get; }
    public Regions? Regions { get; }
    public IReadOnlyList<Obstacle> Obstacles { get; }
    public IReadOnlyList<GroundPatch> Ground { get; }

    public World WorldAt(double x, double y) => Regions?.At(x, y) ?? World;

    /// <summary>Puts every obstacle in the cells that it is near.</summary>
    private Shape[][] CreateCells()
    {
        var cells = new List<Shape>?[_cells * _cells];
        for (int i = 0; i < _all.Length; i++)
        {
            var obstacle = Obstacles[i];
            int left = Cell(obstacle.X - MaxReach), right = Cell(obstacle.X + obstacle.Width + MaxReach);
            int top = Cell(obstacle.Y - MaxReach), bottom = Cell(obstacle.Y + obstacle.Height + MaxReach);
            for (int row = top; row <= bottom; row++)
            {
                for (int column = left; column <= right; column++) (cells[row * _cells + column] ??= []).Add(_all[i]);
            }
        }
        return [.. cells.Select(c => c?.ToArray() ?? [])];
    }

    private int Cell(double position) => Math.Clamp((int)(position / CellSize), 0, _cells - 1);

    // --- Driving ---

    /// <summary>Drives a tank at the wanted velocity. Soft sand slows it down, and on snow and ice it slides.
    /// Returns false when something was in the way.</summary>
    public bool Drive(Tank tank, double velocityX, double velocityY, double dt)
    {
        var ground = SpecialGroundAt(tank.X, tank.Y);
        if (ground == GroundKind.Sand)
        {
            velocityX *= SandSpeedFactor;
            velocityY *= SandSpeedFactor;
        }
        if (ground == GroundKind.Ice || WorldAt(tank.X, tank.Y) == World.Snow)
        {
            double grip = 1 - Math.Exp(-(ground == GroundKind.Ice ? IceGrip : SnowGrip) * dt);
            velocityX = tank.VelocityX + (velocityX - tank.VelocityX) * grip;
            velocityY = tank.VelocityY + (velocityY - tank.VelocityY) * grip;
        }

        double startX = tank.X, startY = tank.Y;
        bool isFree = Move(tank, velocityX * dt, velocityY * dt);

        // Against a wall the speed is gone as well
        tank.VelocityX = (tank.X - startX) / dt;
        tank.VelocityY = (tank.Y - startY) / dt;
        return isFree;
    }

    /// <summary>Moves a tank and slides it along obstacles and the edge of the world. Returns false when it was in the way.</summary>
    public bool Move(Tank tank, double dx, double dy)
    {
        double radius = tank.Radius;
        double wantedX = tank.X + dx, wantedY = tank.Y + dy;
        double x = wantedX, y = wantedY;

        // One obstacle can push a tank into the next one, such as from a pond into the palm beside it
        var near = Near(x, y);
        bool isPushed = near.Length > 0;
        for (int pass = 0; pass < 3 && isPushed; pass++)
        {
            isPushed = false;
            foreach (ref readonly var shape in near.AsSpan())
            {
                if (!shape.Overlaps(x, y, radius)) continue;
                shape.PushOut(ref x, ref y, radius);
                isPushed = true;
            }
        }

        tank.X = Math.Clamp(x, radius, Size - radius);
        tank.Y = Math.Clamp(y, radius, Size - radius);
        return tank.X == wantedX && tank.Y == wantedY;
    }

    /// <summary>The ground at this spot when it changes how a tank drives: sand, ice or nothing special.</summary>
    public GroundKind? SpecialGroundAt(double x, double y)
    {
        foreach (ref readonly var patch in _special.AsSpan())
        {
            double radius = patch.Width / 2, dx = x - patch.X - radius, dy = y - patch.Y - radius;
            if (dx * dx + dy * dy < radius * radius) return patch.Kind;
        }
        return null;
    }

    /// <summary>True when a tank of this size fits here.</summary>
    public bool IsFree(double x, double y, double radius)
    {
        if (x < radius || y < radius || x > Size - radius || y > Size - radius) return false;
        foreach (ref readonly var shape in (radius <= MaxReach ? Near(x, y) : _all).AsSpan())
        {
            if (shape.Overlaps(x, y, radius)) return false;
        }
        return true;
    }

    /// <summary>The obstacles that something at this spot can touch.</summary>
    private Shape[] Near(double x, double y) => _near[Cell(y) * _cells + Cell(x)];

    // --- Shooting ---

    /// <summary>True when a shot hits something here, or leaves the world.</summary>
    public bool StopsShot(double x, double y)
    {
        if (x < ShotRadius || y < ShotRadius || x > Size - ShotRadius || y > Size - ShotRadius) return true;
        foreach (ref readonly var shape in Near(x, y).AsSpan())
        {
            if (shape.StopsShots && shape.Overlaps(x, y, ShotRadius)) return true;
        }
        return false;
    }

    /// <summary>The direction in which a shot bounces off whatever stops it on the way from one point to the other.</summary>
    public double Bounce(double fromX, double fromY, double toX, double toY)
    {
        double angle = Math.Atan2(toY - fromY, toX - fromX);
        foreach (ref readonly var shape in Near(toX, toY).AsSpan())
        {
            if (!shape.StopsShots || !shape.IsRound || !shape.Overlaps(toX, toY, ShotRadius)) continue;
            double normal = Math.Atan2(toY - shape.Top, toX - shape.Left);
            return 2 * normal + Math.PI - angle;
        }

        bool flipX = StopsShot(toX, fromY), flipY = StopsShot(fromX, toY);
        if (!flipX && !flipY) flipX = flipY = true; // exactly on a corner
        return Math.Atan2(Math.Sin(angle) * (flipY ? -1 : 1), Math.Cos(angle) * (flipX ? -1 : 1));
    }

    public bool HasLineOfSight(double x1, double y1, double x2, double y2)
    {
        // A cell also knows the obstacles just outside it, so it is enough to look in the cells under a few points of the line
        double dx = x2 - x1, dy = y2 - y1;
        int steps = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) / CellSize);
        Shape[]? previous = null;
        for (int i = 0; i <= steps; i++)
        {
            double share = steps == 0 ? 0 : (double)i / steps;
            var near = Near(x1 + dx * share, y1 + dy * share);
            if (near == previous) continue;
            previous = near;
            foreach (ref readonly var shape in near.AsSpan())
            {
                if (shape.StopsShots && shape.Intersects(x1, y1, x2, y2)) return false;
            }
        }
        return true;
    }

    /// <summary>An obstacle prepared for the calculations: everything within a distance of a box. For a round obstacle
    /// the box is only its centre and the distance its radius, for any other one it is the other way around.</summary>
    private readonly struct Shape(Obstacle obstacle)
    {
        private readonly double _radius = obstacle.IsRound ? obstacle.Width / 2 : 0;
        private readonly double _right = obstacle.X + obstacle.Width - (obstacle.IsRound ? obstacle.Width / 2 : 0);
        private readonly double _bottom = obstacle.Y + obstacle.Height - (obstacle.IsRound ? obstacle.Height / 2 : 0);

        public readonly double Left = obstacle.X + (obstacle.IsRound ? obstacle.Width / 2 : 0);
        public readonly double Top = obstacle.Y + (obstacle.IsRound ? obstacle.Height / 2 : 0);
        public readonly bool IsRound = obstacle.IsRound;
        public readonly bool StopsShots = obstacle.StopsShots;

        public bool Overlaps(double x, double y, double radius)
        {
            double reach = radius + _radius;
            double dx = x < Left ? Left - x : x > _right ? x - _right : 0;
            if (dx >= reach) return false;
            double dy = y < Top ? Top - y : y > _bottom ? y - _bottom : 0;
            return dx * dx + dy * dy < reach * reach;
        }

        /// <summary>Moves a circle that overlaps to the nearest spot where it only touches.</summary>
        public void PushOut(ref double x, ref double y, double radius)
        {
            double reach = radius + _radius;
            double nearestX = Math.Clamp(x, Left, _right), nearestY = Math.Clamp(y, Top, _bottom);
            double dx = x - nearestX, dy = y - nearestY;
            double distance = Math.Sqrt(dx * dx + dy * dy);

            if (distance > 0.001)
            {
                x = nearestX + dx / distance * reach;
                y = nearestY + dy / distance * reach;
                return;
            }

            // The centre is inside the box: leave through the nearest side
            double left = x - Left, right = _right - x, top = y - Top, bottom = _bottom - y;
            double nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
            if (nearest == left) x = Left - reach;
            else if (nearest == right) x = _right + reach;
            else if (nearest == top) y = Top - reach;
            else y = _bottom + reach;
        }

        /// <summary>True when the line between two points touches the obstacle.</summary>
        public bool Intersects(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1, dy = y2 - y1;
            if (!IsRound)
            {
                double enter = 0, leave = 1;
                return Clip(x1, dx, Left, _right, ref enter, ref leave) && Clip(y1, dy, Top, _bottom, ref enter, ref leave);
            }

            double length = dx * dx + dy * dy;
            double nearest = length < 1e-9 ? 0 : Math.Clamp(((Left - x1) * dx + (Top - y1) * dy) / length, 0, 1);
            return Overlaps(x1 + nearest * dx, y1 + nearest * dy, 0);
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
}
