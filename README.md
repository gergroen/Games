# Games

**Tank Battle**, a browser game made with Blazor WebAssembly. Survive wave after wave of enemy tanks.

▶️ **Play: https://gergroen.github.io/Games/**

## Controls

| | Drive | Aim | Fire | Missile |
|---|---|---|---|---|
| **Keyboard and mouse** | WASD or arrow keys | Mouse | Hold the mouse button or space bar | Right mouse button or `E` |
| **Gamepad** | Left stick or D-pad | Right stick | Hold a trigger or A | Bumper |
| **Touch** | Left stick | Right stick | Automatic while you aim | Rocket button |

`P` or `Esc` pauses, `M` switches the sound, `F` is fullscreen and `Enter` starts. On a gamepad, Start pauses and Select is fullscreen.

## The game

- Every wave has more and stronger enemies. Between waves your tank is partly repaired.
- There are six kinds of enemies, each with its own colour and behaviour. The first waves introduce them one by one.
- Walls stop shots, so use them as cover.
- Power-ups: repair, shield, rapid fire, speed, missiles and an attack drone.
- **Anti-tank missiles** steer towards the enemy you aim at and also damage the tanks around it. You start with one, and a power-up gives three more, up to six.
- **The attack drone** circles around you for 15 seconds and shoots at enemies nearby.
- Destroying tanks gives XP. A higher level means more health, more speed and faster fire. Your XP, best score and best wave are kept in the browser.
- The game can be installed as an app and works without an internet connection after the first visit.

## Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet watch --project Games   # run with hot reload on http://localhost:5080
dotnet test Games.Tests        # unit tests for the game rules
./run-e2e-tests.sh             # publish the game and test it in a browser
dotnet format                  # required before committing
```

### Structure

```
Games/
├── Pages/Tanks.razor             # The page: HUD, menus and the bridge between JavaScript and .NET
├── Services/
│   ├── BattlefieldService.cs     # The simulation: waves, shots, collisions, power-ups, score
│   ├── EnemyAi.cs                # How enemies drive, aim and fire
│   ├── DroneAi.cs                # The attack drone
│   ├── ObstacleMap.cs            # Walls: generation, collisions and line of sight
│   ├── PlayerProgression.cs      # XP and levels
│   └── PlayerProgressStore.cs    # Saves progress in local storage
├── Models/Tanks/                 # Tanks, shots, input and the state of a frame
└── wwwroot/
    ├── js/tanks/                 # game.js (loop), input.js, renderer.js, audio.js
    ├── js/pwa.js                 # Registers the service worker and offers updates
    └── service-worker.published.js
Games.Tests/                      # Unit tests
Games.E2ETests/                   # Browser tests, see its README
```

For every animation frame `game.js` reads the input, calls `Tanks.Frame` in .NET and draws the returned state.
The simulation does not know about the screen, which makes it easy to test.

## Deployment

[`pages.yml`](.github/workflows/pages.yml) builds and tests every pull request. A push to `master` also deploys to
GitHub Pages. This needs one repository setting: **Settings → Pages → Source → GitHub Actions**.

Players get a message when there is a new version. The service worker keeps one complete set of files per version, so
there is no version number to update by hand.
