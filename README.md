# Games

**Tank Battle**, a browser game made with Blazor WebAssembly. Survive wave after wave of enemy tanks, or free a whole country in the campaign.

▶️ **Play: https://gergroen.github.io/Games/**

## Controls

| | Drive | Aim | Fire | Missile | Airstrike |
|---|---|---|---|---|---|
| **Keyboard and mouse** | WASD or arrow keys | Mouse | Hold the mouse button or space bar | Right mouse button or `E` | `Q` |
| **Gamepad** | Left stick or D-pad | Right stick | Hold a trigger or A | Bumper | Y |
| **Touch** | Left stick | Right stick | Automatic while you aim | Rocket button | Jet button |

Choose an upgrade with a click, a tap, `1` to `3`, or the arrow keys or D-pad and then `Enter` or A.

`P` or `Esc` pauses, `M` switches the sound, `F` is fullscreen, `Enter` starts and `G` opens the choice of a tank. On a gamepad, Start pauses, Select is fullscreen and Y opens the choice of a tank.
In the campaign `N`, X on a gamepad, or a click or tap on the radar opens the map. In the menu the same button switches between survival and the campaign.

## The game

There are two modes: **survival**, with wave after wave, and the **campaign**, with missions in an open world. Your XP, level
and tanks count for both. Tanks, power-ups, upgrades and the ground work the same in both, too.

### Campaign

- The country is nine times as big as a survival map: grassland in the middle, snow in the north and desert in the south, with roads between twelve places and your base. Every campaign has a new map.
- Missions are yellow stars on the map. The arrow points to the one that you choose there. **Drive into the yellow ring** to start it; it also starts when a guard sees you.
- The story has three chapters with four missions each. The last one of a chapter comes when the other three are done. Headquarters tell you on the radio what is going on. After the story, side missions keep coming and get harder.

  | Mission | What to do |
  |---|---|
  | **Escort** | Trucks follow the road through ambushes. They wait when you are too far away. One truck has to arrive. |
  | **Bunker** | Its armor holds as long as its generators run, so destroy those first. |
  | **Rescue** | Break the gate of a prison camp, at night, and bring the freed tanks home. They follow you and fight along. |
  | **Outpost** | Capture it and hold it against a counterattack. |
  | **Sabotage** | Destroy three radar stations. After 75 seconds they raise the alarm and reinforcements keep coming. |
  | **Mega tank** | Twice as big as a boss. Break its tracks, then its turrets, then its core. |
- A mission gives XP and **an upgrade that you keep** for the rest of the campaign; the last one of a chapter gives two.
- There is no game over. When your tank is lost you return to the nearest outpost that you captured, or to the base, and you can try the mission again. Your tank is repaired and gets missiles there.
- Enemies patrol the roads. The campaign is saved in the browser after every mission. You can start over in the menu.

### Survival

- Every wave has more and stronger enemies. Between waves your tank is partly repaired.
- After every wave you **choose one of three upgrades**, such as a double barrel, shells that bounce off walls or thicker armor. They last until the end of the game.
- Every fifth wave has a **boss**. It flashes and sounds an alarm before each special attack. An orchestra plays during the fight, and war drums join in when the boss has lost half of its health. Beating it gives a full repair, all your missiles back and two upgrades. There are four, and when they come back they have learned an extra attack:
  - The **Commander** (wave 5) fires missiles that you can shoot down, fires shells in all directions and calls for help.
  - The **Bulldozer** (wave 10) charges at you and scatters mines. Step aside: hitting a wall stuns it.
  - The **Howitzer** (wave 15) bombards the red circles on the ground, also behind walls, and fires a spiral of shells.
  - The **Phantom** (wave 20) becomes invisible, but still leaves tracks. Missiles, drones and jets cannot find it then.
- The game has no end. From wave 21 on, the enemies have more health and do more damage in every wave. When you have all normal upgrades, you choose from four that you can take again and again: more damage, more health, more power-ups or a supply drop.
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
- **Anti-tank missiles** steer towards the enemy you aim at and also damage the tanks around it. You start with one, and a power-up gives three more. You can carry six.
- **The attack drone** circles around you for 15 seconds and shoots at enemies nearby. It gets better together with your tank:
  - With every level it fires faster, sees further and stays longer.
  - Upgrades of your gun also work for the drone, and two upgrades are only for drones: a bigger battery and missiles.
  - Rapid fire works for the drone, too. Pick up another drone while one is flying and you have two.
- **The airstrike** is kept until you call it. Three jets then fly over you in formation, towards the enemy you aim at. They attack everything in front of them with missiles and guns, also behind walls. You can keep two.
- There are seven **tanks**. You start with the Standard and get the others by playing; choose one before a game. If you played before, you have every tank that you already reached the level or the wave for.

  | Tank | Reach | Better | Worse |
  |---|---|---|---|
  | **Scout** | level 5 | 25% faster and smaller | 25% less health |
  | **Launcher** | wave 6 | two extra missiles, and one more every wave | 20% weaker gun |
  | **Bastion** | wave 11 | 30% more health, and it damages enemies that it drives into | 20% slower |
  | **Carrier** | level 15 | starts every wave with a drone | 40% weaker gun |
  | **Mortar** | wave 21 | its shells explode, also against walls and through armor | fires half as often |
  | **Ghost** | level 25 | enemies lose sight of it for a moment after a hit | 30% less health |
