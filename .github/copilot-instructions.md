# Games repository instructions

Tank Battle, a browser game in Blazor WebAssembly (.NET 10) that is hosted on GitHub Pages.
See [README.md](../README.md) for the controls, the structure and the deployment.

## Commands

```bash
dotnet build Games.sln
dotnet run --project Games           # http://localhost:5080
dotnet test Games.Tests              # fast unit tests, run these after every change to the game rules
./run-e2e-tests.sh                   # publishes the game and tests it in a browser
dotnet format --verify-no-changes    # must pass before committing
```

## Where things belong

- Game rules go in `Games/Services/` and never depend on the screen. `BattlefieldService` takes a `Random`, so tests are repeatable.
- `Games/wwwroot/js/tanks/` only handles input, drawing and sound. It gets everything it draws from `FrameState`.
- `FrameState` goes to JavaScript as a row of numbers. When you change it, change `FrameWriter.cs` and `bridge.js` in the same order.
- Everything that a kind of mission does is in its class in `Games/Services/Missions/`. The story, with its texts, is `MissionPlan.Story`.
- `Tanks.razor` shows the HUD and the menus. It only renders when a value in the `Hud` record changes; do not call `StateHasChanged` for every frame.
- Styles for the game are in `wwwroot/css/tanks.css`.

## Things to watch

- Use relative addresses (`about`, not `/about`), because the site is published in a subfolder.
- Never change files after `dotnet publish`: the service worker checks their hashes and then refuses to install.
- Enemies must not fire from outside the screen. Keep `EnemyAi.EngagementRange` below half of `VIEW_SIZE` in `renderer.js`.
- A new kind of event needs a sound: an mp3 in `wwwroot/audio` and a line in `sounds.js`.
- The map of the campaign is large. Enemies that are far away sleep, `scenery.js` forgets pictures that are not needed, and a loop over all obstacles in every frame is too slow: use `ObstacleMap`.
- Roads and the places of missions must stay free and reachable on every map; `CampaignWorldTests` checks that for many seeds.
- Progress in local storage is written with the names of enums. A renamed or removed name makes old progress unreadable.
- In menus and pauses the loop runs slower to save the battery. Actions of the player must set `nextTime = 0`, so they work at once.
- Listeners, timers and loops must stop when the page is left. `game.js` uses one `AbortController` for this.
- Add a unit test for a change in the rules and an E2E test for a change that the player sees.
- Check a visible change on a wide screen and on a phone in portrait.
