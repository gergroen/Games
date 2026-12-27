using System.Text.Json;
using Microsoft.Playwright;

namespace Games.E2ETests;

/// <summary>Starts the published site and the browsers for all tests.</summary>
[TestClass]
public static class TestRun
{
    public static IPlaywright Playwright { get; private set; } = null!;
    public static TestSite Site { get; private set; } = null!;
    public static IBrowser Browser { get; private set; } = null!;

    /// <summary>The engine of Safari; null when it is not installed on this computer.</summary>
    public static IBrowser? WebKit { get; private set; }

    /// <summary>True on the build server, where everything has to be there.</summary>
    public static bool IsBuildServer => Environment.GetEnvironmentVariable("CI") == "true";

    [AssemblyInitialize]
    public static async Task Start(TestContext _)
    {
        Site = await TestSite.StartAsync(TestSite.PublishedFiles);
        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Assertions.SetDefaultExpectTimeout(30_000); // instead of 5 seconds, which a busy build server sometimes needs to load a page

        // Use the browser that is already there; otherwise the one from "playwright.ps1 install"
        const string chrome = "/usr/bin/google-chrome";
        Browser = await Playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = File.Exists(chrome) ? chrome : null,
            Channel = OperatingSystem.IsWindows() ? "msedge" : null
        });
        if (IsBuildServer || File.Exists(Playwright.Webkit.ExecutablePath)) WebKit = await Playwright.Webkit.LaunchAsync();
    }

    [AssemblyCleanup]
    public static async Task Stop()
    {
        if (WebKit is not null) await WebKit.CloseAsync();
        if (Browser is not null) await Browser.CloseAsync();
        Playwright?.Dispose();
        if (Site is not null) await Site.DisposeAsync();
    }
}

/// <summary>Gives every test its own browser context and fails the test on script errors.</summary>
public abstract class BaseE2ETest
{
    private readonly List<string> _errors = [];

    public TestContext TestContext { get; set; } = null!;

    protected static string BaseUrl => TestRun.Site.Url;
    protected IBrowserContext Context { get; private set; } = null!;
    protected IPage Page { get; private set; } = null!;

    protected virtual IBrowser Browser => TestRun.Browser;
    protected virtual BrowserNewContextOptions ContextOptions => new() { ViewportSize = new() { Width = 1280, Height = 720 } };

    [TestInitialize]
    public async Task OpenPage()
    {
        Context = await Browser.NewContextAsync(ContextOptions);
        if (TestRun.IsBuildServer) await Context.Tracing.StartAsync(new() { Title = TestContext.TestDisplayName, Screenshots = true, Snapshots = true });
        Page = await Context.NewPageAsync();
        Page.SetDefaultTimeout(45_000); // a cold start of WebAssembly on a busy build server takes a while
        Page.PageError += (_, error) => _errors.Add(error);
    }

    [TestCleanup]
    public async Task ClosePage()
    {
        if (Context is null) return; // skipped
        var errors = string.Join("\n", _errors);
        if (TestRun.IsBuildServer)
        {
            bool isPassed = TestContext.CurrentTestOutcome == UnitTestOutcome.Passed && errors == "";
            var name = string.Join("_", $"{GetType().Name}.{TestContext.TestDisplayName}".Split(Path.GetInvalidFileNameChars()));
            await Context.Tracing.StopAsync(new() { Path = isPassed ? null : Path.Combine(AppContext.BaseDirectory, "traces", $"{name}.zip") });
        }
        await Context.CloseAsync();
        Assert.AreEqual("", errors, "The page reported script errors");
    }

    protected ILocator StartButton => Page.Locator(".panel button.primary");
    protected ILocator SettingsButton => Page.GetByRole(AriaRole.Button, new() { Name = "Settings" });

    /// <summary>Opens the game and waits until it can be started.</summary>
    protected async Task OpenGame(string path = "")
    {
        await Page.GotoAsync(BaseUrl + path);
        await WaitUntilLoaded();
    }

    protected async Task ReloadGame()
    {
        await Page.ReloadAsync();
        await WaitUntilLoaded();
    }

