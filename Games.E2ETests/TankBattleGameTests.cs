using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

[TestClass]
[TestCategory("RequiresBrowser")]
public class TankBattleGameTests : BaseE2ETest
{
    [TestMethod]
    [DataRow("")]
    [DataRow("tanks")]
    public async Task Game_ShouldOpen_OnBothAddresses(string path)
    {
        await OpenGame(path);

        await Expect(Page.Locator("#tankCanvas")).ToBeVisibleAsync();
        await Expect(StartButton).ToHaveTextAsync("Start");
        Assert.AreEqual("Ready", (await Frame()).GetProperty("phase").GetString());
    }

    [TestMethod]
    [DataRow("KeyD", "x", 1)]
    [DataRow("ArrowLeft", "x", -1)]
    [DataRow("KeyS", "y", 1)]
    [DataRow("ArrowUp", "y", -1)]
    public async Task Keyboard_ShouldDriveTheTank(string key, string axis, int direction)
    {
        await StartGame();
        var start = await PlayerValue(axis);

        await Page.Keyboard.DownAsync(key);
        await WaitForFrame($"(frame.player.{axis} - {start:F0}) * {direction} > 40");
        await Page.Keyboard.UpAsync(key);
    }

    [TestMethod]
    public async Task Mouse_ShouldAim_AndKeepFiringWhileHeld()
    {
        await StartGame();

        await Page.Mouse.MoveAsync(1000, 360); // straight to the right of the tank
        await Page.Mouse.DownAsync();
        await WaitForFrame("Math.abs(frame.player.barrelAngle) < 0.05 && frame.shots.filter(s => s.team === 'Player').length >= 2");

        await Page.Mouse.UpAsync();
        await WaitForFrame("frame.shots.every(s => s.team !== 'Player')");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Missile_ShouldLaunch_WithKeyboardAndMouse(bool withMouse)
    {
        await StartGame();
        await Expect(Page.Locator("#hudMissiles")).ToContainTextAsync("Missiles 1");
        await WaitForFrame("frame.enemies.some(e => Math.hypot(e.x - frame.player.x, e.y - frame.player.y) < 700)");

        if (withMouse)
        {
            // Also while the other button keeps firing
            await Page.Mouse.MoveAsync(1000, 360);
            await Page.Mouse.DownAsync();
            await Page.Mouse.DownAsync(new() { Button = MouseButton.Right });
            await Page.Mouse.UpAsync(new() { Button = MouseButton.Right });
            await WaitForFrame("frame.shots.some(s => s.missile)");
            await WaitForFrame("frame.shots.some(s => s.team === 'Player' && !s.missile)");
            await Page.Mouse.UpAsync();
        }
        else
        {
            await Page.Keyboard.PressAsync("KeyE");
            await WaitForFrame("frame.shots.some(s => s.missile)");
        }

        await Expect(Page.Locator("#hudMissiles")).ToHaveCountAsync(0);
    }

    /// <summary>In a real game this needs a power-up, which appears at random; so only the controls are tested here.</summary>
    [TestMethod]
    public async Task Airstrike_ShouldBeCalled_WithKeyGamepadAndButton()
    {
        await StartGame();
        await Expect(Page.Locator("#hudAirstrikes")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".airstrike-button")).ToBeHiddenAsync();

        var calls = await Page.EvaluateAsync<bool[]>("""
            async () => {
                const { createInput } = await import(new URL('js/tanks/input.js', document.baseURI).href);
                const container = document.getElementById('tankGameContainer');
                const listeners = new AbortController();
                const input = createInput(container, container.querySelector('#tankCanvas'), listeners.signal, () => ({ x: 0, y: 0 }));
                const calls = [input.read().airstrike];

                window.dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyQ' }));
                calls.push(input.read().airstrike, input.read().airstrike);

                container.querySelector('.airstrike-button').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true }));
                calls.push(input.read().airstrike, input.read().airstrike);

                const buttons = Array.from({ length: 17 }, (_, i) => ({ pressed: i === 3 }));
                navigator.getGamepads = () => [{ connected: true, buttons, axes: [0, 0, 0, 0] }];
                calls.push(input.read().airstrike, input.read().airstrike);

                listeners.abort();
                return calls;
            }
            """);

        CollectionAssert.AreEqual(new[] { false, true, false, true, false, true, false }, calls, "Every press calls one airstrike");
    }

