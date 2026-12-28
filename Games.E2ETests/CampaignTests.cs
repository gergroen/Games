using System.Text.Json;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

/// <summary>What the campaign adds to the page. Its rules are tested without a browser.</summary>
public abstract class CampaignTestBase : BaseE2ETest
{
    protected ILocator Title => Page.Locator(".panel h1");
    protected ILocator Mission => Page.Locator("#hudMission");
    protected ILocator Status => Page.Locator("#campaignStatus");
    protected ILocator Missions => Page.Locator(".mission");
    protected ILocator Mode(string name) => Page.Locator(".mode").Filter(new() { HasTextString = name });
    protected ILocator Button(string name) => Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Lets the page start with this campaign, unless it has saved one itself.</summary>
    protected Task LoadCampaign(string campaign = "null") => Page.AddInitScriptAsync(
        $$"""localStorage.getItem('tanks.progress') ?? localStorage.setItem('tanks.progress', '{"Mode":"Campaign","Campaign":{{campaign}}}')""");

    /// <summary>The first mission with trucks starts beside the base, a short drive to the east.</summary>
    protected Task StartSupplyRun() => ShouldCause("frame.allies.length === 3 && frame.allies.every(a => a.kind === 'Truck')", () => Page.Keyboard.DownAsync("KeyD"));

    protected async Task<JsonElement> SavedCampaign()
    {
        var json = await Page.EvaluateAsync<string>("localStorage.getItem('tanks.progress')");
        return JsonDocument.Parse(json).RootElement.GetProperty("Campaign").Clone();
    }
}

[TestClass]
[TestCategory("RequiresBrowser")]
public class CampaignTests : CampaignTestBase
{
    [TestMethod]
    public async Task Mode_ShouldBeChosen_AndRemembered()
    {
        await OpenGame();
        await Expect(Mode("Survival")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator(".world")).ToHaveCountAsync(4);

        await Mode("Campaign").ClickAsync();
        await Expect(Mode("Campaign")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator(".world")).ToHaveCountAsync(0);
        await Expect(Status).ToContainTextAsync("0 of 12 missions");

        await ReloadGame();
        await Expect(Status).ToContainTextAsync("0 of 12 missions");
        await StartButton.ClickAsync();
        await WaitForFrame("frame.phase === 'Playing' && frame.player.x > 3000 && frame.enemies.every(e => e.x > 0 && e.x < 7500)");
        await Expect(Mission).ToHaveTextAsync("Next: First outpost");
        await Expect(Page.Locator(".radio")).ToContainTextAsync("headquarters");

        await Page.Keyboard.PressAsync("KeyP");
        await Button("Main menu").ClickAsync();
        await Mode("Survival").ClickAsync();
        await StartButton.ClickAsync();
        await WaitForFrame("frame.phase === 'Playing' && frame.markers.length === 0 && frame.player.x < 2500");
        await Expect(Page.Locator("#hudWave")).ToContainTextAsync("Wave 1");
    }

    [TestMethod]
    public async Task Mission_ShouldStartInItsRing_AndCanBeStopped()
    {
        await LoadCampaign();
        await StartGame();
        await WaitForFrame("""
            frame.darkness === 0 && frame.markers.some(m => m.kind === 'Base' && m.radius > 0)
            && frame.markers.filter(m => m.kind === 'Mission').length === 3 && frame.markers.filter(m => m.isTracked).length === 1
            """);

        await StartSupplyRun();
        await Page.Keyboard.UpAsync("KeyD");
        await Expect(Mission).ToHaveTextAsync("Supply run");
        await Expect(Page.Locator("#hudObjective")).ToContainTextAsync("trucks");
        await Expect(Page.Locator(".radio")).ToContainTextAsync("Eastbridge");
        await WaitForFrame("frame.markers.some(m => m.kind === 'Goal' && m.isTracked) && !frame.markers.some(m => m.kind === 'Mission')");

        await Page.Keyboard.PressAsync("KeyP");
        await Button("Stop this mission").ClickAsync();
        await Expect(Mission).ToHaveTextAsync("Next: First outpost");
        await WaitForFrame("frame.phase === 'Playing' && frame.markers.filter(m => m.kind === 'Mission').length === 3");
    }

