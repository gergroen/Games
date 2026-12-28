using Games.Models.Tanks;

namespace Games.Services;

/// <summary>A place in the world of the campaign, with the ring in which its mission starts.</summary>
public sealed record Place(PlaceId Id, Point Center, Point Entrance)
{
    /// <summary>The name for the player, such as "Palm Oasis".</summary>
    public string Name => NameOf(Id);

    public static string NameOf(PlaceId id) => string.Concat(id.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? $" {c}" : $"{c}"));
}

/// <summary>A road between two places, as a row of points that are close together.</summary>
public sealed record Road(PlaceId From, PlaceId To, Point[] Points);

/// <summary>
/// The world of the campaign: snow in the north, desert in the south and the base in the middle. The places are always
/// roughly in the same spot, so every campaign has the same story on another map. The same seed gives the same map.
/// </summary>
public sealed class CampaignWorld
{
    public const double Size = 7500;

    /// <summary>No tree or building is this close to the middle of a road, so a convoy never gets stuck.</summary>
    public const double RoadClearance = 90;

    /// <summary>How far from its middle a place has only what belongs to it.</summary>
    public const double PlaceRadius = 440;
    private const double ArenaRadius = 640;

    private const double EntranceDistance = 830; // far enough for the guards not to see who waits there
    private const double EntranceRadius = 130;
    private const double RegionSize = 2500; // the same as a map in survival, so the scenery is as dense
    private const double BorderStep = 250;
    private const double RoadStep = 30;
    private const double FenceSize = 190; // from the middle of a prison camp to its fence

    /// <summary>The middle of every place, before it moves a little.</summary>
    private static readonly Dictionary<PlaceId, Point> Centers = new()
    {
        [PlaceId.Base] = new(3750, 3750),
        [PlaceId.Westfield] = new(1150, 3750),
        [PlaceId.Eastbridge] = new(6350, 3750),
        [PlaceId.OldMill] = new(2450, 2990),
        [PlaceId.Stonehill] = new(5050, 4610),
        [PlaceId.DuneHarbor] = new(1200, 6350),
        [PlaceId.PalmOasis] = new(3750, 6400),
        [PlaceId.RedRock] = new(6300, 6350),
        [PlaceId.SandRidge] = new(2450, 5560),
        [PlaceId.Frostgate] = new(1200, 1150),
        [PlaceId.WhiteValley] = new(3750, 1050),
        [PlaceId.NorthPoint] = new(6300, 1150),
        [PlaceId.IceRidge] = new(5100, 1960)
    };

    /// <summary>The roads. The second place has its entrance on the road from the first one, unless an earlier road came there already.</summary>
    private static readonly (PlaceId From, PlaceId To)[] Connections =
    [
        (PlaceId.Base, PlaceId.Westfield), (PlaceId.Base, PlaceId.Eastbridge), (PlaceId.Base, PlaceId.PalmOasis), (PlaceId.Base, PlaceId.WhiteValley),
        (PlaceId.Westfield, PlaceId.Frostgate), (PlaceId.Eastbridge, PlaceId.NorthPoint), (PlaceId.PalmOasis, PlaceId.DuneHarbor),
        (PlaceId.Eastbridge, PlaceId.RedRock), (PlaceId.Frostgate, PlaceId.WhiteValley), (PlaceId.WhiteValley, PlaceId.NorthPoint),
        (PlaceId.Westfield, PlaceId.DuneHarbor), (PlaceId.PalmOasis, PlaceId.RedRock)
    ];

    private readonly Dictionary<PlaceId, Place> _places = [];

