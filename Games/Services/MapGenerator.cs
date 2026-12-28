using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// Makes a new battlefield. It is put together from sites, such as a farm, a village or a single tree.
/// Every world has its own sites.
/// </summary>
public static class MapGenerator
{
    private const double EdgeMargin = 130;
    private const double MinGap = 110; // wide enough for a boss, so every spot stays reachable
    private const double GroundGap = 20;
    private const double ClearCenterRadius = 260;
    private const double ClearCenterGround = 60;
    private const int Attempts = 80;

    /// <summary>Things that belong together. Their positions are relative to the middle of the site.</summary>
    private sealed record Site(Obstacle[] Obstacles, params GroundPatch[] Ground);

    /// <summary>A kind of site and how many of them a map gets, as long as there is room.</summary>
    private readonly record struct Ingredient(int Min, int Max, Func<Random, Site> Build);

    public static ObstacleMap Generate(Random random, double size, World world = World.Grassland)
    {
        var obstacles = new List<Obstacle>();
        var ground = new List<GroundPatch>();
        foreach (var (min, max, build) in Ingredients(world))
        {
            for (int count = random.Next(min, max + 1); count > 0; count--)
            {
                var site = Turn(build(random), random.Next(4));
                for (int attempt = 0; attempt < Attempts; attempt++)
                {
                    var moved = Move(site, Between(random, EdgeMargin, size - EdgeMargin), Between(random, EdgeMargin, size - EdgeMargin));
                    if (!Fits(moved, obstacles, ground, size)) continue;
                    obstacles.AddRange(moved.Obstacles);
                    ground.AddRange(moved.Ground);
                    break;
                }
            }
        }
        return new ObstacleMap(size, obstacles, world, ground);
    }

    /// <summary>Fills a square part of the world of the campaign with the sites that belong there.</summary>
    /// <param name="keepFree">Circles in which nothing may come, such as on the roads.</param>
    public static void Fill(
        Random random, double worldSize, double left, double top, double size, Regions regions,
        List<Obstacle> obstacles, List<GroundPatch> ground, IReadOnlyList<(Point Center, double Radius)> keepFree)
    {
        // Only what is nearby can be in the way, which saves a lot of time
        const double margin = 600;
        var area = new Box(left - margin, top - margin, size + 2 * margin, size + 2 * margin);
        var near = obstacles.Where(o => area.IsNear(Box.Of(o), 0)).ToList();
        var nearGround = ground.Where(g => area.IsNear(Box.Of(g), 0)).ToList();
        var free = keepFree.Where(f => area.IsNear(f.Center.X, f.Center.Y, f.Radius)).ToArray();
        var bounds = new Box(EdgeMargin, EdgeMargin, worldSize - 2 * EdgeMargin, worldSize - 2 * EdgeMargin);
        var world = regions.At(left + size / 2, top + size / 2);

        foreach (var (min, max, build) in Ingredients(world))
        {
            for (int count = random.Next(min, max + 1); count > 0; count--)
            {
                var site = Turn(build(random), random.Next(4));
                Box[] boxes = [.. site.Obstacles.Select(Box.Of), .. site.Ground.Select(Box.Of)];
                double reach = boxes.Max(b => Math.Max(Math.Max(-b.X, b.X + b.Width), Math.Max(-b.Y, b.Y + b.Height)));
                var inReach = Array.FindAll(free, f => new Box(left, top, size, size).IsNear(f.Center.X, f.Center.Y, f.Radius + reach * 1.5));
                for (int attempt = 0; attempt < Attempts; attempt++)
                {
                    double x = Between(random, left, left + size), y = Between(random, top, top + size);
                    if (regions.At(x, y) != world || !IsAllowed(boxes, x, y, bounds, inReach)) continue;
                    var moved = Move(site, x, y);
                    if (!HasRoom(moved, near, nearGround)) continue;
                    obstacles.AddRange(moved.Obstacles);
                    near.AddRange(moved.Obstacles);
                    ground.AddRange(moved.Ground);
                    nearGround.AddRange(moved.Ground);
                    break;
                }
            }
        }
    }

    /// <summary>Most attempts end here, so this makes no objects: that takes long in WebAssembly.</summary>
    private static bool IsAllowed(Box[] boxes, double x, double y, Box bounds, (Point Center, double Radius)[] keepFree)
    {
        foreach (var box in boxes)
        {
            var moved = box with { X = box.X + x, Y = box.Y + y };
            if (!bounds.Contains(moved)) return false;
            foreach (var (center, radius) in keepFree)
            {
                if (moved.IsNear(center.X, center.Y, radius)) return false;
            }
        }
        return true;
    }