    [TestMethod]
    public async Task Upgrade_ShouldBeChosen_AfterAWave()
    {
        await StartAsVeteran();
        await Page.Mouse.MoveAsync(640, 200);
        await Page.Mouse.DownAsync();
        await WinWave((x, y) => Page.Mouse.MoveAsync((float)(640 + x * 200), (float)(360 + y * 200)));
        await Page.Mouse.UpAsync();

        await Expect(Page.Locator(".panel h1")).ToHaveTextAsync("Wave 1 cleared");
        var second = Page.Locator(".upgrade").Nth(1);
        string name = await second.Locator("b").InnerTextAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(second).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Digit2");

        await WaitForPhase("Playing");
        await Expect(Page.Locator("#hudWave")).ToContainTextAsync("Wave 2");
        await Page.Keyboard.PressAsync("KeyP");
        await Expect(Page.Locator(".owned")).ToHaveTextAsync(name);
    }

    [TestMethod]
    public async Task Scenery_ShouldBePainted_InEveryWorld()
    {
        await OpenGame();

        // A map only has some of these near the start, so paint all of them here
        string empty = await Page.EvaluateAsync<string>("""
            async () => {
              const load = name => import(new URL(`js/tanks/${name}.js`, document.baseURI).href);
              const [{ BOXES, ROUND, DECORATIONS, createRandom }, { WORLDS }] = [await load('props'), await load('worlds')];
              const empty = [];
              for (const [name, world] of Object.entries(WORLDS)) {
                const paint = (kind, draw) => {
                  const canvas = document.createElement('canvas');
                  canvas.width = canvas.height = 240;
                  const ctx = canvas.getContext('2d');
                  ctx.translate(120, 120);
                  draw(ctx);
                  if (!ctx.getImageData(0, 0, 240, 240).data.some(value => value > 0)) empty.push(`${kind} (${name})`);
                };
                for (const [kind, draw] of Object.entries(BOXES)) {
                  paint(kind, ctx => draw(ctx, 110, 60, world, createRandom(1)));
                  paint(kind, ctx => draw(ctx, 60, 110, world, createRandom(2)));
                }
                for (const [kind, draw] of Object.entries(ROUND)) {
                  paint(kind, ctx => draw(ctx, 20, world, createRandom(3)));
                  paint(kind, ctx => draw(ctx, 50, world, createRandom(4)));
                }
                const { common, rare } = DECORATIONS[world.tree];
                for (const draw of [...common, rare]) paint('decoration', ctx => draw(ctx, createRandom(5)));
              }
              return empty.join(', ');
            }
            """);

        Assert.AreEqual("", empty);
    }

    [TestMethod]
    public async Task World_ShouldChangeTheBattlefield_AndBeRemembered()
    {
        await OpenGame();
        var night = Page.GetByRole(AriaRole.Button, new() { Name = "Night" });
        double grass = await Brightness();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Snow" }).ClickAsync();
        await WaitForBrightness(b => b > grass + 60);
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(night).ToHaveAttributeAsync("aria-pressed", "true");
        await WaitForBrightness(b => b < grass - 25);

        await Page.ReloadAsync();
        await Expect(night).ToHaveAttributeAsync("aria-pressed", "true", new() { Timeout = 45_000 });
        await Expect(StartButton).ToBeEnabledAsync();
        await StartButton.ClickAsync();
        await WaitForPhase("Playing");
        await WaitForBrightness(b => b < grass - 25);
    }

    /// <summary>The average brightness of the left side of the battlefield, from 0 to 255.</summary>
    private Task<double> Brightness() => Page.EvaluateAsync<double>("""
        () => new Promise(resolve => requestAnimationFrame(() => {
            const canvas = document.getElementById('tankCanvas');
            const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width / 5, canvas.height);
            let sum = 0;
            for (let i = 0; i < data.length; i += 4) sum += (data[i] + data[i + 1] + data[i + 2]) / 3;
            resolve(sum / (data.length / 4));
        }))
        """);

    private async Task WaitForBrightness(Func<double, bool> condition)
    {
        double brightness = 0;
        for (int i = 0; i < 100; i++)
        {
            brightness = await Brightness();
            if (condition(brightness)) return;
            await Page.WaitForTimeoutAsync(50);
        }
        Assert.Fail($"The brightness stays {brightness:F0}");
    }