    public CampaignWorld(int seed)
    {
        Seed = seed;
        var random = new Random(seed);
        var regions = CreateRegions(random);
        var centers = Centers.ToDictionary(c => c.Key, c => c.Key == PlaceId.Base ? c.Value : new Point(
            c.Value.X + random.Next(-110, 111), c.Value.Y + random.Next(-80, 81)));
        Roads = [.. Connections.Select(c => EndAtFence(CreateRoad(random, c.From, centers[c.From], c.To, centers[c.To]), centers))];

        foreach (var (id, center) in centers)
        {
            // On the road, or in a straight line from the base
            var road = Roads.FirstOrDefault(r => r.To == id);
            var entrance = id == PlaceId.Base ? center : road is not null
                ? road.Points.Last(p => p.DistanceTo(center) >= EntranceDistance)
                : Towards(center, centers[PlaceId.Base], EntranceDistance);
            _places[id] = new Place(id, center, entrance);
        }
        Map = CreateMap(random, regions);
    }

    public int Seed { get; }
    public ObstacleMap Map { get; }
    public IReadOnlyList<Road> Roads { get; }
    public IReadOnlyCollection<Place> Places => _places.Values;

    public Place this[PlaceId id] => _places[id];

    /// <summary>The road along these places, in the direction of the last one.</summary>
    public Route RouteAlong(params PlaceId[] places)
    {
        var points = new List<Point>();
        for (int i = 1; i < places.Length; i++)
        {
            var road = Roads.Single(r => (r.From, r.To) == (places[i - 1], places[i]) || (r.To, r.From) == (places[i - 1], places[i]));
            points.AddRange(road.From == places[i - 1] ? road.Points : road.Points.Reverse());
        }
        return new Route(points);
    }

    /// <summary>True inside a prison camp, where nobody should appear who has to get out.</summary>
    public bool IsFenced(double x, double y) => Prisons.Any(p => IsFenced(x, y, _places[p].Center));

    private static bool IsFenced(double x, double y, Point prison) => Math.Max(Math.Abs(x - prison.X), Math.Abs(y - prison.Y)) < FenceSize + 30;

    // --- What belongs to a kind of mission. The positions are relative to the middle of the place ---

    /// <summary>In the opening of the fence. The way out is to the south.</summary>
    public static readonly Point GateSpot = new(0, FenceSize);
    public static readonly Point[] PrisonerSpots = [new(-90, -70), new(0, -100), new(90, -70)];
    public static readonly Point[] RadarSpots = [new(-300, 170), new(300, 170), new(0, -330)];

    /// <summary>Around a bunker; the fortress has them all, a normal bunker the first three.</summary>
    public static readonly Point[] GeneratorSpots = [new(-290, 140), new(180, 240), new(160, -260), new(-150, -300)];
    public static readonly Point[] TowerSpots = [new(-235, -235), new(235, 235), new(235, -235), new(-235, 235)];

    private static readonly PlaceId[] Prisons = [.. MissionPlan.Story.Where(m => m.Kind == MissionKind.Rescue).Select(m => m.Place)];

    private static IEnumerable<Obstacle> Fortifications(PlaceId place) => place == PlaceId.Base
        ?
        [
            // Barracks and stores between the roads, with sandbags towards the outside
            new(-300, -270, 170, 100, ObstacleKind.Barn), Obstacle.Round(ObstacleKind.Silo, -255, -125, 30),
            new(130, -270, 128, 92, ObstacleKind.House), new(130, 175, 128, 92, ObstacleKind.House), new(-290, 160, 170, 100, ObstacleKind.Barn),
            .. Corners(400, 90)
        ]
        : MissionPlan.At(place).Kind switch
        {
            MissionKind.Outpost => Corners(270, 110),
            MissionKind.Escort =>
            [
                new(-260, -240, 160, 100, ObstacleKind.Barn), new(120, -240, 128, 92, ObstacleKind.House), new(120, 150, 128, 92, ObstacleKind.House),
                Obstacle.Round(ObstacleKind.Silo, -200, 190, 30), Obstacle.Round(ObstacleKind.HayBale, -130, 210, 17)
            ],
            // A wall on the side of the bunker gives cover to who attacks a generator
            MissionKind.Bunker => [.. GeneratorSpots.Select(s => Cover(s, 62)), .. Corners(400, 80)],
            MissionKind.Rescue => Fence(),
            MissionKind.Sabotage => RadarSpots.SelectMany(s => new[] { Cover(s, 62), Cover(s, -72) }),
            _ => // the arena of the mega tank, with something to hide behind
            [
                new(-420, -200, 110, 60, ObstacleKind.IceBlock), new(310, -240, 60, 120, ObstacleKind.IceBlock), new(-380, 190, 60, 120, ObstacleKind.IceBlock),
                new(290, 220, 120, 60, ObstacleKind.IceBlock), new(-60, -440, 120, 50, ObstacleKind.IceBlock)
            ]
        };

