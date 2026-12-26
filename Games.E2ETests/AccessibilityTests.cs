using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

[TestClass]
[TestCategory("RequiresBrowser")]
public class AccessibilityTests : BaseE2ETest
{
    [TestMethod]
    public async Task Game_ShouldBePlayable_WithOnlyTheKeyboard()
    {
        await OpenGame();

        await Page.Keyboard.PressAsync("Enter");
        await WaitForPhase("Playing");
        await Page.Keyboard.DownAsync("Space");
        await WaitForFrame("frame.shots.some(s => s.team === 'Player')");
        await Page.Keyboard.UpAsync("Space");

        await Page.Keyboard.PressAsync("Escape");
        await WaitForPhase("Paused");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Restart" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await WaitForPhase("Playing");
        await Expect(Page.Locator("#hudScore")).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task Buttons_ShouldHaveAName_AndAVisibleFocus()
    {
        await OpenGame();

        foreach (var name in new[] { "Pause", "Sound off", "Start" })
        {
            await Expect(Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })).ToBeVisibleAsync();
        }

        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("Tab");
        var outline = await Page.EvaluateAsync<string>("getComputedStyle(document.activeElement).outlineStyle + ' ' + document.activeElement.tagName");
        Assert.AreEqual("solid BUTTON", outline);
    }

    [TestMethod]
    public async Task EveryPage_ShouldHaveOneMainHeading()
    {
        await OpenGame();
        await Expect(Page.Locator("h1")).ToHaveCountAsync(1);

        foreach (var path in new[] { "about", "does-not-exist" })
        {
            await Page.GotoAsync(BaseUrl + path);
            await Expect(Page.Locator("h1")).ToHaveCountAsync(1, new() { Timeout = 45_000 });
        }
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Page not found");
    }
}