    /// <summary>The biggest sites come first; the small ones fill the space that is left.</summary>
    private static Ingredient[] Ingredients(World world) => world switch
    {
        World.Desert =>
        [
            new(2, 2, Oasis),
            new(1, 1, random => Village(random, treeRadius: 13)),
            new(8, 10, SandPit),
            new(3, 5, Wall),
            new(6, 8, random => Round(ObstacleKind.Rock, Between(random, 26, 62))),
            new(3, 4, random => Round(ObstacleKind.Tree, Between(random, 36, 44))),
            new(5, 7, _ => Round(ObstacleKind.Tree, 13)),
            new(6, 9, _ => Round(ObstacleKind.Cactus, 13))
        ],
        World.Snow =>
        [
            new(1, 2, random => FrozenLake(random, hasOpenWater: true)),
            new(1, 1, random => Village(random, treeRadius: 22)),
            new(1, 2, random => FrozenLake(random, hasOpenWater: false)),
            new(7, 9, IceBlock),
            new(3, 4, random => Round(ObstacleKind.Igloo, Between(random, 38, 46))),
            new(4, 6, random => Round(ObstacleKind.Tree, Between(random, 46, 62))),
            new(4, 6, random => Round(ObstacleKind.Rock, Between(random, 26, 50))),
            new(9, 13, random => Round(ObstacleKind.Tree, Between(random, 18, 24)))
        ],
        World.Night =>
        [
            new(2, 2, random => Village(random, treeRadius: 24)),
            new(0, 1, Farm),
            new(1, 1, Pond),
            new(4, 6, Wall),
            new(2, 4, Hedge),
            new(3, 4, random => Round(ObstacleKind.Tree, Between(random, 46, 66))),
            new(2, 4, random => Round(ObstacleKind.Rock, Between(random, 26, 50))),
            new(5, 8, random => Round(ObstacleKind.Tree, Between(random, 21, 28)))
        ],
        _ =>
        [
            new(1, 2, Farm),
            new(1, 1, random => Village(random, treeRadius: 24)),
            new(1, 2, Pond),
            new(4, 6, Hedge),
            new(2, 4, Wall),
            new(3, 5, random => Round(ObstacleKind.Tree, Between(random, 46, 66))),
            new(3, 4, random => Round(ObstacleKind.Rock, Between(random, 26, 50))),
            new(6, 9, random => Round(ObstacleKind.Tree, Between(random, 21, 28)))
        ]
    };

    // --- Sites ---

    private static Site Farm(Random random)
    {
        double barn = Between(random, 160, 200);
        return new(
            [
                new(-60 - barn, -190, barn, 110, ObstacleKind.Barn),
                Obstacle.Round(ObstacleKind.Silo, -86 - barn, -135, 30), // against the barn
                new(60, -180, 130, 92, ObstacleKind.House),
                Obstacle.Round(ObstacleKind.HayBale, 190, 60, 17),
                Obstacle.Round(ObstacleKind.HayBale, 190, 210, 17)
            ],
            new GroundPatch(-60, -165, 120, 60, GroundKind.Road),
            new GroundPatch(-230, 20, 360, 210, GroundKind.Field));
    }

    /// <summary>Houses on both sides of a road, here and there with a tree instead.</summary>
    private static Site Village(Random random, double treeRadius)
    {
        const double plot = 245, roadWidth = 56, distance = MinGap / 2 + 2; // between the houses and the middle of the road
        int columns = random.Next(2, 4);
        var obstacles = new List<Obstacle>();
        for (int i = 0; i < 2 * columns; i++)
        {
            double x = (i / 2 - (columns - 1) / 2.0) * plot;
            int side = i % 2 == 0 ? -1 : 1;
            if (random.Next(4) == 0)
            {
                obstacles.Add(Obstacle.Round(ObstacleKind.Tree, x, side * (distance + 30), treeRadius));
                continue;
            }
            double width = 2 * Between(random, 54, 67), depth = Between(random, 84, 100);
            obstacles.Add(new(x - width / 2, side < 0 ? -distance - depth : distance, width, depth, ObstacleKind.House));
        }
        return new([.. obstacles], new GroundPatch(-columns * plot / 2, -roadWidth / 2, columns * plot, roadWidth, GroundKind.Road));
    }

    private static Site Pond(Random random)
    {
        double radius = Between(random, 72, 112);
        return new(
        [
            Obstacle.Round(ObstacleKind.Water, 0, 0, radius),
            Obstacle.Round(ObstacleKind.Tree, radius + 8, 0, 24)
        ]);
    }

    /// <summary>Water with palms on the bank and grass around it.</summary>
    private static Site Oasis(Random random)
    {
        double radius = Between(random, 80, 108);
        int palms = random.Next(4, 7);
        double start = random.NextDouble() * Math.PI;
        var obstacles = new List<Obstacle> { Obstacle.Round(ObstacleKind.Water, 0, 0, radius) };
        for (int i = 0; i < palms; i++)
        {
            double angle = start + (i + random.NextDouble() * 0.5) * 2 * Math.PI / palms;
            obstacles.Add(Obstacle.Round(ObstacleKind.Tree, Math.Round(Math.Cos(angle) * (radius - 4)), Math.Round(Math.Sin(angle) * (radius - 4)), 13));
        }
        return new([.. obstacles], GroundPatch.Round(GroundKind.Grass, 0, 0, radius + 50));
    }