    /// <summary>Four corners of sandbags; the roads go through the openings.</summary>
    private static IEnumerable<Obstacle> Corners(double distance, double length)
    {
        const double thickness = 26;
        foreach (int x in new[] { -1, 1 })
        {
            foreach (int y in new[] { -1, 1 })
            {
                yield return new(x < 0 ? -distance : distance - length, y < 0 ? -distance : distance - thickness, length, thickness, ObstacleKind.Sandbags);
                yield return new(x < 0 ? -distance : distance - thickness, y < 0 ? -distance + thickness : distance - length, thickness, length - thickness, ObstacleKind.Sandbags);
            }
        }
    }

    /// <summary>Sandbags on the line between a spot and the middle of its place, at this distance from the spot.</summary>
    private static Obstacle Cover(Point spot, double distance)
    {
        var (x, y) = Towards(spot, new Point(0, 0), distance);
        bool isWide = Math.Abs(spot.Y) > Math.Abs(spot.X);
        double width = isWide ? 90 : 26, height = isWide ? 26 : 90;
        return new(Math.Round(x - width / 2), Math.Round(y - height / 2), width, height, ObstacleKind.Sandbags);
    }

    private static IEnumerable<Obstacle> Fence()
    {
        const double thickness = 14, opening = 44; // half of the gate
        yield return new(-FenceSize, -FenceSize, 2 * FenceSize, thickness, ObstacleKind.Fence);
        yield return new(-FenceSize, -FenceSize + thickness, thickness, 2 * FenceSize - 2 * thickness, ObstacleKind.Fence);
        yield return new(FenceSize - thickness, -FenceSize + thickness, thickness, 2 * FenceSize - 2 * thickness, ObstacleKind.Fence);
        yield return new(-FenceSize, FenceSize - thickness, FenceSize - opening, thickness, ObstacleKind.Fence);
        yield return new(opening, FenceSize - thickness, FenceSize - opening, thickness, ObstacleKind.Fence);
    }

    // --- Making the map ---

    private static Regions CreateRegions(Random random)
    {
        return new Regions(BorderStep, Border(2480), Border(5030));

        double[] Border(double middle)
        {
            double phase = random.NextDouble() * Math.PI * 2;
            return [.. Enumerable.Range(0, (int)(Size / BorderStep) + 1).Select(i => Math.Round(middle + 90 * Math.Sin(i * 0.55 + phase) + 45 * Math.Sin(i * 1.7 + phase)))];
        }
    }

    /// <summary>Leaves and arrives straight, so it fits between the walls of a place, and winds a little in between.</summary>
    private static Road CreateRoad(Random random, PlaceId from, Point start, PlaceId to, Point end)
    {
        const double straight = 480;
        bool isHorizontal = Math.Abs(end.X - start.X) > Math.Abs(end.Y - start.Y);
        double sign = isHorizontal ? Math.Sign(end.X - start.X) : Math.Sign(end.Y - start.Y);
        Point Shift(Point p, double along, double beside) => isHorizontal ? new(p.X + along * sign, p.Y + beside) : new(p.X + beside, p.Y + along * sign);

        Point leave = Shift(start, straight, 0), arrive = Shift(end, -straight, 0);
        double bend = random.Next(80, 160) * (random.Next(2) == 0 ? -1 : 1);
        Point[] corners =
        [
            start, Shift(start, straight / 2, 0), leave,
            Shift(Between(leave, arrive, 0.33), 0, bend), Shift(Between(leave, arrive, 0.67), 0, -bend),
            arrive, Shift(end, -straight / 2, 0), end
        ];
        return new Road(from, to, [.. Smooth(corners)]);
    }

