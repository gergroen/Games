using System.Text.Json.Serialization;

namespace Games.Models.Tanks;

[JsonConverter(typeof(JsonStringEnumConverter<GameMode>))]
public enum GameMode { Survival, Campaign }

/// <summary>What the player finds at a marker. A goal belongs to the mission that is going on.</summary>
public enum MarkerKind { Base, Outpost, Mission, Goal }

public enum MissionKind { Outpost, Escort, Bunker, Rescue, Sabotage, MegaTank }

/// <summary>The places of the campaign. In every one of them is a mission, except in the base.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PlaceId>))]
public enum PlaceId
{
    Base,
    Westfield, Eastbridge, Stonehill, OldMill,
    SandRidge, PalmOasis, DuneHarbor, RedRock,
    NorthPoint, IceRidge, Frostgate, WhiteValley
}

public readonly record struct Point(double X, double Y)
{
    public double DistanceTo(double x, double y) => Math.Sqrt((x - X) * (x - X) + (y - Y) * (y - Y));
    public double DistanceTo(Point other) => DistanceTo(other.X, other.Y);
}

/// <summary>
/// Divides a map into snow in the north, grassland in the middle and desert in the south. The borders are lines
/// from the west to the east: their Y at every <see cref="Step"/>.
/// </summary>
public sealed record Regions(double Step, double[] SnowBorder, double[] DesertBorder)
{
    public World At(double x, double y) =>
        y < Border(SnowBorder, x) ? World.Snow : y > Border(DesertBorder, x) ? World.Desert : World.Grassland;

    private double Border(double[] border, double x)
    {
        double position = Math.Clamp(x / Step, 0, border.Length - 1.001);
        int index = (int)position;
        return border[index] + (border[index + 1] - border[index]) * (position - index);
    }
}

/// <summary>What the browser remembers of a campaign.</summary>
/// <param name="Seed">Makes the same map every time.</param>
/// <param name="SideMissions">How many missions the player has won after the story.</param>
/// <param name="Choices">How many upgrades the player has earned but not chosen yet.</param>
public sealed record CampaignProgress(int Seed, int SideMissions = 0, int Choices = 0)
{
    public IReadOnlyList<PlaceId> Completed { get; init; } = [];
    public IReadOnlyList<UpgradeType> Upgrades { get; init; } = [];
}

/// <summary>A mission of the story.</summary>
/// <param name="Place">Where it is; for an escort that is where it goes to.</param>
/// <param name="Description">What the player has to do, in a few words.</param>
/// <param name="Briefing">What headquarters say on the radio when it starts.</param>
/// <param name="Debriefing">What they say when it is won.</param>
public sealed record MissionPlan(
    PlaceId Place, MissionKind Kind, int Chapter, string Name, string Description, string Briefing, string Debriefing)
{
    /// <summary>The last one of a chapter comes when the others are done.</summary>
    public bool IsFinale { get; init; }
    public bool IsAtNight { get; init; }

    public const int Chapters = 3;

    public static IReadOnlyList<MissionPlan> Story { get; } =
    [
        new(PlaceId.Westfield, MissionKind.Outpost, 1, "First outpost", "Capture Westfield and hold it",
            "Take Westfield, west of the base. We can repair your tank there from now on.",
            "Westfield is ours. Your tank is repaired there, and you come back there when it is lost."),
        new(PlaceId.Eastbridge, MissionKind.Escort, 1, "Supply run", "Escort the trucks to Eastbridge",
            "Eastbridge is out of ammunition. Stay close to the trucks, they wait for you.",
            "Eastbridge can fight again, thanks to you."),
        new(PlaceId.Stonehill, MissionKind.Bunker, 1, "Iron door", "Destroy the bunker at Stonehill",
            "Shells bounce off that bunker as long as its generators run. Take those out first.",
            "That door will not open again. One more thing to do here: our people in the Old Mill."),
        new(PlaceId.OldMill, MissionKind.Rescue, 1, "Night break", "Free the prisoners at the Old Mill",
            "Our people are locked up there. Break the gate and bring them home before dawn.",
            "They are home! The grassland is free. Now we go south, into the desert.") { IsFinale = true, IsAtNight = true },

        new(PlaceId.SandRidge, MissionKind.Sabotage, 2, "Blind spot", "Destroy three radar stations on Sand Ridge",
            "They see everything we do. Be quick, their alarm brings reinforcements.",
            "They are blind now. Our convoys can cross the desert."),
        new(PlaceId.PalmOasis, MissionKind.Outpost, 2, "Oasis", "Capture the Palm Oasis and hold it",
            "We need that water. Expect them to come back for it.",
            "Fresh water at last. The oasis is ours."),
        new(PlaceId.DuneHarbor, MissionKind.Escort, 2, "Long haul", "Escort the trucks to Dune Harbor",
            "A long way through the dunes, and they know that we are coming.",
            "All supplies are in Dune Harbor. We are ready for the fortress."),
        new(PlaceId.RedRock, MissionKind.Bunker, 2, "Red Rock", "Destroy the fortress at Red Rock",
            "The desert is theirs as long as this fortress stands. It has more generators than the last one.",
            "Red Rock has fallen, and with it the desert. Only the snow in the north is left.") { IsFinale = true },

        new(PlaceId.NorthPoint, MissionKind.Outpost, 3, "Cold front", "Capture North Point and hold it",
            "Mind the ice up there. Once we hold North Point, the road to the valley is open.",
            "North Point is ours. We can see the valley from here."),
        new(PlaceId.IceRidge, MissionKind.Sabotage, 3, "Radio silence", "Destroy three radar stations on Ice Ridge",
            "They are building something big in the valley. Take away their eyes before we go in.",
            "No signal from them any more. They do not know that we are coming."),
        new(PlaceId.Frostgate, MissionKind.Rescue, 3, "Frostgate", "Free the prisoners at Frostgate",
            "The engineers in that camp know what is in the valley. Bring them back alive.",
            "They call it the Colossus: a tank as big as a house. It has to go before it leaves the valley.") { IsAtNight = true },
        new(PlaceId.WhiteValley, MissionKind.MegaTank, 3, "Colossus", "Destroy the mega tank in the White Valley",
            "There it is. Break its tracks, then its turrets, and then its heart. Good luck.",
            "It is over. The Colossus is scrap, and the country is free. Thank you, commander!") { IsFinale = true }
    ];

    public static MissionPlan At(PlaceId place) => Story.Single(m => m.Place == place);
}