    [TestMethod]
    public async Task Map_ShouldShowTheCountry_AndChooseAMission()
    {
        await LoadCampaign();
        await StartGame();
        await Page.Keyboard.PressAsync("KeyN");
        await Expect(Title).ToHaveTextAsync("Missions");
        await WaitForPhase("Paused");
        await Expect(Missions.Locator("b")).ToHaveTextAsync(["First outpost", "Supply run", "Iron door"]);

        // Snow in the north, grass in the middle and desert in the south
        var colors = await Page.EvaluateAsync<int[][]>("""
            () => {
                const canvas = document.getElementById('mapCanvas'), ctx = canvas.getContext('2d');
                return [0.05, 0.42, 0.95].map(y => {
                    const { data } = ctx.getImageData(0, canvas.height * y, canvas.width, 4), sum = [0, 0, 0];
                    data.forEach((value, i) => { if (i % 4 < 3) sum[i % 4] += value; });
                    return sum.map(value => Math.round(value / (data.length / 4)));
                });
            }
            """);
        var (snow, grass, desert) = (colors[0], colors[1], colors[2]);
        Assert.IsTrue(snow.Min() > 150 && grass[1] > grass[0] && grass[1] > grass[2] && desert[0] > desert[1] && desert[1] > desert[2] + 30, string.Join(" ", colors.Select(c => string.Join(",", c))));

        Assert.Contains("Supply run", await FocusAfter("ArrowDown"));
        Assert.Contains("Iron door", await FocusAfter("ArrowDown"));
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Missions.Last).ToHaveAttributeAsync("aria-pressed", "true");
        await Page.Keyboard.PressAsync("KeyN");
        await WaitForPhase("Playing");
        await Expect(Mission).ToHaveTextAsync("Next: Iron door");
        await WaitForFrame("frame.markers.some(m => m.isTracked && m.x > 4000 && m.y > 3900)"); // Stonehill is in the south-east
    }

    [TestMethod]
    public async Task Reward_ShouldBeOffered_AndKept()
    {
        await LoadCampaign("""{"Seed":7,"Completed":["Westfield","Eastbridge"],"Upgrades":["Armor"],"Choices":1}""");
        await OpenGame();
        await Expect(Status).ToContainTextAsync("2 of 12 missions");
        await Expect(StartButton).ToHaveTextAsync("Continue");
        await StartButton.ClickAsync();

        await Expect(Title).ToHaveTextAsync("Mission complete");
        await Page.Locator(".upgrade:enabled").First.ClickAsync();
        await WaitForPhase("Playing");

        var saved = await SavedCampaign();
        Assert.AreEqual(2, saved.GetProperty("Upgrades").GetArrayLength());
        Assert.AreEqual("Armor", saved.GetProperty("Upgrades")[0].GetString());
        Assert.AreEqual(0, saved.GetProperty("Choices").GetInt32());
        Assert.AreEqual(2, saved.GetProperty("Completed").GetArrayLength());

        // The captured outpost is a place to go back to, and one mission of this chapter is left
        await WaitForFrame("frame.markers.filter(m => m.kind === 'Outpost').length === 1 && frame.markers.filter(m => m.kind === 'Mission').length === 1");
    }

    [TestMethod]
    public async Task Campaign_ShouldStartOver_AfterAQuestion()
    {
        await LoadCampaign("""{"Seed":7,"Completed":["Westfield"]}""");
        await OpenGame();
        await Button("Start over").ClickAsync();
        await Button("No, keep it").ClickAsync();
        await Expect(Status).ToContainTextAsync("1 of 12 missions");

        await Button("Start over").ClickAsync();
        await Button("Yes, start over").ClickAsync();
        await Expect(Status).ToContainTextAsync("0 of 12 missions");
        await ReloadGame();
        await Expect(Status).ToContainTextAsync("0 of 12 missions");
    }
}