    [TestMethod]
    public async Task Pause_ShouldFreezeTheGame()
    {
        await StartGame();

        await Page.Keyboard.PressAsync("KeyP");
        await Expect(Page.Locator(".panel h1")).ToHaveTextAsync("Paused");
        var x = await PlayerValue("x");
        await Page.Keyboard.DownAsync("KeyD");
        await Page.WaitForTimeoutAsync(500);
        await Page.Keyboard.UpAsync("KeyD");
        Assert.AreEqual(x, await PlayerValue("x"));

        await Page.Keyboard.PressAsync("KeyP");
        await WaitForPhase("Playing");
        await Expect(Page.Locator(".panel")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Defeat_ShouldOfferANewGame_AndRememberTheResult()
    {
        await StartGame();

        await WaitForFrame("frame.phase === 'GameOver'", timeoutSeconds: 120); // nobody is driving
        await Expect(Page.Locator(".panel h1")).ToHaveTextAsync("Defeated");
        await Expect(Page.Locator("#hudHp")).ToHaveTextAsync("HP 0 / 100");
        Assert.Contains("\"BestWave\":1", await Page.EvaluateAsync<string>("localStorage.getItem('tanks.progress')"));

        await StartButton.ClickAsync();
        await WaitForPhase("Playing");
        await Expect(Page.Locator("#hudHp")).ToHaveTextAsync("HP 100 / 100");
    }

    [TestMethod]
    public async Task Progress_ShouldBeRestored()
    {
        await Page.AddInitScriptAsync("""localStorage.setItem('tanks.progress', '{"Xp":160,"HighScore":1234,"BestWave":5,"Muted":true}')""");
        await OpenGame();

        await Expect(Page.Locator("#hudLevel")).ToHaveTextAsync("Level 3");
        await Expect(Page.Locator(".best")).ToContainTextAsync("1234");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Sound on" })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Canvas_ShouldFollowTheWindowSize()
    {
        await StartGame();

        await Page.SetViewportSizeAsync(700, 500);

        await Page.WaitForFunctionAsync("() => { const c = document.getElementById('tankCanvas'); return c.clientWidth === 700 && c.width === 700 && c.height === 500; }");
    }

    [TestMethod]
    public async Task LeavingAndReturning_ShouldKeepASingleGameLoop()
    {
        await Page.AddInitScriptAsync("""
            const original = window.requestAnimationFrame;
            window.frameRequests = 0;
            window.requestAnimationFrame = callback => { window.frameRequests++; return original(callback); };
            """);
        await StartGame();

        for (int i = 0; i < 3; i++)
        {
            await Page.Keyboard.PressAsync("KeyP");
            await Page.GetByRole(AriaRole.Link, new() { Name = "About" }).ClickAsync();
            await Expect(Page.Locator("h1")).ToContainTextAsync("About");
            await Page.GetByRole(AriaRole.Link, new() { Name = "Back to the game" }).ClickAsync();
            await Expect(Page.Locator(".panel h1")).ToHaveTextAsync("Paused");
            await StartButton.ClickAsync();
            await WaitForPhase("Playing");
        }

        await Page.Keyboard.PressAsync("KeyP");
        await Page.GetByRole(AriaRole.Link, new() { Name = "About" }).ClickAsync();
        await Expect(Page.Locator("h1")).ToContainTextAsync("About");
        await Page.EvaluateAsync("window.frameRequests = 0");
        await Page.WaitForTimeoutAsync(500);
        Assert.AreEqual(0, await Page.EvaluateAsync<int>("window.frameRequests"), "The loop must stop when the game is closed");
    }
}

[TestClass]
[TestCategory("RequiresBrowser")]
public class TouchTests : BaseE2ETest
{
    protected override BrowserNewContextOptions ContextOptions => new()
    {
        ViewportSize = new() { Width = 390, Height = 844 },
        HasTouch = true,
        IsMobile = true,
        DeviceScaleFactor = 3
    };

    [TestMethod]
    public async Task Sticks_ShouldDrive_AndFireWhileAiming()
    {
        await StartGame();
        var x = await PlayerValue("x");

        await HoldStick("move", 1, 0, pointerId: 11);
        await HoldStick("aim", 0, -1, pointerId: 12);
        await WaitForFrame($"frame.player.x > {x:F0} + 40 && Math.abs(frame.player.barrelAngle + Math.PI / 2) < 0.1 && frame.shots.some(s => s.team === 'Player')");

        await Page.EvalOnSelectorAsync("[data-stick=move]", "e => e.dispatchEvent(new PointerEvent('pointerup', { pointerId: 11, bubbles: true }))");
        await Page.WaitForTimeoutAsync(100);
        var stopped = await PlayerValue("x");
        await Page.WaitForTimeoutAsync(300);
        Assert.AreEqual(stopped, await PlayerValue("x"), 3, "The tank must stop when the stick is released");
    }

    [TestMethod]
    public async Task MissileButton_ShouldWork_WhileDriving()
    {
        await StartGame();
        var button = Page.Locator(".missile-button");
        await Expect(button).ToBeVisibleAsync();
        await HoldStick("move", 0.5, 0, pointerId: 11);
        await WaitForFrame("frame.enemies.some(e => Math.hypot(e.x - frame.player.x, e.y - frame.player.y) < 700)");

        await button.DispatchEventAsync("pointerdown", new { pointerId = 12, pointerType = "touch", bubbles = true });

        await WaitForFrame("frame.shots.some(s => s.missile)");
        await Expect(button).ToBeHiddenAsync();
    }

    [TestMethod]
    [DataRow(390, 844)]
    [DataRow(740, 360)]
    public async Task StartPanel_ShouldFitOnAPhone(int width, int height)
    {
        await Page.AddInitScriptAsync("""localStorage.setItem('tanks.progress', '{"Xp":160,"HighScore":1234,"BestWave":5}')""");
        await Page.SetViewportSizeAsync(width, height);
        await OpenGame();

        var panel = (await Page.Locator(".panel").BoundingBoxAsync())!;
        Assert.IsTrue(panel.Y >= 0 && panel.Y + panel.Height <= height && panel.X >= 0 && panel.X + panel.Width <= width, $"{panel.Y} + {panel.Height}");
    }

    [TestMethod]
    public async Task UpgradeCards_ShouldFit_AndWorkWithATap()
    {
        await StartAsVeteran();
        await WinWave((x, y) => HoldStick("aim", x, y, pointerId: 21));

        foreach (var (width, height) in new[] { (390, 844), (740, 360) })
        {
            await Page.SetViewportSizeAsync(width, height);
            foreach (var card in await Page.Locator(".upgrade").AllAsync())
            {
                await card.ScrollIntoViewIfNeededAsync();
                var box = (await card.BoundingBoxAsync())!;
                Assert.IsTrue(box.X >= 0 && box.X + box.Width <= width && box.Y >= -1 && box.Y + box.Height <= height + 1, $"A card does not fit on {width}x{height}");
            }
        }

        await Page.Locator(".upgrade").Last.TapAsync();
        await WaitForPhase("Playing");
    }

    [TestMethod]
    [DataRow(390, 844)]
    [DataRow(740, 360)]
    [DataRow(320, 568)]
    public async Task WeaponButtons_ShouldNotCoverOtherControls(int width, int height)
    {
        await StartGame();
        await Page.SetViewportSizeAsync(width, height);
        await Page.EvalOnSelectorAsync(".airstrike-button", "e => e.hidden = false");

        string[] weapons = [".missile-button", ".airstrike-button"];
        foreach (var weapon in weapons)
        {
            var button = (await Page.Locator(weapon).BoundingBoxAsync())!;
            foreach (var other in new[] { "[data-stick=aim]", "[data-stick=move]", "#radarCanvas", ".hud-buttons", ".hud-player" }.Union(weapons.Where(w => w != weapon)))
            {
                var box = (await Page.Locator(other).BoundingBoxAsync())!;
                bool apart = button.X >= box.X + box.Width || box.X >= button.X + button.Width || button.Y >= box.Y + box.Height || box.Y >= button.Y + button.Height;
                Assert.IsTrue(apart, $"{weapon} covers {other}");
            }
            Assert.IsTrue(button.X >= 0 && button.X + button.Width <= width && button.Y + button.Height <= height);
        }
    }

    [TestMethod]
    public async Task Canvas_ShouldBeSharp_AndHudShouldFit()
    {
        await StartGame();

        Assert.AreEqual(780, await Page.EvalOnSelectorAsync<int>("#tankCanvas", "c => c.width"), "Twice the width; more costs too much battery");
        var hud = await Page.Locator(".hud").BoundingBoxAsync();
        var buttons = await Page.Locator(".hud-buttons").BoundingBoxAsync();
        var status = await Page.Locator(".hud-status").BoundingBoxAsync();
        Assert.IsLessThanOrEqualTo(390f, hud!.X + hud.Width);
        Assert.IsLessThanOrEqualTo(buttons!.X, status!.X + status.Width, "Score and buttons overlap");
    }

    // Real touches cannot be held with two fingers in Playwright, so send the pointer events ourselves
    private Task HoldStick(string name, double x, double y, int pointerId) => Page.EvalOnSelectorAsync($"[data-stick={name}]", """
        (element, { x, y, pointerId }) => {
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
}
