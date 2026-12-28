using System.Runtime.Versioning;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Games.Models.Tanks;
using Games.Services;

namespace Games.Pages;

/// <summary>
/// Shows the game and connects the JavaScript loop (wwwroot/js/tanks/game.js) to the simulation.
/// JavaScript calls <see cref="Frame"/> for every animation frame, through <see cref="FrameBridge"/>.
/// </summary>
[SupportedOSPlatform("browser")]
public partial class Tanks : ComponentBase, IAsyncDisposable
{
    /// <summary>Prevents that a shot fired at the last moment starts a new game or chooses an upgrade.</summary>
    private const int ButtonDelayMs = 500;

    [Inject] public IJSRuntime JS { get; set; } = default!;
    [Inject] public BattlefieldService Battlefield { get; set; } = default!;
    [Inject] public PlayerProgressStore ProgressStore { get; set; } = default!;

    private ElementReference _container;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Tanks>? _selfRef;
    private PlayerProgress _progress = new();
    private Hud _hud;
    private bool _isDisposed;
    private bool _canUseFullscreen;
    private bool _isSettingsOpen;
    private bool _isGarageOpen;
    private bool _isMapOpen;
    private bool _isStartingOver; // asks if the player is sure
    private bool _isNewBest;
    private long _gameOverAt;
    private long _offeredAt;

    /// <summary>What the HUD shows. The page is only rendered again when one of these values changes.</summary>
    private readonly record struct Hud(
        GamePhase Phase, int Hp, int MaxHp, int Level, int XpPercent, int Wave, int Enemies, int Score,
        int ShieldTime, int FirePowerTime, int SpeedBoostTime, int HideTime, int Drones, int DroneTime, int Missiles, int Airstrikes, string Boss, int BossPercent,
        string Banner, string BannerHint, bool CanRestart, bool CanChoose,
        bool IsCampaign, string Mission, string Objective, string Radio);

    private sealed record BrowserFeatures(bool Fullscreen);

