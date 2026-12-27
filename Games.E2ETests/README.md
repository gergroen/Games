# E2E tests

Browser tests for Tank Battle with Microsoft Playwright and MSTest.

The tests run against the **published** game. `TestSite.cs` serves the `publish/wwwroot` folder the way GitHub Pages
does: in a subfolder, with `404.html` for unknown addresses. You do not have to start anything yourself:

```bash
dotnet publish Games -c Release -o publish
dotnet test Games.E2ETests
```

Publish again after changing the game, or use `./run-e2e-tests.sh`, which does both.

| File | Checks |
|---|---|
| `SmokeTests.cs` | Published files and deep links, without a browser |
| `TankBattleGameTests.cs` | Controls, pause, defeat, saved progress, window size, touch screen |
| `GarageTests.cs` | Choosing a tank, and the tanks that are still locked |
| `SettingsTests.cs` | Volumes, vibration and the settings that are remembered |
| `SoundTests.cs` | Every recording, and the music of a boss fight |
| `SplashScreenTests.cs` | The loading screen |
| `IPhoneTests.cs` | The most important things in WebKit, the engine of Safari, with the screen of an iPhone |
| `AccessibilityTests.cs` | Playing with only the keyboard, button names, focus, headings |
| `PWATests.cs` | Playing offline, and updates that reach returning players |

- Tests that need a browser have `[TestCategory("RequiresBrowser")]`. They use Google Chrome on Linux and Edge on
  Windows. Without those, install a browser with `pwsh Games.E2ETests/bin/Debug/net10.0/playwright.ps1 install chromium`.
- The iPhone tests are skipped when WebKit is not installed. They always run on GitHub. To run them on your own computer:
  `pwsh Games.E2ETests/bin/Debug/net10.0/playwright.ps1 install webkit`.
- When a test fails on GitHub, the run has an artifact `playwright-traces`. Open a file from it on
  [trace.playwright.dev](https://trace.playwright.dev) to see every step, with screenshots, the console and the network.
- `Frame()` and `WaitForFrame(...)` in `BaseE2ETest.cs` give access to the game state, because a canvas has no elements to check.
- A script error on the page fails the test.