    /// <summary>Slippery ice. Where it is broken, ice floes drift in the open water.</summary>
    private static Site FrozenLake(Random random, bool hasOpenWater)
    {
        double radius = hasOpenWater ? Between(random, 200, 230) : Between(random, 140, 200);
        return new(
            hasOpenWater ? [Obstacle.Round(ObstacleKind.Water, 0, 0, Between(random, 76, 100))] : [],
            GroundPatch.Round(GroundKind.Ice, 0, 0, radius));
    }

    private static Site SandPit(Random random) => new([], GroundPatch.Round(GroundKind.Sand, 0, 0, Between(random, 75, 130)));

    private static Site Wall(Random random)
    {
        double block = Between(random, 80, 130);
        return random.Next(3) == 0
            ? Block(ObstacleKind.Wall, block, block)
            : Block(ObstacleKind.Wall, Between(random, 150, 300), Between(random, 44, 60));
    }

    private static Site Hedge(Random random) => Block(ObstacleKind.Hedge, Between(random, 150, 260), 36);

    private static Site IceBlock(Random random) => Block(ObstacleKind.IceBlock, Between(random, 80, 170), Between(random, 50, 76));

    private static Site Block(ObstacleKind kind, double width, double height) => new([new(-Math.Round(width / 2), -Math.Round(height / 2), width, height, kind)]);

    private static Site Round(ObstacleKind kind, double radius) => new([Obstacle.Round(kind, 0, 0, radius)]);

    // --- Placing a site ---

    private static Site Turn(Site site, int quarters)
    {
        for (; quarters > 0; quarters--)
        {
            site = new(
                [.. site.Obstacles.Select(o => o with { X = -o.Y - o.Height, Y = o.X, Width = o.Height, Height = o.Width })],
                [.. site.Ground.Select(g => g with { X = -g.Y - g.Height, Y = g.X, Width = g.Height, Height = g.Width })]);
        }
        return site;
    }

    private static Site Move(Site site, double x, double y) => new(
        [.. site.Obstacles.Select(o => o with { X = o.X + x, Y = o.Y + y })],
        [.. site.Ground.Select(g => g with { X = g.X + x, Y = g.Y + y })]);

    private static bool Fits(Site site, List<Obstacle> obstacles, List<GroundPatch> ground, double size)
    {
        var world = new Box(EdgeMargin, EdgeMargin, size - 2 * EdgeMargin, size - 2 * EdgeMargin);
        foreach (var obstacle in site.Obstacles)
        {
            var box = Box.Of(obstacle);
            if (!world.Contains(box) || box.IsNear(size / 2, size / 2, ClearCenterRadius)) return false;
        }
        foreach (var patch in site.Ground)
        {
            var box = Box.Of(patch);
            if (!world.Contains(box) || box.IsNear(size / 2, size / 2, ClearCenterGround)) return false;
        }
        return HasRoom(site, obstacles, ground);
    }

    /// <summary>True when nothing that is already there is too close.</summary>
    private static bool HasRoom(Site site, List<Obstacle> obstacles, List<GroundPatch> ground)
    {
        foreach (var obstacle in site.Obstacles)
        {
            var box = Box.Of(obstacle);
            if (obstacles.Exists(other => box.IsNear(Box.Of(other), MinGap))) return false;
            if (ground.Exists(other => box.IsNear(Box.Of(other), GroundGap))) return false;
        }
        foreach (var patch in site.Ground)
        {
            var box = Box.Of(patch);
            if (obstacles.Exists(other => box.IsNear(Box.Of(other), GroundGap))) return false;
            if (ground.Exists(other => box.IsNear(Box.Of(other), GroundGap))) return false;
        }
        return true;
    }

    private static double Between(Random random, double min, double max) => Math.Round(min + random.NextDouble() * (max - min));

    private readonly record struct Box(double X, double Y, double Width, double Height)
    {
        public static Box Of(Obstacle o) => new(o.X, o.Y, o.Width, o.Height);
        public static Box Of(GroundPatch g) => new(g.X, g.Y, g.Width, g.Height);

        public bool Contains(Box other) =>
            other.X >= X && other.Y >= Y && other.X + other.Width <= X + Width && other.Y + other.Height <= Y + Height;

        public bool IsNear(Box other, double gap) =>
            X < other.X + other.Width + gap && other.X < X + Width + gap &&
            Y < other.Y + other.Height + gap && other.Y < Y + Height + gap;

        public bool IsNear(double x, double y, double distance)
        {
            double dx = x - Math.Clamp(x, X, X + Width), dy = y - Math.Clamp(y, Y, Y + Height);
            return dx * dx + dy * dy < distance * distance;
        }
    }
}
