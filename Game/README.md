# Unity development

Open `Game/` in Unity **6000.7.0f1**, load [Oploo.unity](Assets/Scenes/Oploo.unity) and press Play. The scene and meshes are checked in. Only run [survey generation](../Survey/README.md) when rebuilding the world, because it replaces the generated scene.

## Where to make changes

The runtime lives in [Assets/Oploo](Assets/Oploo). Several classes use partial declarations. Search for the method or type across folders before moving a responsibility.

| Area | Entry points |
| --- | --- |
| [Gameplay](Assets/Oploo/Gameplay) | `NightWatch` runs the simulation. `Gear` and `Gunplay` define weapons. `SaveData` stores local stats. |
| [Player](Assets/Oploo/Player) | `VillageWalk` handles movement. `NightWatchPlayer` connects the simulation to the HUD. `OplooBindings` maps input. |
| [UI](Assets/Oploo/UI) | `OplooMenus`, `PartyMenu`, `MenuNavigation` and `PlayerOptions` handle menus. `Hud`, `Prompts` and `SquadPanels` lay out the match HUD. `Guide` holds the tips for new players. `NightOverlay` draws the shapes and text, `Theme` holds every colour and `VillageMap` draws the map. |
| [Multiplayer](Assets/Oploo/Multiplayer) | `OplooParty` manages rooms. `PartyMatch` handles the match and scoreboard. `SquadSync` handles synchronization. `VersusMatch` adds the matches between players, with their rules in `Gameplay/Versus`, the classes in `Gameplay/Loadout`, and flashbangs and smoke in `Gameplay/Throwables`. |
| [Presentation](Assets/Oploo/Presentation) | `WatchView` connects animation, audio and effects. `SupplyView` draws interaction prompts. |
| [World](Assets/Oploo/World) | Village layout, lighting, weather, doors and landmarks. |
| [Audio](Assets/Oploo/Resources/Audio) | Recordings, effects and music. `python tools/make_music.py` and `python tools/make_sfx.py` rebuild the generated files; see `CREDITS.md` there for sources. |
| [Diagnostics](Assets/Oploo/Diagnostics) | Multiplayer tests, fuzzing, timing, audio and world checks. |
| [Editor](Assets/Oploo/Editor) | Scene generation, asset import and Windows builds. |

Known problems, missing checks and ideas are in [the open points](../docs/open-points.md).

Keep each Unity asset with its matching `.meta` file. Folder moves preserve scene references when the GUID stays the same.

## Match simulation

[NightWatch.cs](Assets/Oploo/Gameplay/NightWatch.cs) sets enemy health, squad totals and wave timing. Enemy health rises from 150 in round one to 950 in round nine, then grows by 10% per round. Round 20 has 60 enemies solo and 240 with four players. Only 24 can be active at once. More players increase the wave size, with a smaller increase per additional guest beyond four in later rounds.

[Gear.cs](Assets/Oploo/Gameplay/Gear.cs) holds the weapon catalogue, including magazine sizes, fire intervals, damage falloff and aim sensitivity. [Gunplay.cs](Assets/Oploo/Gameplay/Gunplay.cs) handles firing. [Rewards.cs](Assets/Oploo/Gameplay/Rewards.cs) covers health recovery and pickups. Check the [player guide](../Survival-guide.md) when changing prices, perks, controls or ammunition rules.

## Build the Windows player

Close the editor for this project. Run the following in PowerShell from the repository root. Adjust the editor location if necessary. Leave `OPLOO_BUILD_DIR` unset so every build updates the single player in `Build/Windows`.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force Build | Out-Null
$build = Start-Process $unity -Wait -PassThru -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath `"$PWD\Game`" -executeMethod OplooBuild.Build -logFile `"$PWD\Build\build.log`""
if ($build.ExitCode) { throw 'Check Build/build.log' }
```

## Run the checks

Use the same PowerShell session. Keep graphics enabled to capture screenshots. Running from the repository root puts them in `Build/Captures`.

