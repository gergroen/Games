using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class MapGeneratorTests
{
    private const double Size = BattlefieldService.WorldSize;
    private const int Maps = 40;

    public static IEnumerable<object[]> Worlds => Enum.GetValues<World>().Select(w => new object[] { w });

    [TestMethod]
    [DynamicData(nameof(Worlds))]
    public void EveryMap_KeepsTheStartFree_AndIsWellFilled(World world)
    {
        for (int seed = 0; seed < Maps; seed++)
        {
            var map = MapGenerator.Generate(new Random(seed), Size, world);
            Assert.IsTrue(map.IsFree(Size / 2, Size / 2, 200), $"Start blocked on map {seed}");
            Assert.IsNull(map.SpecialGroundAt(Size / 2, Size / 2), $"Sand or ice at the start of map {seed}");
            Assert.IsGreaterThanOrEqualTo(25, map.Obstacles.Count, $"Map {seed} is almost empty");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Worlds))]
    public void EveryMap_HasTheThingsOfItsWorld(World world)
    {
        ObstacleKind[] obstacles = world switch
        {
            World.Desert => [ObstacleKind.Water, ObstacleKind.Tree, ObstacleKind.House, ObstacleKind.Rock, ObstacleKind.Cactus],
            World.Snow => [ObstacleKind.Water, ObstacleKind.Tree, ObstacleKind.House, ObstacleKind.IceBlock, ObstacleKind.Igloo],
            World.Night => [ObstacleKind.Water, ObstacleKind.Tree, ObstacleKind.House, ObstacleKind.Wall],
            _ => [ObstacleKind.Water, ObstacleKind.Tree, ObstacleKind.House, ObstacleKind.Barn, ObstacleKind.Hedge]
        };
        GroundKind[] ground = world switch
        {
            World.Desert => [GroundKind.Sand, GroundKind.Grass, GroundKind.Road],
            World.Snow => [GroundKind.Ice, GroundKind.Road],
            World.Night => [GroundKind.Road],
            _ => [GroundKind.Field, GroundKind.Road]
        };

        for (int seed = 0; seed < Maps; seed++)
        {
            var map = MapGenerator.Generate(new Random(seed), Size, world);
            foreach (var kind in obstacles) Assert.IsTrue(map.Obstacles.Any(o => o.Kind == kind), $"No {kind} on map {seed}");
            foreach (var kind in ground) Assert.IsTrue(map.Ground.Any(g => g.Kind == kind), $"No {kind} on map {seed}");
            Assert.AreEqual(world == World.Desert, map.Ground.Any(g => g.Kind == GroundKind.Sand));
            Assert.AreEqual(world == World.Snow, map.Ground.Any(g => g.Kind == GroundKind.Ice));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Worlds))]
    public void EverySpot_CanBeReached_ByEveryTank(World world)
    {
        double[] sizes = [EnemyType.Of(EnemyBehavior.Kamikaze).Radius, EnemyType.Of(EnemyBehavior.Howitzer).Radius];
        for (int seed = 0; seed < Maps; seed++)
        {
            var map = MapGenerator.Generate(new Random(seed), Size, world);
            foreach (double radius in sizes)
            {
                var (free, reached) = Explore(map, radius);
                Assert.AreEqual(free, reached, $"A tank with radius {radius} cannot go everywhere on map {seed}");
            }
        }
    }

    [TestMethod]
    public void EveryKind_HasADrawing()
    {
        string script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../Games/wwwroot/js/tanks/props.js"));
        string boxes = Section("BOXES"), round = Section("ROUND");

        foreach (var kind in Enum.GetValues<ObstacleKind>())
        {
            bool isRound = new Obstacle(0, 0, 10, 10, kind).IsRound;
            Assert.Contains($" {kind}:", isRound ? round : boxes);
        }
        foreach (var kind in Enum.GetNames<GroundKind>()) Assert.Contains($" {kind}:", boxes + round);

        string Section(string name)
        {
            int start = script.IndexOf($"export const {name} = {{", StringComparison.Ordinal);
            return script[start..script.IndexOf("};", start, StringComparison.Ordinal)];
        }
    }

    /// <summary>Counts the spots where a tank fits, and how many of those it can drive to from the start.</summary>
    private static (int Free, int Reached) Explore(ObstacleMap map, double radius)
    {
        const int step = 10, count = (int)Size / step;
        var isFree = new bool[count, count];
        int free = 0;
        for (int x = 0; x < count; x++)
        {
            for (int y = 0; y < count; y++)
            {
                isFree[x, y] = map.IsFree(x * step, y * step, radius);
                if (isFree[x, y]) free++;
            }
        }

        int reached = 0;
        var queue = new Queue<(int X, int Y)>([(count / 2, count / 2)]);
        while (queue.TryDequeue(out var spot))
        {
            if (spot.X < 0 || spot.Y < 0 || spot.X >= count || spot.Y >= count || !isFree[spot.X, spot.Y]) continue;
            isFree[spot.X, spot.Y] = false;
            reached++;
            queue.Enqueue((spot.X - 1, spot.Y));
            queue.Enqueue((spot.X + 1, spot.Y));
            queue.Enqueue((spot.X, spot.Y - 1));
            queue.Enqueue((spot.X, spot.Y + 1));
        }
        return (free, reached);
    }
}
