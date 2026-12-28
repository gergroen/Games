using System.Text.Json;
using Games.Models.Tanks;
using Microsoft.JSInterop;

namespace Games.Services;

/// <summary>What the browser remembers between visits.</summary>
public sealed record PlayerProgress(int Xp = 0, int HighScore = 0, int BestWave = 0, bool Muted = false, World World = World.Grassland)
{
    public GameSettings Settings { get; init; } = new();
    public TankKind Tank { get; init; }
    public GameMode Mode { get; init; }

    /// <summary>Null when the player never started the campaign.</summary>
    public CampaignProgress? Campaign { get; init; }
}

/// <summary>What the player can change in the settings. The volumes are percentages.</summary>
public sealed record GameSettings(int MusicVolume = 100, int EffectsVolume = 100, bool Vibration = true, bool ScreenShake = true);

/// <summary>Keeps the player's progress in the browser's local storage.</summary>
public class PlayerProgressStore(IJSRuntime js)
{
    private const string Key = "tanks.progress";

    public async Task<PlayerProgress> LoadAsync()
    {
        try
        {
            return Parse(await js.InvokeAsync<string?>("localStorage.getItem", Key));
        }
        catch (JSException)
        {
            return new PlayerProgress(); // storage is blocked, for example in a private window
        }
    }

    public async Task SaveAsync(PlayerProgress progress)
    {
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", Key, JsonSerializer.Serialize(progress));
        }
        catch (JSException)
        {
            // Storage is blocked or full: the game still works, it just does not remember anything.
        }
    }

    /// <summary>Reads stored progress; anything unreadable counts as a fresh start.</summary>
    public static PlayerProgress Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new PlayerProgress();
        try
        {
            var stored = JsonSerializer.Deserialize<PlayerProgress>(json) ?? new PlayerProgress();
            var settings = stored.Settings ?? new GameSettings();
            return stored with
            {
                Xp = Math.Clamp(stored.Xp, 0, 1_000_000),
                HighScore = Math.Max(0, stored.HighScore),
                BestWave = Math.Max(0, stored.BestWave),
                World = Enum.IsDefined(stored.World) ? stored.World : World.Grassland,
                Tank = Enum.IsDefined(stored.Tank) ? stored.Tank : TankKind.Standard,
                Mode = Enum.IsDefined(stored.Mode) ? stored.Mode : GameMode.Survival,
                Campaign = Check(stored.Campaign),
                Settings = settings with
                {
                    MusicVolume = Math.Clamp(settings.MusicVolume, 0, 100),
                    EffectsVolume = Math.Clamp(settings.EffectsVolume, 0, 100)
                }
            };
        }
        catch (JsonException)
        {
            return new PlayerProgress();
        }
    }

    private static CampaignProgress? Check(CampaignProgress? stored) => stored is null ? null : stored with
    {
        Completed = [.. (stored.Completed ?? []).Distinct().Where(p => MissionPlan.Story.Any(m => m.Place == p))],
        Upgrades = [.. (stored.Upgrades ?? []).Where(u => Enum.IsDefined(u))],
        SideMissions = Math.Clamp(stored.SideMissions, 0, 10_000),
        Choices = Math.Clamp(stored.Choices, 0, 10)
    };
}
