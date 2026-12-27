using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

/// <summary>The choice of a tank, and the tanks that a player gets along the way.</summary>
[TestClass]
[TestCategory("RequiresBrowser")]
public class GarageTests : BaseE2ETest
{
    private ILocator Title => Page.Locator(".panel h1");
    private ILocator GarageButton => Page.Locator(".garage-button");
    private ILocator Done => Page.GetByRole(AriaRole.Button, new() { Name = "Done" });
    private ILocator Tanks => Page.Locator(".garage .tank"); // the loading screen has a tank, too
    private ILocator Tank(string name) => Tanks.Filter(new() { Has = Page.Locator("b", new() { HasTextString = name }) });

    private Task LoadProgress(int xp, int bestWave, string tank = "Standard") => Page.AddInitScriptAsync(
        $$"""localStorage.getItem('tanks.progress') ?? localStorage.setItem('tanks.progress', '{"Xp":{{xp}},"BestWave":{{bestWave}},"Tank":"{{tank}}"}')""");

    [TestMethod]
    public async Task Tank_ShouldBeChosen_AndRemembered()
    {
        await LoadProgress(500, 6);
        await OpenGame();
        await Expect(GarageButton).ToHaveTextAsync("Standard");

        await GarageButton.ClickAsync();
        await Expect(Title).ToHaveTextAsync("Your tanks");
        await Expect(Tanks).ToHaveCountAsync(7);
        await Expect(Page.Locator(".tank:enabled b")).ToHaveTextAsync(["Standard", "Scout", "Launcher"]);
        await Expect(Page.Locator(".tank:disabled small")).ToHaveTextAsync(["Reach wave 11", "Reach level 15", "Reach wave 21", "Reach level 25"]);
        await Tank("Launcher").ClickAsync();
        await Expect(Tank("Launcher")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator(".tank[aria-pressed=true]")).ToHaveCountAsync(1);
        await Done.ClickAsync();
        await Expect(GarageButton).ToHaveTextAsync("Launcher");

        await ReloadGame();
        await Expect(GarageButton).ToHaveTextAsync("Launcher");
        await Expect(Page.Locator("#hudMissiles")).ToContainTextAsync("Missiles 3");
        await StartButton.ClickAsync();
        await WaitForFrame("frame.phase === 'Playing' && frame.player.kind === 'Launcher'");
    }

    [TestMethod]
    public async Task LockedTank_ShouldNotBeUsed_WhenItIsStored()
    {
        await LoadProgress(0, 0, "Ghost");
        await OpenGame();

        await Expect(GarageButton).ToHaveTextAsync("Standard");
    }

    [TestMethod]
    public async Task Garage_ShouldWork_WithTheKeyboard()
    {
        await LoadProgress(500, 6);
        await OpenGame();

        await Page.Keyboard.PressAsync("KeyG");
        await Expect(Title).ToHaveTextAsync("Your tanks");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tank("Scout")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Tank("Launcher")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Tank("Scout")).ToHaveAttributeAsync("aria-pressed", "true");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Title).ToHaveTextAsync("Tank Battle");

        await StartButton.ClickAsync();
        await WaitForFrame("frame.phase === 'Playing' && frame.player.kind === 'Scout' && frame.player.radius === 15");
        await Page.Keyboard.PressAsync("KeyG");
        await Page.Keyboard.PressAsync("KeyP");
        await Expect(Title).ToHaveTextAsync("Paused");
    }

    [TestMethod]
    public async Task EveryTank_ShouldLookDifferent()
    {
        await LoadProgress(20_000, 30);
        await OpenGame();
        await GarageButton.ClickAsync();
        await Expect(Page.Locator(".tank:enabled")).ToHaveCountAsync(7);

        await Page.WaitForFunctionAsync("""
            () => {
                const pictures = [...document.querySelectorAll('.garage .tank canvas')].map(canvas => canvas.toDataURL());
                const empty = document.createElement('canvas');
                empty.width = empty.height = 112;
                return new Set([empty.toDataURL(), ...pictures]).size === 8;
            }
            """);
    }

    [TestMethod]
    [DataRow(1280, 720)]
    [DataRow(390, 844)]
    [DataRow(740, 360)]
    [DataRow(320, 568)]
    public async Task Garage_ShouldFit(int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        await LoadProgress(500, 6);
        await OpenGame();
        await GarageButton.ClickAsync();

        await Expect(Tanks).ToHaveCountAsync(7);
        foreach (var item in (await Tanks.AllAsync()).Append(Done))
        {
            await item.ScrollIntoViewIfNeededAsync();
            var box = (await item.BoundingBoxAsync())!;
            Assert.IsTrue(box.X >= 0 && box.X + box.Width <= width && box.Y >= -1 && box.Y + box.Height <= height + 1, $"Something does not fit on {width}x{height}");
        }
        string[] cutOff = await Page.EvaluateAsync<string[]>("[...document.querySelectorAll('.garage .tank, .garage .tank *')].filter(e => e.scrollWidth > e.clientWidth + 1 && e.clientWidth > 0).map(e => e.textContent)");
        Assert.AreEqual("", string.Join(", ", cutOff));
    }

    [TestMethod]
    public async Task NewTank_ShouldBeAnnounced_DuringTheBattle()
    {
        await LoadProgress(14_995, 21); // the first tank that is destroyed gives level 25
        await StartGame();
        await Page.Mouse.MoveAsync(640, 200);
        await Page.Mouse.DownAsync();
        var announced = Expect(Page.Locator(".banner")).ToContainTextAsync("New tank: Ghost", new() { Timeout = 120_000 });
        while (!announced.IsCompleted)
        {
            var phase = await AimAtNearestEnemy((x, y) => Page.Mouse.MoveAsync((float)(640 + x * 200), (float)(360 + y * 200)));
            // When the wave is won quickly, the message waits until an upgrade is chosen
            if (phase == "Upgrading") await Page.Keyboard.PressAsync("Digit1");
            await Page.WaitForTimeoutAsync(50);
        }

        await announced;
        await Page.Mouse.UpAsync();
    }
}
