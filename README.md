# Games

**Tank Battle**, a browser game made with Blazor WebAssembly. Survive wave after wave of enemy tanks.

▶️ **Play: https://gergroen.github.io/Games/**

## Controls

| | Drive | Aim | Fire | Missile | Airstrike |
|---|---|---|---|---|---|
| **Keyboard and mouse** | WASD or arrow keys | Mouse | Hold the mouse button or space bar | Right mouse button or `E` | `Q` |
| **Gamepad** | Left stick or D-pad | Right stick | Hold a trigger or A | Bumper | Y |
| **Touch** | Left stick | Right stick | Automatic while you aim | Rocket button | Jet button |

Choose an upgrade with a click, a tap, `1` to `3`, or the arrow keys or D-pad and then `Enter` or A.

`P` or `Esc` pauses, `M` switches the sound, `F` is fullscreen and `Enter` starts. On a gamepad, Start pauses and Select is fullscreen.

## The game

- Every wave has more and stronger enemies. Between waves your tank is partly repaired.
- After every wave you **choose one of three upgrades**, such as a double barrel, shells that bounce off walls or thicker armor. They last until the end of the game.
- Every fifth wave has a **boss**. It fires missiles that you can shoot down, fires shells in all directions and calls for help. It flashes and sounds an alarm before each of these attacks. A military march plays during the fight, which gets fiercer when the boss has lost half of its health. Beating it gives a full repair, all your missiles back and two upgrades.
- There are six kinds of normal enemies, each with its own colour and behaviour, and three special ones:
  - The **kamikaze** (from wave 3) drives straight at you and explodes. Shoot it near other enemies.
  - The **minelayer** (from wave 4) does not shoot but leaves mines. You can shoot those, too.
  - The **heavy tank** (from wave 6) is only vulnerable from behind. It turns slowly, so drive around it. Missiles and airstrikes go through its armor.
- There are four **worlds**, and every game has a new map. Choose where you start; after every boss you go to the next one.
  - Grassland: farms with fields, a village, ponds, trees and hedges.
  - Desert: oases with palms, rocks and cactuses. Soft sand slows every tank down.
  - Snow: tanks slide, most of all on the frozen lakes. There are igloos, blocks of ice and holes with drifting ice floes.
  - Night: you only see what is lit, such as the houses of the villages. Your headlight follows your barrel.
- Buildings, trees, rocks and walls stop shots, so use them as cover. Water only stops tanks: you can shoot across it.
- Power-ups: repair, shield, rapid fire, speed, missiles, an attack drone and an airstrike.
- **Anti-tank missiles** steer towards the enemy you aim at and also damage the tanks around it. You start with one, and a power-up gives three more, up to six.
- **The attack drone** circles around you for 15 seconds and shoots at enemies nearby.
- **The airstrike** is kept until you call it. Three jets then fly over you in formation, towards the enemy you aim at. They attack everything in front of them with missiles and guns, also behind walls. You can keep two.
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
│   ├── BattlefieldService.cs     # The simulation: player, waves, upgrades, power-ups, score
│   ├── BattlefieldService.Combat.cs  # Shots, missiles, mines, explosions and damage
│   ├── BattlefieldService.Airstrike.cs  # The jets of an airstrike
│   ├── Waves.cs                  # Which enemies a wave has
│   ├── EnemyAi.cs                # How enemies drive, aim and fire
│   ├── BossAi.cs                 # The special attacks of a boss
│   ├── DroneAi.cs                # The attack drone
│   ├── MapGenerator.cs           # Makes a new map out of farms, villages, oases, lakes and so on
│   ├── ObstacleMap.cs            # How tanks and shots move across a map: collisions, line of sight, sand and ice
│   ├── PlayerProgression.cs      # XP and levels
│   └── PlayerProgressStore.cs    # Saves progress in local storage
├── Models/Tanks/                 # Tanks, kinds of enemies, upgrades, shots, input and the state of a frame
└── wwwroot/
    ├── js/tanks/                 # game.js (loop), input.js, renderer.js and what it draws:
    │                             #   shapes.js (tanks), scenery.js and props.js (the map), worlds.js (colours)
    │                             # audio.js (plays everything), sounds.js (every sound), music.js (the march against a boss)
    │                             #   and synth.js (the instruments; there are no audio files)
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