    protected override void OnInitialized() => _hud = CreateHud();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            // The menus show tanks, which JavaScript draws
            if (_module is not null && _hud.Phase is GamePhase.Ready or GamePhase.GameOver) await Draw("drawTankPictures");
            if (_module is not null && _isMapOpen) await Draw("drawWorldMap");
            return;
        }

        _progress = await ProgressStore.LoadAsync();
        Battlefield.LoadProgress(_progress.Xp, _progress.BestWave, _progress.Campaign);
        Battlefield.SelectTank(_progress.Tank);
        Battlefield.SelectWorld(_progress.World);
        Battlefield.SelectMode(_progress.Mode);
        _hud = CreateHud();

        _selfRef = DotNetObjectReference.Create(this);
        var module = await JS.InvokeAsync<IJSObjectReference>("import", "./js/tanks/game.js");
        if (!_isDisposed)
        {
            FrameBridge.Game = this;
            var features = await module.InvokeAsync<BrowserFeatures>("init", _selfRef, _container, _progress.Settings, _progress.Muted);
            _canUseFullscreen = features.Fullscreen;
        }
        _module = module;
        if (_isDisposed) await CloseModule(module); // the player already went to another page
        else StateHasChanged();
    }

    // --- Called by JavaScript ---

    internal FrameState Frame(double dt, PlayerInput input)
    {
        Battlefield.Update(dt, input);
        var frame = Battlefield.TakeFrame();

        if (frame.Events.Any(e => e.Type is GameEventType.WaveCleared or GameEventType.GameOver or GameEventType.MissionComplete or GameEventType.MissionFailed)) SaveProgress();
        if (frame.Phase == GamePhase.Upgrading && _offeredAt == 0) _offeredAt = Environment.TickCount64;
        RefreshHud();
        return frame;
    }

    [JSInvokable]
    public MapState GetMap() => new(
        Battlefield.MapId, Battlefield.Map.Size, Battlefield.Map.World, Battlefield.Map.Obstacles, Battlefield.Map.Ground, Battlefield.Map.Regions,
        [.. Battlefield.Campaign?.World.Roads.Select(r => r.Points) ?? []],
        [.. Battlefield.Campaign?.World.Places.Select(p => new PlaceView(p.Name, p.Center.X, p.Center.Y)) ?? []]);

    [JSInvokable]
    public void Pause()
    {
        if (Battlefield.Phase != GamePhase.Playing) return;
        Battlefield.Pause();
        SaveProgress();
        RefreshHud();
    }

    [JSInvokable]
    public void TogglePause()
    {
        if (Battlefield.Phase == GamePhase.Playing) Pause();
        else if (_isSettingsOpen || _isGarageOpen || Battlefield.Phase == GamePhase.Paused) StartOrResume();
    }

    [JSInvokable]
    public void StartOrResume()
    {
        if (_isSettingsOpen)
        {
            CloseSettings();
        }
        else if (_isGarageOpen)
        {
            ToggleGarage();
        }
        else if (Battlefield.Phase == GamePhase.Paused)
        {
            _isMapOpen = false;
            Battlefield.Resume();
            FocusGame();
        }
        else if (Battlefield.Phase == GamePhase.Ready || CanRestart)
        {
            StartNewGame();
        }
    }

    [JSInvokable]
    public void ToggleMute()
    {
        _progress = _progress with { Muted = !_progress.Muted };
        ApplySettings();
        StateHasChanged();
    }

    /// <summary>Opens or closes the map of the campaign. On the start screen the same key changes the mode.</summary>
    [JSInvokable]
    public void ToggleMap()
    {
        if (_isSettingsOpen || _isGarageOpen) return;
        if (Battlefield.Phase == GamePhase.Ready)
        {
            SelectMode(Battlefield.Mode == GameMode.Campaign ? GameMode.Survival : GameMode.Campaign);
        }
        else if (_isMapOpen)
        {
            StartOrResume();
            return;
        }
        else if (Battlefield.Mode == GameMode.Campaign && Battlefield.Phase is GamePhase.Playing or GamePhase.Paused)
        {
            Pause();
            _isMapOpen = true;
        }
        StateHasChanged();
    }

    /// <summary>Opens or closes the choice of a tank. That is only possible between two games.</summary>
    [JSInvokable]
    public void ToggleGarage()
    {
        if (!_isGarageOpen && (_isSettingsOpen || !(Battlefield.Phase == GamePhase.Ready || CanRestart))) return;
        _isGarageOpen = !_isGarageOpen;
        StateHasChanged();
    }

    // --- Settings ---

    private void ApplySettings()
    {
        SaveProgress();
        _ = _module?.InvokeVoidAsync("applySettings", _progress.Settings, _progress.Muted);
    }

    private void ChangeSettings(GameSettings settings)
    {
        _progress = _progress with { Settings = settings };
        ApplySettings();
    }

    /// <summary>Someone who changes a volume wants to hear it, so this also turns the sound on.</summary>
    private void ChangeVolume(string sound, GameSettings settings)
    {
        _progress = _progress with { Muted = false };
        ChangeSettings(settings);
        _ = _module?.InvokeVoidAsync("previewSound", sound);
    }

    private void OpenSettings() => _isSettingsOpen = true;

    private void CloseSettings()
    {
        _isSettingsOpen = false;
        _ = _module?.InvokeVoidAsync("previewSound", (string?)null);
        StateHasChanged();
    }

    // --- Buttons ---

    private void StartNewGame()
    {
        SaveProgress(); // a restart from the pause menu also counts
        _isNewBest = false;
        _gameOverAt = 0;
        Battlefield.Start();
        FocusGame();
    }

    private void ChooseUpgrade(int index)
    {
        if (!CanChoose) return;
        Battlefield.ChooseUpgrade(index);
        _offeredAt = 0;
        if (Battlefield.Mode == GameMode.Campaign) SaveProgress(); // it is kept for the whole campaign
        if (Battlefield.Phase == GamePhase.Playing) FocusGame();
        else RefreshHud(); // after a boss there is a second choice
    }

    private void SelectMode(GameMode mode)
    {
        Battlefield.SelectMode(mode);
        _isStartingOver = false;
        _progress = _progress with { Mode = mode };
        SaveProgress();
        RefreshHud(); // the upgrades of the campaign can give more health
    }

    /// <summary>Goes back to the start screen.</summary>
    private void Quit()
    {
        SaveProgress();
        Battlefield.Quit();
        _isStartingOver = false;
        _gameOverAt = 0;
        _isNewBest = false;
        RefreshHud();
    }

    private void StartCampaignOver()
    {
        Battlefield.StartCampaignOver();
        _isStartingOver = false;
        SaveProgress();
        RefreshHud();
    }

    private void GiveUpMission()
    {
        Battlefield.GiveUpMission();
        StartOrResume();
    }

    private void TrackMission(PlaceId place) => Battlefield.Campaign?.Track(place);

    private void SelectWorld(World world)
    {
        Battlefield.SelectWorld(world);
        _progress = _progress with { World = world };
        SaveProgress();
    }

    private void SelectTank(TankKind tank)
    {
        Battlefield.SelectTank(tank);
        _progress = _progress with { Tank = Battlefield.StartTank.Kind };
        SaveProgress();
        RefreshHud(); // another tank has another health
    }

    private async Task Draw(string pictures)
    {
        try
        {
            await _module!.InvokeVoidAsync(pictures);
        }
        catch (JSException) when (_isDisposed)
        {
            // The page was left in the meantime.
        }
    }

    private async Task ToggleFullscreen()
    {
        if (_module is not null) await _module.InvokeVoidAsync("toggleFullscreen");
    }

    private void FocusGame()
    {
        RefreshHud();
        _ = _module?.InvokeVoidAsync("focusGame");
    }

    // --- State ---

    /// <summary>For example "Chapter 1 of 3 · 2 of 12 missions".</summary>
    private string CampaignStatus
    {
        get
        {
            var progress = Battlefield.CampaignProgress ?? new CampaignProgress(0);
            int chapter = Campaign.ChapterOf(progress);
            return chapter == 0
                ? $"The country is free · {progress.SideMissions} side missions"
                : $"Chapter {chapter} of {MissionPlan.Chapters} · {progress.Completed.Count} of {MissionPlan.Story.Count} missions";
        }
    }

    private bool HasCampaignProgress => Battlefield.CampaignProgress is { } progress && progress.Completed.Count + progress.Upgrades.Count + progress.Choices > 0;

    private bool CanRestart => Battlefield.Phase == GamePhase.GameOver
        && _gameOverAt > 0 && Environment.TickCount64 - _gameOverAt > ButtonDelayMs;

    private bool CanChoose => Battlefield.Phase == GamePhase.Upgrading
        && _offeredAt > 0 && Environment.TickCount64 - _offeredAt > ButtonDelayMs;

    /// <summary>The upgrades of this game, for example "Ricochet · Thicker armor ×2".</summary>
    private string OwnedUpgrades => string.Join(" · ", Upgrade.All
        .Select(u => (u.Name, Level: Battlefield.Player.UpgradeLevel(u.Type)))
        .Where(u => u.Level > 0)
        .Select(u => u.Level == 1 ? u.Name : $"{u.Name}\u00A0×{u.Level}"));

    private void SaveProgress()
    {
        if (Battlefield.Phase == GamePhase.GameOver && _gameOverAt == 0) _gameOverAt = Environment.TickCount64;
        _progress = _progress with { Xp = Battlefield.Player.Xp, Campaign = Battlefield.CampaignProgress };
        if (Battlefield.Mode == GameMode.Survival)
        {
            if (Battlefield.Score > _progress.HighScore) _isNewBest = true;
            _progress = _progress with
            {
                HighScore = Math.Max(_progress.HighScore, Battlefield.Score),
                BestWave = Math.Max(_progress.BestWave, Battlefield.Wave)
            };
        }
        _ = ProgressStore.SaveAsync(_progress);
    }

    private void RefreshHud()
    {
        var hud = CreateHud();
        if (hud == _hud) return;
        _hud = hud;
        StateHasChanged();
    }

    private Hud CreateHud()
    {
        var player = Battlefield.Player;
        int levelStart = PlayerProgression.XpForLevel(player.Level);
        int levelEnd = PlayerProgression.XpForLevel(player.Level + 1);
        var campaign = Battlefield.Campaign;
        var boss = campaign is null ? Battlefield.Enemies.Find(e => e.Type.IsBoss) : null;
        double? bossHealth = campaign is null ? (double?)boss?.Hp / boss?.MaxHp : campaign.Active?.BossHealth;
        return new Hud(
            Battlefield.Phase, player.Hp, player.MaxHp, player.Level,
            (player.Xp - levelStart) * 100 / (levelEnd - levelStart),
            Battlefield.Wave, Battlefield.Enemies.Count, Battlefield.Score,
            (int)Math.Ceiling(player.ShieldTime), (int)Math.Ceiling(player.FirePowerTime), (int)Math.Ceiling(player.SpeedBoostTime),
            (int)Math.Ceiling(player.HideTime),
            Battlefield.Drones.Count, (int)Math.Ceiling(Battlefield.Drones.FirstOrDefault()?.RemainingTime ?? 0), player.Missiles, player.Airstrikes,
            boss?.Behavior.ToString() ?? "", bossHealth is null ? 0 : Math.Max(1, (int)(100 * bossHealth)),
            Battlefield.Banner, Battlefield.BannerHint, CanRestart, CanChoose,
            campaign is not null, campaign?.Active?.Plan.Name ?? $"Next: {campaign?.Tracked.Plan.Name}",
            campaign?.Active?.Objective ?? campaign?.Tracked.Plan.Description ?? "", campaign?.Radio ?? "");
    }

    public async ValueTask DisposeAsync()
    {
        _isDisposed = true;
        Pause(); // leaving the page pauses the game, so it can be resumed later
        if (_module is not null) await CloseModule(_module);
        GC.SuppressFinalize(this);
    }

    private async Task CloseModule(IJSObjectReference module)
    {
        if (FrameBridge.Game == this) FrameBridge.Game = null;
        try
        {
            await module.InvokeVoidAsync("dispose");
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The page is already gone.
        }
        _selfRef?.Dispose();
    }
}
