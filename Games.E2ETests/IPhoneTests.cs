using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

/// <summary>
/// The most important things again in WebKit, the engine of Safari and of every other browser on an iPhone.
/// Skipped on a computer without WebKit; see the README for how to install it.
/// </summary>
[TestClass]
[TestCategory("RequiresBrowser")]
public class IPhoneTests : BaseE2ETest
{
    protected override IBrowser Browser
    {
        get
        {
            if (TestRun.WebKit is null) Assert.Inconclusive("WebKit is not installed");
            return TestRun.WebKit;
        }
    }

    protected override BrowserNewContextOptions ContextOptions => TestRun.Playwright.Devices["iPhone 15"];

    [TestMethod]
    public async Task Game_ShouldBePlayable()
    {
        await OpenGame();
        await StartButton.TapAsync();
        await WaitForPhase("Playing");
        var x = await PlayerValue("x");

        await HoldStick("move", 1, 0, pointerId: 11);
        await HoldStick("aim", 0, -1, pointerId: 12);

        await WaitForFrame($"frame.player.x > {x:F0} + 40 && Math.abs(frame.player.barrelAngle + Math.PI / 2) < 0.1 && frame.shots.some(s => s.team === 'Player')");
        await WaitForFrame("frame.enemies.length === 3 && frame.enemies.every(e => e.kind)");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Panels_ShouldFit(bool isLandscape)
    {
        if (isLandscape) await Page.SetViewportSizeAsync(734, 343);
        await OpenGame();

        await ShouldFit(".panel");
        await SettingsButton.TapAsync();
        await ShouldFit(".panel");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Done" }).TapAsync();
        await StartButton.TapAsync();
        await WaitForPhase("Playing");
        foreach (var part in new[] { ".hud", ".sticks", ".missile-button", "#radarCanvas" }) await ShouldFit(part);
    }

    [TestMethod]
    public async Task Settings_AndProgress_ShouldBeRemembered()
    {
        await OpenGame();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Desert" }).TapAsync();
        await SettingsButton.TapAsync();
        await Page.GetByLabel("Screen shake").TapAsync();
        await Page.GetByLabel("Music").FillAsync("30");

        await ReloadGame();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Desert" })).ToHaveAttributeAsync("aria-pressed", "true");
        await SettingsButton.TapAsync();
        await Expect(Page.GetByLabel("Screen shake")).Not.ToBeCheckedAsync();
        await Expect(Page.GetByLabel("Music")).ToHaveValueAsync("30");
    }
}