[TestClass]
[TestCategory("RequiresBrowser")]
public class CampaignTouchTests : CampaignTestBase
{
    protected override BrowserNewContextOptions ContextOptions => new()
    {
        ViewportSize = new() { Width = 390, Height = 844 },
        HasTouch = true,
        IsMobile = true,
        DeviceScaleFactor = 2
    };

    [TestMethod]
    [DataRow(390, 844)]
    [DataRow(393, 659)]
    [DataRow(740, 360)]
    public async Task Screen_ShouldFit_DuringAMission(int width, int height)
    {
        await LoadCampaign();
        await StartGame();
        await Page.SetViewportSizeAsync(width, height);
        await StartSupplyRun();
        await Page.Keyboard.UpAsync("KeyD");
        await Expect(Mission).ToHaveTextAsync("Supply run");
        await Expect(Page.Locator(".radio p")).ToBeVisibleAsync();
        await Page.EvalOnSelectorAllAsync(".weapon-button", "buttons => buttons.forEach(b => b.hidden = false)");

        string[] parts = [".hud-player", ".mission-status", ".radio p", ".map-button", ".hud-buttons", ".missile-button", ".airstrike-button", "[data-stick=aim]", "[data-stick=move]"];
        var boxes = await Page.EvaluateAsync<JsonElement>("""
            parts => parts.map(part => { const r = document.querySelector(part).getBoundingClientRect(); return [r.left, r.top, r.right, r.bottom]; })
            """, parts);
        double Side(int part, int side) => boxes[part][side].GetDouble();
        for (int i = 0; i < parts.Length; i++)
        {
            Assert.IsTrue(Side(i, 0) >= 0 && Side(i, 1) >= 0 && Side(i, 2) <= width && Side(i, 3) <= height, $"{parts[i]} does not fit");
            for (int j = 0; j < i; j++)
            {
                bool apart = Side(i, 0) >= Side(j, 2) || Side(j, 0) >= Side(i, 2) || Side(i, 1) >= Side(j, 3) || Side(j, 1) >= Side(i, 3);
                Assert.IsTrue(apart, $"{parts[i]} covers {parts[j]}");
            }
        }
    }

    /// <summary>The smallest is an iPhone on its side, with the bars of the browser.</summary>
    [TestMethod]
    [DataRow(393, 659)]
    [DataRow(734, 343)]
    public async Task Panels_ShouldFit(int width, int height)
    {
        await LoadCampaign("""{"Seed":7,"Completed":["Westfield"]}""");
        await Page.SetViewportSizeAsync(width, height);
        await OpenGame();
        await ShouldFit(".panel");
        await Button("Start over").TapAsync();
        await ShouldFit(".panel");
        await Mode("Survival").TapAsync();
        await ShouldFit(".panel");
        await Mode("Campaign").TapAsync();

        await StartButton.TapAsync();
        await WaitForPhase("Playing");
        await Button("Pause").TapAsync();
        await ShouldFit(".panel");
        await Button("Map").TapAsync();
        await Expect(Title).ToHaveTextAsync("Missions");
        await ShouldFit(".panel");
    }

    [TestMethod]
    public async Task Radar_ShouldOpenTheMap_WithATap()
    {
        await LoadCampaign();
        await StartGame();
        await Button("Map").TapAsync();
        await Expect(Title).ToHaveTextAsync("Missions");
        await Missions.Nth(1).TapAsync();
        await StartButton.TapAsync();
        await WaitForPhase("Playing");
        await Expect(Mission).ToHaveTextAsync("Next: Supply run");
    }
}
