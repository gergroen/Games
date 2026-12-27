using Microsoft.Playwright;

namespace Games.E2ETests;

[TestClass]
public class SplashScreenTests : BaseE2ETest
{
    [TestMethod, Timeout(120_000)]
    public async Task SplashScreen_ShouldShowProgress_AndMakeWayForTheGame()
    {
        // Hold back one of the files, so the game cannot start yet
        var mayContinue = new TaskCompletionSource();
        await Page.RouteAsync("**/Games.*.wasm", async route =>
        {
            await mayContinue.Task;
            await route.ContinueAsync();
        });

        await Page.GotoAsync(BaseUrl, new() { WaitUntil = WaitUntilState.Commit });
        var splash = Page.Locator("#splash");
        await Assertions.Expect(splash).ToBeVisibleAsync();
        await Assertions.Expect(splash.Locator(".tip")).Not.ToBeEmptyAsync();
        await Assertions.Expect(StartButton).ToHaveCountAsync(0);

        // The belt fills up with the files that did arrive
        await Page.WaitForFunctionAsync("""
            () => {
                const [belt, filled] = document.querySelectorAll('#splash .ammo, #splash .ammo div');
                return filled.offsetWidth > belt.offsetWidth / 2 && filled.offsetWidth < belt.offsetWidth;
            }
            """);

        mayContinue.SetResult();
        await Assertions.Expect(splash).ToHaveCountAsync(0, new() { Timeout = 45_000 });
        await StartButton.ClickAsync();
        await WaitForPhase("Playing");
    }

    [TestMethod, Timeout(120_000)]
    public async Task SplashScreen_ShouldNotBlockTheMenu_WhileItFades()
    {
        // Looks from the start, because the fading is over within a second
        await Page.AddInitScriptAsync("""
            new MutationObserver((_, observer) => {
                const splash = document.querySelector('#splash.done');
                if (!splash) return;
                window.fadingPointerEvents = getComputedStyle(splash).pointerEvents;
                observer.disconnect();
            }).observe(document, { subtree: true, attributes: true, attributeFilter: ['class'] });
            """);

        await Page.GotoAsync(BaseUrl);

        var pointerEvents = await Page.WaitForFunctionAsync("window.fadingPointerEvents");
        Assert.AreEqual("none", await pointerEvents.JsonValueAsync<string>());
    }
}
