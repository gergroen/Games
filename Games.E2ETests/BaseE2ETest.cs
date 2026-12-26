using System.Text.Json;
using Microsoft.Playwright;

namespace Games.E2ETests;

/// <summary>Starts the published site and one browser for all tests.</summary>
[TestClass]
public static class TestRun
{
    private static IPlaywright? _playwright;

    public static TestSite Site { get; private set; } = null!;
    public static IBrowser Browser { get; private set; } = null!;

    [AssemblyInitialize]
    public static async Task Start(TestContext _)
    {
        Site = await TestSite.StartAsync(TestSite.PublishedFiles);
        _playwright = await Playwright.CreateAsync();

        // Use the browser that is already there; otherwise the one from "playwright.ps1 install"
        const string chrome = "/usr/bin/google-chrome";
        Browser = await _playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = File.Exists(chrome) ? chrome : null,
            Channel = OperatingSystem.IsWindows() ? "msedge" : null
        });
    }

    [AssemblyCleanup]
    public static async Task Stop()
    {
        if (Browser is not null) await Browser.CloseAsync();
        _playwright?.Dispose();
        if (Site is not null) await Site.DisposeAsync();
    }
}

/// <summary>Gives every test its own browser context and fails the test on script errors.</summary>
public abstract class BaseE2ETest
{
    private readonly List<string> _errors = [];

    protected static string BaseUrl => TestRun.Site.Url;
    protected IBrowserContext Context { get; private set; } = null!;
    protected IPage Page { get; private set; } = null!;

    protected virtual BrowserNewContextOptions ContextOptions => new() { ViewportSize = new() { Width = 1280, Height = 720 } };

    [TestInitialize]
    public async Task OpenPage()
    {
        Context = await TestRun.Browser.NewContextAsync(ContextOptions);
        Page = await Context.NewPageAsync();
        Page.SetDefaultTimeout(45_000); // a cold start of WebAssembly on a busy build server takes a while
        Page.PageError += (_, error) => _errors.Add(error);
    }

    [TestCleanup]
    public async Task ClosePage()
    {
        await Context.CloseAsync();
        Assert.AreEqual("", string.Join("\n", _errors), "The page reported script errors");
    }

    protected ILocator StartButton => Page.Locator(".panel button.primary");

    /// <summary>Opens the game and waits until it can be started.</summary>
    protected async Task OpenGame(string path = "")
    {
        await Page.GotoAsync(BaseUrl + path);
        await Assertions.Expect(StartButton).ToBeEnabledAsync(new() { Timeout = 45_000 });
    }

    protected async Task StartGame()
    {
        await OpenGame();
        await StartButton.ClickAsync();
        await WaitForPhase("Playing");
    }

    /// <summary>The state of the last frame that was drawn.</summary>
    protected async Task<JsonElement> Frame() => (await Page.EvaluateAsync($"async () => {GetFrame}"))!.Value;

    protected async Task<double> PlayerValue(string name) => (await Frame()).GetProperty("player").GetProperty(name).GetDouble();

    protected Task WaitForPhase(string phase) => WaitForFrame($"frame.phase === '{phase}'");

    /// <summary>Waits until a JavaScript condition on the last "frame" is true.</summary>
    protected async Task WaitForFrame(string condition, int timeoutSeconds = 45)
    {
        // Not WaitForFunctionAsync: that accepts the promise of an async function as "true"
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (!await Page.EvaluateAsync<bool>($"async () => {{ const frame = {GetFrame}; return frame !== null && ({condition}); }}"))
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Not true within {timeoutSeconds} seconds: {condition}");
            await Page.WaitForTimeoutAsync(50);
        }
    }

    /// <summary>Starts a game as an experienced player, who easily wins the first wave.</summary>
    protected async Task StartAsVeteran()
    {
        await Page.AddInitScriptAsync("""localStorage.setItem('tanks.progress', '{"Xp":6000}')""");
        await StartGame();
    }

    /// <summary>Lets "aim" point at the nearest enemy until the wave is won and an upgrade can be chosen.</summary>
    protected async Task WinWave(Func<double, double, Task> aim)
    {
        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (true)
        {
            var frame = await Frame();
            if (frame.GetProperty("phase").GetString() == "Upgrading") break;
            if (DateTime.UtcNow > deadline) Assert.Fail("The wave was not won");

            var player = frame.GetProperty("player");
            var target = frame.GetProperty("enemies").EnumerateArray()
                .Select(e => (X: Difference(e, player, "x"), Y: Difference(e, player, "y")))
                .OrderBy(d => Math.Sqrt(d.X * d.X + d.Y * d.Y))
                .FirstOrDefault((X: 0, Y: -1));
            double distance = Math.Sqrt(target.X * target.X + target.Y * target.Y);
            await aim(target.X / distance, target.Y / distance);
            await Page.WaitForTimeoutAsync(50);
        }
        await Assertions.Expect(Page.Locator(".upgrade:enabled")).ToHaveCountAsync(3);

        static double Difference(JsonElement a, JsonElement b, string name) => a.GetProperty(name).GetDouble() - b.GetProperty(name).GetDouble();
    }

    private const string GetFrame = "(await import(new URL('js/tanks/game.js', document.baseURI).href)).getLastFrame()";
}
