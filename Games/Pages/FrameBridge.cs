using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Games.Models.Tanks;
using Games.Services;

namespace Games.Pages;

/// <summary>
/// The fast road between .NET and wwwroot/js/tanks/bridge.js, for what happens in every frame. Everything else goes
/// through the normal JavaScript interop of Blazor.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class FrameBridge
{
    private static readonly FrameWriter Writer = new();

    /// <summary>The page that is open now.</summary>
    internal static Tanks? Game { get; set; }

    /// <summary>The memory in which <see cref="Frame"/> leaves its result. JavaScript reads it without copying.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.MemoryView>]
    internal static ArraySegment<double> GetBuffer() => Writer.Buffer;

    /// <summary>Simulates a frame and returns how many numbers it has; zero when the page is closed.</summary>
    [JSExport]
    internal static int Frame(double dt, double moveX, double moveY, double aimX, double aimY, bool fire, bool missile, bool airstrike) =>
        Game is null ? 0 : Writer.Write(Game.Frame(dt, new PlayerInput(moveX, moveY, aimX, aimY, fire, missile, airstrike)));

    /// <summary>The names that belong to the numbers in a frame, so JavaScript does not need a list of its own.</summary>
    [JSExport]
    internal static string[] GetNames(string list) => list switch
    {
        "phases" => Enum.GetNames<GamePhase>(),
        "kinds" => FrameWriter.KindNames,
        "teams" => Enum.GetNames<Team>(),
        "powerUps" => Enum.GetNames<PowerUpType>(),
        "markers" => Enum.GetNames<MarkerKind>(),
        "events" => Enum.GetNames<GameEventType>(),
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, null)
    };
}