    private Task WaitUntilLoaded() => Assertions.Expect(StartButton).ToBeEnabledAsync(new() { Timeout = 45_000 });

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
        // Looks at every frame: some things, such as a missile that hits at once, are gone after a few
        bool isTrue = await Page.EvaluateAsync<bool>($$"""
            async () => {
                const end = performance.now() + {{timeoutSeconds * 1000}};
                while (performance.now() < end) {
                    const frame = {{GetFrame}};
                    if (frame !== null && ({{condition}})) return true;
                    await new Promise(requestAnimationFrame);
                }
                return false;
            }
            """);
        Assert.IsTrue(isTrue, $"Not true within {timeoutSeconds} seconds: {condition}");
    }

    /// <summary>
    /// Does something and waits for its effect in a "frame". It starts to look before the action, because on a busy
    /// build server a short effect, such as a missile, can be over by the time that the action returns.
    /// </summary>
    protected async Task ShouldCause(string condition, Func<Task> action)
    {
        var effect = WaitForFrame(condition);
        await action();
        await effect;
    }

    /// <summary>Starts a game as an experienced player, who easily wins the first wave.</summary>
    protected async Task StartAsVeteran()
    {
        await Page.AddInitScriptAsync("""localStorage.setItem('tanks.progress', '{"Xp":6000}')""");
        await StartGame();
    }

    /// <summary>
    /// Aims at the nearest enemy until the wave is won and an upgrade can be chosen; the mouse button has to be down already.
    /// The page aims by itself in every frame. From here it would be too late on a busy build server, and the tank would lose.
    /// </summary>
    protected async Task WinWave(bool withTouch = false)
    {
        var phase = await Page.EvaluateAsync<string>($$"""
            async withTouch => {
                const element = document.querySelector(withTouch ? '[data-stick=aim]' : '#tankCanvas');
                element.setPointerCapture = () => { }; // does not work for events that no finger has made
                const send = (type, x, y) => {
                    const r = element.getBoundingClientRect();
                    const reach = withTouch ? r.width / 2 : 200;
                    element.dispatchEvent(new PointerEvent(type, {
                        pointerId: withTouch ? 21 : 1, pointerType: withTouch ? 'touch' : 'mouse', buttons: 1, bubbles: true, cancelable: true,
                        clientX: r.x + r.width / 2 + x * reach, clientY: r.y + r.height / 2 + y * reach
                    }));
                };
                if (withTouch) send('pointerdown', 0, -1);

                const end = performance.now() + 120_000;
                while (performance.now() < end) {
                    const { phase, player, enemies } = {{GetFrame}};
                    if (phase !== 'Playing') return phase;
                    const [nearest] = enemies
                        .map(e => ({ x: e.x - player.x, y: e.y - player.y, distance: Math.hypot(e.x - player.x, e.y - player.y) }))
                        .sort((a, b) => a.distance - b.distance);
                    if (nearest) send('pointermove', nearest.x / nearest.distance, nearest.y / nearest.distance);
                    await new Promise(requestAnimationFrame);
                }
                return 'Playing for too long';
            }
            """, withTouch);
        Assert.AreEqual("Upgrading", phase, "The wave was not won");
        await Assertions.Expect(Page.Locator(".upgrade:enabled")).ToHaveCountAsync(3);
    }

    /// <summary>
    /// Presses a key and returns the text of the button that has the focus right after that, before the next frame.
    /// The browser itself handles Enter on a button at once, so the focus has to be on the right one by then.
    /// </summary>
    protected Task<string> FocusAfter(string key) => Page.EvaluateAsync<string>("""
        code => {
            for (const type of ['keydown', 'keyup']) document.activeElement.dispatchEvent(new KeyboardEvent(type, { code, bubbles: true, cancelable: true }));
            return document.activeElement.textContent;
        }
        """, key);

    /// <summary>Holds a joystick on the screen; x and y go from -1 to 1.</summary>
    protected Task HoldStick(string name, double x, double y, int pointerId) => Page.EvalOnSelectorAsync($"[data-stick={name}]", """
        (element, { x, y, pointerId }) => {
            // Real touches cannot be held with two fingers in Playwright, so this sends the pointer events itself
            element.setPointerCapture = () => { };
            const r = element.getBoundingClientRect();
            // The first event puts a finger on the stick; after that only a move has an effect
            for (const type of ['pointerdown', 'pointermove']) {
                element.dispatchEvent(new PointerEvent(type, {
                    pointerId, pointerType: 'touch', bubbles: true, cancelable: true,
                    clientX: r.x + r.width / 2 + x * r.width / 2, clientY: r.y + r.height / 2 + y * r.height / 2
                }));
            }
        }
        """, new { x, y, pointerId });

    /// <summary>Checks that an element is completely on the screen.</summary>
    protected async Task ShouldFit(string selector)
    {
        var box = (await Page.Locator(selector).BoundingBoxAsync())!;
        var (width, height) = (Page.ViewportSize!.Width, Page.ViewportSize.Height);
        Assert.IsTrue(box.X >= 0 && box.Y >= 0 && box.X + box.Width <= width && box.Y + box.Height <= height,
            $"{selector} does not fit on {width}x{height}: it is {box.Width}x{box.Height} at {box.X}, {box.Y}");
    }

    private const string GetFrame = "(await import(new URL('js/tanks/game.js', document.baseURI).href)).getLastFrame()";
}
