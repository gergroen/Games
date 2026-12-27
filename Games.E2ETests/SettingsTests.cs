using System.Text.Json;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

[TestClass]
[TestCategory("RequiresBrowser")]
public class SettingsTests : BaseE2ETest
{
    private ILocator Title => Page.Locator(".panel h1");
    private ILocator Music => Page.GetByLabel("Music");
    private ILocator Effects => Page.GetByLabel("Effects");
    private ILocator Vibration => Page.GetByLabel("Vibration");
    private ILocator ScreenShake => Page.GetByLabel("Screen shake");

    [TestMethod]
    public async Task Settings_ShouldWork_WithTheKeyboard_AndBeRemembered()
    {
        await OpenGame();
        await SettingsButton.ClickAsync();
        await Expect(Title).ToHaveTextAsync("Settings");

        // The same keys choose a world in the menu, but here they must move the slider
        await Music.FocusAsync();
        for (int i = 0; i < 3; i++) await Page.Keyboard.PressAsync("ArrowLeft");
        await Effects.FocusAsync();
        for (int i = 0; i < 10; i++) await Page.Keyboard.PressAsync("ArrowDown");
        await Vibration.FocusAsync();
        await Page.Keyboard.PressAsync("Space");
        await ScreenShake.UncheckAsync();
        await WaitForVolumes(music: 0.24 * 0.49, effects: 0, engine: 0);

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Title).ToHaveTextAsync("Tank Battle");

        await ReloadGame();
        await SettingsButton.ClickAsync();
        await Expect(Music).ToHaveValueAsync("70");
        await Expect(Effects).ToHaveValueAsync("0");
        await Expect(Vibration).Not.ToBeCheckedAsync();
        await Expect(ScreenShake).Not.ToBeCheckedAsync();
    }

    [TestMethod]
    public async Task ChangedVolume_ShouldBeHeard_AndTurnTheSoundOn()
    {
        await Page.AddInitScriptAsync("""localStorage.setItem('tanks.progress', '{"Muted":true}')""");
        await OpenGame();
        await SettingsButton.ClickAsync();

        await Music.FillAsync("50");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Sound off" })).ToBeVisibleAsync();
        await WaitForMusic("calm");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();
        await WaitForMusic("silent");
    }

    [TestMethod]
    public async Task Settings_ShouldOpen_InAPause()
    {
        await StartGame();
        await Page.Keyboard.PressAsync("KeyP");
        await SettingsButton.ClickAsync();
        await Expect(Title).ToHaveTextAsync("Settings");

        await StartButton.ClickAsync(); // Done
        await Expect(Title).ToHaveTextAsync("Paused");
        await Page.Keyboard.PressAsync("KeyP");
        await WaitForPhase("Playing");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Vibration_ShouldOnlyHappen_WhenItIsOn(bool isOn)
    {
        var stored = JsonSerializer.Serialize(new { Settings = new { Vibration = isOn } });
        await Page.AddInitScriptAsync($$"""
            localStorage.setItem('tanks.progress', '{{stored}}');
            window.vibrations = 0;
            navigator.vibrate = () => ++window.vibrations > 0;
            """);
        await StartGame();

        await WaitForFrame("frame.player.hp < 90", timeoutSeconds: 90); // nobody is driving

        Assert.AreEqual(isOn, await Page.EvaluateAsync<int>("window.vibrations") > 0);
    }

    private async Task WaitForVolumes(double music, double effects, double engine)
    {
        double[] expected = [music, effects, engine];
        double[] volumes = [];
        for (int i = 0; i < 100; i++)
        {
            volumes = await Page.EvaluateAsync<double[]>($"async () => {{ const v = ({AudioState}).volumes; return v ? [v.music, v.effects, v.engine] : []; }}");
            if (volumes.Length == 3 && volumes.Zip(expected).All(v => Math.Abs(v.First - v.Second) < 0.002)) return;
            await Page.WaitForTimeoutAsync(50);
        }
        Assert.Fail($"The volumes stay {string.Join(", ", volumes)}");
    }

    private async Task WaitForMusic(string state)
    {
        for (int i = 0; i < 600; i++)
        {
            if (await Page.EvaluateAsync<string>($"async () => ({AudioState}).music") == state) return;
            await Page.WaitForTimeoutAsync(50);
        }
        Assert.Fail($"The music never becomes {state}");
    }

    private const string AudioState = "(await import(new URL('js/tanks/game.js', document.baseURI).href)).getAudioState()";
}