    /// <summary>No road goes through a prison camp.</summary>
    private static Road EndAtFence(Road road, Dictionary<PlaceId, Point> centers)
    {
        if (!Prisons.Contains(road.From) && !Prisons.Contains(road.To)) return road;
        return road with { Points = [.. road.Points.Where(p => !Prisons.Any(prison => IsFenced(p.X, p.Y, centers[prison])))] };
    }

    /// <summary>A smooth line through all corners (a Catmull-Rom spline), with a point every few meters.</summary>
    private static IEnumerable<Point> Smooth(Point[] corners)
    {
        for (int i = 0; i < corners.Length - 1; i++)
        {
            Point a = corners[Math.Max(0, i - 1)], b = corners[i], c = corners[i + 1], d = corners[Math.Min(corners.Length - 1, i + 2)];
            int steps = (int)Math.Ceiling(b.DistanceTo(c) / RoadStep);
            for (int step = 0; step < steps; step++)
            {
                double t = (double)step / steps;
                yield return new(Math.Round(Spline(a.X, b.X, c.X, d.X, t), 1), Math.Round(Spline(a.Y, b.Y, c.Y, d.Y, t), 1));
            }
        }
        yield return corners[^1];
    }

    private static double Spline(double a, double b, double c, double d, double t) =>
        0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

    private static Point Between(Point a, Point b, double share) => new(a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share);

    private static Point Towards(Point from, Point to, double distance) => Between(from, to, distance / from.DistanceTo(to));

    private ObstacleMap CreateMap(Random random, Regions regions)
    {
        var obstacles = new List<Obstacle>();
        var ground = new List<GroundPatch>();
        foreach (var place in Places)
        {
            obstacles.AddRange(Fortifications(place.Id).Select(o => o with { X = Math.Round(o.X + place.Center.X), Y = Math.Round(o.Y + place.Center.Y) }));
        }

        // Nothing may stand on a road, in a place or in an entrance
        var keepFree = new List<(Point Center, double Radius)>();
        keepFree.AddRange(Places.Select(p => (p.Center, p.Id == PlaceId.WhiteValley ? ArenaRadius : PlaceRadius)));
        keepFree.AddRange(Places.Select(p => (p.Entrance, EntranceRadius)));
        keepFree.AddRange(Roads.SelectMany(r => r.Points.Where((_, i) => i % 2 == 0)).Select(p => (p, RoadClearance + RoadStep / 2)));

        for (double top = 0; top < Size; top += RegionSize)
        {
            for (double left = 0; left < Size; left += RegionSize)
            {
                MapGenerator.Fill(random, Size, left, top, RegionSize, regions, obstacles, ground, keepFree);
            }
        }
        return new ObstacleMap(Size, obstacles, World.Grassland, ground, regions);
    }
}

/// <summary>A line to drive along. Every position on it is a distance from its start.</summary>
public sealed class Route
{
    private readonly IReadOnlyList<Point> _points;
    private readonly double[] _distances;

    public Route(IReadOnlyList<Point> points)
    {
        _points = points;
        _distances = new double[points.Count];
        for (int i = 1; i < points.Count; i++) _distances[i] = _distances[i - 1] + points[i - 1].DistanceTo(points[i]);
    }

    public double Length => _distances[^1];

    /// <summary>The position at a distance from the start, and the direction in which the line goes there.</summary>
    public (Point Position, double Angle) At(double distance)
    {
        int index = Array.BinarySearch(_distances, Math.Clamp(distance, 0, Length));
        if (index < 0) index = ~index - 1;
        index = Math.Clamp(index, 0, _points.Count - 2);
        while (index < _points.Count - 2 && _distances[index + 1] - _distances[index] < 1e-6) index++; // two roads that meet share a point
        Point from = _points[index], to = _points[index + 1];
        double length = Math.Max(_distances[index + 1] - _distances[index], 1e-6);
        double share = Math.Clamp((distance - _distances[index]) / length, 0, 1);
        return (new(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share), Math.Atan2(to.Y - from.Y, to.X - from.X));
    }
}
