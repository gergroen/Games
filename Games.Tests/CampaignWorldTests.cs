using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class CampaignWorldTests
{
    private static readonly CampaignWorld[] Worlds = [.. Enumerable.Range(1, 8).Select(seed => new CampaignWorld(seed))];

    public static IEnumerable<object[]> Seeds => Worlds.Select(w => new object[] { w.Seed });

    private static CampaignWorld WorldOf(int seed) => Worlds[seed - 1];

    [TestMethod]
    public void SameSeed_GivesTheSameWorld()
    {
        var again = new CampaignWorld(3);

        CollectionAssert.AreEqual(WorldOf(3).Map.Obstacles.ToArray(), again.Map.Obstacles.ToArray());
        CollectionAssert.AreEqual(WorldOf(3).Places.ToArray(), again.Places.ToArray());
        CollectionAssert.AreNotEqual(WorldOf(4).Map.Obstacles.ToArray(), again.Map.Obstacles.ToArray());
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void Roads_AreAlwaysFree(int seed)
    {
        var world = WorldOf(seed);

        foreach (var road in world.Roads)
        {
            var route = world.RouteAlong(road.From, road.To);
            for (double distance = 0; distance < route.Length; distance += 20)
            {
                var (x, y) = route.At(distance).Position;
                Assert.IsTrue(world.Map.IsFree(x, y, 50), $"{road.From} - {road.To} is blocked at {x:F0}, {y:F0}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void EveryPlace_CanBeReached(int seed)
    {
        const double step = 25;
        var world = WorldOf(seed);
        int count = (int)(CampaignWorld.Size / step);
        var reached = new bool[count, count];
        var todo = new Queue<(int X, int Y)>([Cell(world[PlaceId.Base].Center)]);
        while (todo.TryDequeue(out var cell))
        {
            var (x, y) = cell;
            if (x < 0 || y < 0 || x >= count || y >= count || reached[x, y] || !world.Map.IsFree((x + 0.5) * step, (y + 0.5) * step, 24)) continue;
            reached[x, y] = true;
            foreach (var next in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) }) todo.Enqueue(next);
        }

        foreach (var place in world.Places)
        {
            foreach (var goal in new[] { place.Center, place.Entrance })
            {
                var (x, y) = Cell(goal);
                Assert.IsTrue(reached[x, y], $"{place.Name} cannot be reached");
            }
        }

        static (int, int) Cell(Point point) => ((int)(point.X / step), (int)(point.Y / step));
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void WhatBelongsToAMission_HasRoom(int seed)
    {
        var world = WorldOf(seed);
        var spots = new Dictionary<MissionKind, (Point[] Spots, EnemyBehavior Kind)[]>
        {
            [MissionKind.Bunker] = [([new(0, 0)], EnemyBehavior.Bunker), (CampaignWorld.GeneratorSpots, EnemyBehavior.Generator), (CampaignWorld.TowerSpots, EnemyBehavior.Tower)],
            [MissionKind.Rescue] = [(CampaignWorld.PrisonerSpots, EnemyBehavior.Aggressive), (CampaignWorld.TowerSpots, EnemyBehavior.Tower)],
            [MissionKind.Sabotage] = [(CampaignWorld.RadarSpots, EnemyBehavior.Radar)],
            [MissionKind.MegaTank] = [([new(0, 0)], EnemyBehavior.MegaTank)]
        };

        foreach (var plan in MissionPlan.Story)
        {
            var place = world[plan.Place];
            if (plan.Kind != MissionKind.Escort) Assert.IsTrue(world.Map.IsFree(place.Entrance.X, place.Entrance.Y, Campaign.RingRadius), $"The ring of {place.Name} is blocked");
            foreach (var (offsets, kind) in spots.GetValueOrDefault(plan.Kind, []))
            {
                foreach (var spot in offsets)
                {
                    Assert.IsTrue(world.Map.IsFree(place.Center.X + spot.X, place.Center.Y + spot.Y, EnemyType.Of(kind).Radius), $"{kind} at {spot} in {place.Name}");
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void NoGap_IsTooNarrowForATank(int seed)
    {
        // An enemy that wants to go through a narrow gap stays there for the rest of the battle
        var world = WorldOf(seed);
        var all = world.Map.Obstacles.Where(o => o.Kind != ObstacleKind.Water).ToArray();
        foreach (var place in world.Places)
        {
            var near = all.Where(o => place.Center.DistanceTo(o.X, o.Y) < 700).ToArray();
            foreach (var a in near)
            {
                foreach (var b in near)
                {
                    double gapX = Math.Max(b.X - a.X - a.Width, a.X - b.X - b.Width), gapY = Math.Max(b.Y - a.Y - a.Height, a.Y - b.Y - b.Height);
                    double gap = Math.Sqrt(Math.Pow(Math.Max(0, gapX), 2) + Math.Pow(Math.Max(0, gapY), 2));
                    Assert.IsTrue(gap <= 24 || gap >= 48, $"{gap:F0} between {a} and {b} in {place.Name}");
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void Regions_HaveTheirOwnScenery(int seed)
    {
        var world = WorldOf(seed);

        Assert.AreEqual(World.Snow, world.Map.WorldAt(world[PlaceId.WhiteValley].Center.X, world[PlaceId.WhiteValley].Center.Y));
        Assert.AreEqual(World.Grassland, world.Map.WorldAt(world[PlaceId.Base].Center.X, world[PlaceId.Base].Center.Y));
        Assert.AreEqual(World.Desert, world.Map.WorldAt(world[PlaceId.PalmOasis].Center.X, world[PlaceId.PalmOasis].Center.Y));
        Assert.IsGreaterThan(200, world.Map.Obstacles.Count);
        foreach (var obstacle in world.Map.Obstacles)
        {
            // A village on the border can stand partly on the other side
            const double tolerance = 250;
            if (obstacle.Kind == ObstacleKind.Igloo) Assert.AreEqual(World.Snow, world.Map.WorldAt(obstacle.X, obstacle.Y - tolerance));
            if (obstacle.Kind == ObstacleKind.Cactus) Assert.AreEqual(World.Desert, world.Map.WorldAt(obstacle.X, obstacle.Y + tolerance));
        }
    }

    [TestMethod]
    public void Convoy_DrivesOnTheRoad_InOneLine()
    {
        var world = WorldOf(1);
        var route = world.RouteAlong(PlaceId.Base, PlaceId.PalmOasis, PlaceId.DuneHarbor);

        Assert.AreEqual(world[PlaceId.Base].Center, route.At(0).Position);
        Assert.AreEqual(world[PlaceId.DuneHarbor].Center, route.At(route.Length).Position);
        for (double distance = 0; distance < route.Length; distance += 10)
        {
            Assert.IsLessThan(11, route.At(distance).Position.DistanceTo(route.At(distance + 10).Position));
        }
    }
}