```powershell
$player = "$PWD\Build\Windows\Call of Oploo Zombies.exe"
foreach ($test in 'Test','SurvivalTest') {
    $run = Start-Process $player -WorkingDirectory $PWD -Wait -PassThru -WindowStyle Hidden -ArgumentList "-batchmode -oploo$test -logFile `"$PWD\Build\$test.log`""
    if ($run.ExitCode) { throw "Check Build/$test.log" }
}
python tools/audit_cadence.py
```

Test runs are muted. The game still plays every sound, but at zero volume. Only `-oplooSurvivalTest -oplooAudioPass` stays audible, because it records and measures the mix.

| Check | What to verify |
| --- | --- |
| `-oplooTest` | `OPLOO smoke passed=True` covers movement, doors, map zones, mill stairs and lighting. Open [the preview](../Oploo-preview.html) locally to inspect landmarks. |
| `-oplooSurvivalTest` | Look for `Survival passed=True`, and `Guide passed=True` for the tips. Inspect `Nightfall.png`, `Singleplayer.png`, `MenuCompact.png`, `MenuWide.png`, `Keys.png`, `HudSettings.png`, `ColoursCompact.png`, `CustomCompact.png`, `EndlessReserve.png`, `EndlessAmmo.png`, `NoReloads.png`, `RoundStart.png`, `TipShoot.png`, `TipPower.png`, `TipJuggernog.png`, `TipCompact.png`, `LiveWater.png`, `Sparrows.png` (hell mussen), `Mussenvoer.png`, `Farmer.png` (the farmer and two pigs) and `Stats.png`. Look for `Sparrow flock` (squads), `Sparrow nest` (staying at the Watermolen) with `=True`, and `Sparrow flight`, `Farmer schedule` and `Mussenvoer spread` with `passed=True`. |
| [Cadence model](../tools/audit_cadence.py) | Compare automatic fire rates at 30, 45, 60 and 144 FPS. This is a separate model of the firing loop. |

For Grotestraat, compare `Grotestraat.png` and `GrotestraatFar.png` with their `Baked` counterparts. The smoke test lowers the LOD bias for `GrotestraatLowDetail.png` to show the distant fallback from the same camera. Check that the windows line up with the same building in `GrotestraatNorth.png` and `GrotestraatCompact.png` after the Survival shift. Inspect `GrotestraatSeam.png` for detached panels where buildings are omitted.

Compare `StreetDoor.png` with `StreetDoorBaked.png` and inspect the lintels and foundation at an angle in `StreetCorner.png`. Check the same northern entrance in `StreetDoorNorth.png` and `StreetDoorCompact.png`. A lintel needs wall support above both ends. Distant views should retain reflective glass and pale door surrounds.

The rooms behind the closed windows have no geometry. [OplooRoom.hlsl](Assets/Oploo/OplooRoom.hlsl) works out per pixel which wall or piece of furniture the view meets, and `StreetRoom` in [HouseWindows.cs](Assets/Oploo/World/HouseWindows.cs) gives every window its room. At Very low the rooms have no furniture. In `Grotestraat.png`, `CrossEast.png` and `HallCompact.png`, the rooms should shift with the view and stay inside their frames.

Check the church and the statue in `Church.png`, `ChurchTower.png`, `ChurchLawn.png`, `ChurchStatue.png`, `ChurchSide.png`, `ChurchSouth.png` and `Belfry.png`. No old spire, dark tower window or red door panel should show through.

`HouseFront.png`, `HouseCorner.png` and `HouseBack.png` show the starting house. [HouseFacade.cs](Assets/Oploo/World/HouseFacade.cs) builds its roof, eaves, brick bands, bay balustrade, garage and fence when the game starts, and removes the older baked parts listed in `replaced`.

The second floor is a ruin: [HouseUpstairs.cs](Assets/Oploo/World/HouseUpstairs.cs) builds it when the game starts, and [Upstairs.cs](Assets/Oploo/Gameplay/Upstairs.cs) holds its measurements, colliders and walking routes. Compare `HouseHole.png` (from the bend of the road), `HouseUpstairs.png`, `HouseDrop.png` and `HouseStair.png`. The smoke test walks up the stair, against the boards and out through the broken corner (`House climb ... passed=True`). The Survival test sends walkers, hell mussen and bots after a player up there and down again (`Upstairs ... passed=True`).

The `CrossEast`, `CrossWest` and `CrossRow` captures cover the adjoining residential street. Compare each with its `Baked` (original panels with roof corrections), `Far` (forced distant detail) and `Compact` (Survival layout) views. Check the upper windows against the roof edges and look for overlapping trim at shared walls. Review the `Street roof fit` and `Street facades` counts after survey changes. The convoy renderer reads the full village's Sill mesh during startup, so keep that mesh readable.

The graphics Survival test also saves `Pistol*.png` for the Classic at 4:3, 16:9 and 21:9. Inspect hip, aim, sprint, fire, partial and empty reloads, insertion and release. Look for `Pistol views passed=True` and the individual Classic sight, slide and magazine measurements in the log.

Check the DSR-50 in `reigerAim.png`, `ScopeCompact.png` and `ScopeWide.png`. The round lens should show the room through the centre with no rifle or hands across the reticle. `SightReflex*.png`, `SightScope*.png` and `SightZoom1.png` to `SightZoom3.png` show the attached sights while aiming, and `SightHip*.png` shows the 3x scope on the gun. The red dot has to stand in the middle of a clear window, and every `Sight` line in the log should report `passed=True`. In `PointsStack.png`, seven awards should produce five rows. Read from top to bottom and expect +30, +60, +100, +10 and +400. The Survival checks also exercise the board payout cap and the nuke pickup. Look for `Squad timing` with `passed=True` for guest smoothing and shot rewind.

Look for `Perk pricing through eight drinks=True` and `Swap input passed=True`. The first checks purchases and insufficient funds for perks five through eight. The second checks a continuous scroll burst and closely spaced key presses.

The bus check logs `Bus passed=True` at the end. In the `Bus ride` line, expect `impact=True` for the walker in front and `leapt=True` for the one beside the bus. `Bus lane` lists every collider within 10 cm of its road, so rerun it after moving wrecks, barriers or street furniture near the Grotestraat. The lane is fitted in [Shuttle.cs](Assets/Oploo/Gameplay/Shuttle.cs). Inspect `BusStop.png`, `BusInside.png`, `BusLeap.png`, `BusBoarding.png`, `BusRide.png`, `BusDriving.png`, `BusResting.png` and `BusWaiting.png`.

The title on the start page and the loading screen is `Resources/Title.png`, painted around the village sign by `python tools/make_logo.py`.

The defence check tests a clear shot across deep water, blocked walker access before pumping and open access afterwards. Compare `Pump.png` and `PumpRunning.png` for the crossing before and after the water is pumped away. `DeepWater.png` and `FloodDike.png` show where the water ends, and `StreamBank.png` and `StreamWading.png` the stream at the Watermolen. Look for `Stream level=True slow=True sunk=True open=True` in the log. [Wading.cs](Assets/Oploo/Gameplay/Wading.cs) holds the depth of that stream. Inspect the painted surfaces and powered bulbs in `KermisCarousel.png`, `KermisWhirl.png`, `KermisCars.png`, `KermisClaws.png` and `KermisStalls.png`. The kermis is built by [FairKit.cs](Assets/Oploo/World/FairKit.cs) and the `Kermis*.cs` files beside it. All its paint and lettering is one sheet, `Resources/Atlases/Kermis.png`, drawn by [tools/fair](../tools/fair/art.html). The scratched and dirty paint of the ride seats is a second sheet, `KermisWorn.png`, painted by [worn.py](../tools/fair/worn.py).

### Two-player LAN test

Start the player with `-batchmode -oplooSquadTest 0 2 -oplooSquadCapture` and its own `-logFile`. When the host log prints **Host room ready**, start a second instance with `-batchmode -oplooSquadTest 1 2 -oplooSquadCapture` and a different log file. The guest joins the room named `Test0` from the room list.

Both logs should report `Squad test` with `passed=True`. Each run takes about a minute. The guest reconnects twice, once in round one and once during the first round with hell mussen, so its log should have two `Rejoined` lines with `restored=True`. In both logs, `Sparrow sync` should report `passed=True`. That line covers the warning and the flock for two of those rounds; the second warning depends on the schedule sent by the host. This exercises LAN play on the local network. The online service needs a separate test.

Compare `PartnerIdle.png` and `PartnerAim.png` from the host. The same teammate should hold the muzzle down when idle and raise the sights to eye level when aiming. `Partner.png` shows their live pose.

Add `-oplooRideTest` to both commands to test the bus instead. The guest pays, gets in, shoots a zombie on board while the bus drives, drops the connection and returns during the ride. Both logs should report `Ride test` with `passed=True`. With `-oplooSquadCapture`, inspect `BusPartner.png` for the guest aboard. It takes about 40 seconds.

Add `-oplooGustTest` to both commands to test the Klap v/d molenwiek instead. The guest fires one gust at six zombies. Both logs should report `Gust test` with `passed=True`, which means that all six died and their bodies flew on that screen. The host's weapon box rolls at the same time: the guest's log should also report `Box roll on the guest` with `passed=True`. With `-oplooSquadCapture`, inspect `GustPartner.png` (host) and `GustGuest.png` (guest). It takes about 15 seconds.

Run the game with `-oplooGround` to measure the village and check the areas for matches between players (`Gameplay/Arenas`). It writes `GroundCells.txt` and `GroundHeights.txt` with the walls and heights, takes pictures of every area and its minimap (`Chart*.png`), and fails when an area has a gap, a place to come back that is cut off, or ground that is missing on the minimap. The log should end with `Match areas passed=True`.

To test host transfer, run three players with `-oplooSquadTest 0 3`, `-oplooSquadTest 1 3` and `-oplooSquadTest 2 3`, adding `-oplooTransferTest` on all three. Start seat 0 first. Check for `Transfer seat` and `passed=True` in each log. The host ends the match, adds a bot and leaves. The two guests should reconnect to each other with the bot still in the room.

Add `-oplooVersusTest` to both commands to test the matches between players instead. The room plays team deathmatch, free for all and gun game one after the other without reconnecting. In each, the guest shoots the host twice: once for a respawn and once to win. Both logs should report `Versus test finished` with `passed=True`. With `-oplooSquadCapture`, inspect the pictures that start with `Versus`: the room, countdown, death screen and scoreboard of the host, and the view and scoreboard of the guest. It takes about a minute and a half. The rules without a network are part of the survival test, which logs `Versus tables` with `passed=True`.

To test the bots, start one instance with `-batchmode -oplooSquadTest 0 1 -oplooBotTest -oplooSquadCapture`. No guest is needed. It adds, changes and removes bots in the room, and then plays every mode with three bots, three times as fast as normal. In Zombies the bots have to revive the host. The log should report `Bot test finished` with `passed=True`. Inspect the pictures that start with `Bots`. It takes about a minute and a half. The survival test also plays parts of matches with only bots and logs `Bots` with `passed=True`.

To test the online service from one PC, add `-oplooOnline` to both commands. Add `-oplooLateDrop` to the host to check that a guest can return before the host notices the drop. The host log should report `Return checks` with `passed=True`. With `-oplooSquadCapture`, inspect `Spectator.png` for the chat line and, for online runs, `RejoinRooms.png` for the rejoin button. Close other copies of the online test first, because the guest picks the public room named `Test0`.

## Package for distribution

Run `python package_windows.py` to create `Build/Call of Oploo Zombies.zip` from the Windows player. The packager includes the runtime, player notes, survival guide and font license. It checks the archive before replacing the previous ZIP. See [installer and update instructions](../tools/installer/README.md) for signing, release versions and upgrade tests.

## Performance checks

Add `-oplooCombatPerf` to the survival test to check boot contact over 64 poses and save `Resident*.png` in the capture folder. Compare the walk, face, turn, strike, hit and fall with the live vault views in `Hurdle.png`, `Breach.png` and `Infected.png`.

The same flag kills villagers in five ways, against a wall and with a grenade, and saves `Bodies*.png`. The `Bodies` lines report how many lie still and what came off, with `passed=True`. [Corpse.cs](Assets/Oploo/Presentation/Corpse.cs) moves the bodies and `GraphicsLevel.Bodies` sets how many stay.

The same flag runs two offscreen 1440p samples of 360 frames each after 60 warm-up frames. The garden sample animates 24 active villagers in fixed positions using the normal outfit mix, without pathfinding or damage. The stationary House sample starts on round 20 and includes the HUD, enemies and one simulation tick per frame. Neither sample includes screen presentation. Footsteps follow distance travelled, and the nearest active villager emits positional groans. Listen for changes in direction while turning between the two doors in House.

With `-oplooCombatPerf`, the five-round Survival script also renders every tick of its first wave at 1920 × 1080 offscreen. The `Wave 1080p` line reports the 99th percentile, longest frame and count above 16.67 ms. The timer includes the frame boundary and excludes PNG encoding. Check `WaveShot1.png` through `WaveShot3.png` for muzzle alignment and enemy visibility. Compare `HouseImpactBefore.png` with `HouseImpact.png` for the masonry hit. Smoke adds `HouseKerbDusk.png` and `GardenRain.png` for the weather pass.

The optional benchmark takes the player through House and the garden, along Grotestraat and past the community hall to the church. It uses an uncapped 2560 × 1440 offscreen camera in the Windows player. It excludes screen presentation, HUD, multiplayer and enemies. The default player limit is 144 FPS. Players can change this in Settings → Display.

```powershell
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -oplooBenchmark -logFile $pwd\benchmark.log"
Select-String 'OPLOO' benchmark.log
```

Each of three 90-second runs follows a five-second warmup. The test verifies render counts, scale, changed pixels and route accuracy. The 1% low is the reciprocal of the mean duration of the slowest 1% of frames. Add `-oplooQuick` for one ten-second accelerated route check. Use the full test when comparing performance.

Add `-oplooQuality 1` to `-oplooQuality 5` to any test to run it at that graphics level, from Very low to Ultra. Without it, tests use Ultra. [GraphicsLevel.cs](Assets/Oploo/World/GraphicsLevel.cs) sets what each level draws. Add `-oplooWithout light,mirrors` to leave effects out and find the one that causes a problem. The names are `light`, `mirrors`, `probes`, `fill`, `smooth` and `samples`. Tests in `-batchmode` do not show pictures in a window and missed a crash on High and Ultra, so also run `-oplooTest -screen-fullscreen 0 -screen-width 1280 -screen-height 720` before a release.

The game can follow bounced light with rays (URP's Surface Cache, in `PC_Renderer_Bounce`), but only on graphics cards that trace rays themselves. It is off on every level, because it crashes: see [the open points](../docs/open-points.md). Add `-oplooBounce 3` to try it, with 1 to 4 for coarse to fine. Without it, everything keeps the even light of the sky. `Bounced light leaves out` in the log counts the meshes that take no part, such as leaves and grass. It cannot read a mesh without triangles, so look for `Render Graph Execution error` after adding geometry. It also needs the default mesh buffer target to stay on Raw in the Graphics settings, and static batching to stay off. [Fill.cs](Assets/Oploo/World/Fill.cs) keeps a share of the even light where no other light comes, so rooms stay readable at night: check `Kitchen.png`, `KitchenDusk.png` and `Nave.png`. The light gathers over some frames, which is why `Capture` draws each picture several times. [Reflections.cs](Assets/Oploo/World/Reflections.cs) pictures the village and each room for whatever shines.

[Trees.cs](Assets/Oploo/World/Trees.cs) grows the lindens, oaks and birches, with leaves from `tools/make_trees.py`. [Roofs.cs](Assets/Oploo/World/Roofs.cs) adds eaves, gutters and chimneys to the survey houses and logs `Roof edges`. Check them in `GrotestraatFar.png`, `CrossRow.png`, `HouseVerge.png` and `VillageOuter.png`.

### Presented horde profile

Set `$env:OPLOO_TIMING='1'` for the Windows build above, then remove that environment variable. The build method temporarily enables Unity frame timing statistics and restores the original editor setting. Run this test in a visible window, with other players closed.

```powershell
& ".\Build\Windows\Call of Oploo Zombies.exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -oplooHorde -logFile "$PWD\Build\Horde.log"
```

The test starts a round-20 encounter in the garden, stages 24 active villagers and keeps player and enemy health replenished. It runs the simulation at 60 ticks per second with firing, attacks, navigation, reloads and the HUD. The normal display camera targets 144 FPS with VSync off. After three seconds of warmup, it samples 20 seconds. A passing run needs 24 enemies throughout, 1920 × 1080 camera renders, presentation timestamps, timing and drawing counters, an average of at least 60 FPS and a 99th percentile at or below 16.67 ms. Hidden windows can skip rendering. A hidden run with zero camera renders is invalid.

The log reports mean main thread and GPU times, mean draw calls and the peak Unity allocation sampled every 60 frames. These are separate from total frame duration, process working set and VRAM. Check `overBudget` and the slowest frame even when the run passes. Rebuild normally afterward to refresh the single player without the timing instrumentation.

## Project history

These documents record earlier decisions and test results. Their gameplay values and task lists describe the project at the time of writing.

- [Village design and playtests](../docs/history/Oploo-plan.md)
- [Realism plan and implementation notes](../docs/history/Oploo-realism-plan.md)
- [Shooting mechanics audit](../docs/history/Shooter-mechanics-audit.md)