- Destroying tanks gives XP. A higher level means more health, more speed and faster fire. Your XP, best score and best wave are kept in the browser.
- The **settings** have separate volumes for music and effects, and switches for vibration and the shaking of the screen.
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
├── Pages/Tanks.razor             # The page: HUD, menus and settings
├── Pages/FrameBridge.cs          # What JavaScript calls for every frame
├── Services/
│   ├── BattlefieldService.cs     # The simulation: what both modes need, such as the player, upgrades and power-ups
│   ├── BattlefieldService.Waves.cs  # Survival: waves, bosses and score
│   ├── BattlefieldService.Campaign.cs  # The campaign on the battlefield: guards, allies and coming back after a defeat
│   ├── BattlefieldService.Combat.cs  # Shots, missiles, mines, explosions and damage
│   ├── BattlefieldService.Airstrike.cs  # The jets of an airstrike
│   ├── Campaign.cs               # Which missions there are now, the radio and the patrols
│   ├── CampaignWorld.cs          # The map of the campaign: regions, places and roads
│   ├── Missions/                 # The rules of every kind of mission
│   ├── Waves.cs                  # Which enemies a wave has
│   ├── EnemyAi.cs                # How enemies drive, aim and fire
│   ├── BossAi.cs                 # The special attacks of the bosses
│   ├── DroneAi.cs                # The attack drone
│   ├── AllyAi.cs                 # The freed tanks, which find their way with PathFinder.cs
│   ├── MapGenerator.cs           # Makes a new map out of farms, villages, oases, lakes and so on
│   ├── ObstacleMap.cs            # How tanks and shots move across a map: collisions, line of sight, sand and ice
│   ├── FrameWriter.cs            # Writes a frame as a row of numbers
│   ├── PlayerProgression.cs      # XP and levels
│   └── PlayerProgressStore.cs    # Saves progress and settings in local storage
├── Models/Tanks/                 # Tanks (TankType.cs: those of the player), kinds of enemies, upgrades, shots, the story of the campaign, input and the state of a frame
└── wwwroot/
    ├── js/tanks/                 # game.js (loop), bridge.js (reads the frames of .NET), input.js,
    │                             #   device.js (screen lock, storage, vibration), renderer.js and what it draws:
    │                             #   shapes.js (tanks), strongholds.js (what only the campaign has), scenery.js and props.js
    │                             #   (the map), worlds.js (colours and regions), canvas.js (small helpers)
    │                             # audio.js (plays everything), sounds.js (every sound), music.js (the fight against a boss)
    │                             #   and engine.js (your own tank)
    ├── audio/                    # The recordings, see "Sound"
    ├── index.html                # Also has the loading screen, with css/splash.css and js/splash.js
    ├── js/pwa.js                 # Registers the service worker and offers updates
    └── service-worker.published.js
Games.Tests/                      # Unit tests
Games.E2ETests/                   # Browser tests, see its README
```

For every animation frame `game.js` reads the input, lets .NET simulate a moment and draws the result.
The simulation does not know about the screen, which makes it easy to test.

The state of a frame goes to JavaScript as a row of numbers in shared memory, because JSON took most of the time.
`FrameWriter.cs` and `bridge.js` must use the same order. In menus and pauses the loop runs slower to save the battery.

## Sound

Every sound in `wwwroot/audio` is an mp3 with the name of its game event, which `sounds.js` describes; a few events share a recording. To replace one, use
the same name, make all variants equally long and put 0.05 seconds of silence before, between and after them.

They are made from recordings that are free to use for anything ([CC0](https://creativecommons.org/publicdomain/zero/1.0/)). Thanks to:

- Music: [Determined Pursuit](https://opengameart.org/content/determined-pursuit-epic-orchestra-loop) by Emma_MA. The short signals, such as the one after a wave, are cut from it too.
- Tanks, artillery, missiles and engine: qubodup on Freesound ([1](https://freesound.org/people/qubodup/sounds/239135/), [2](https://freesound.org/people/qubodup/sounds/184275/), [3](https://freesound.org/people/qubodup/sounds/189344/), [4](https://freesound.org/people/qubodup/sounds/184274/), [5](https://freesound.org/people/qubodup/sounds/187676/)) and [Tank fire Mixed](https://freesound.org/people/GaryQ/sounds/127845/) by GaryQ
- Jets: [Jet Flyby](https://freesound.org/people/Roshambo40/sounds/721250/) by Roshambo40
- Bangs, metal and bells: [25 CC0 bang / firework SFX](https://opengameart.org/content/25-cc0-bang-firework-sfx) and [100 CC0 SFX](https://opengameart.org/content/100-cc0-sfx) by rubberduck

Only the radio, the alarm of a boss and of the radar stations, the whistle of falling shells and the hum of the Phantom are made by a computer.

## Deployment

[`pages.yml`](.github/workflows/pages.yml) builds and tests every pull request. A push to `master` also deploys to
GitHub Pages. This needs one repository setting: **Settings → Pages → Source → GitHub Actions**.

Players get a message when there is a new version. The service worker keeps one complete set of files per version, so
there is no version number to update by hand.
