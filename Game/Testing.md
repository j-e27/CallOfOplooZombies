# Windows player tests

[Build the player](README.md#build-the-windows-player) and [run the basic checks](README.md#run-the-checks) first. Use PowerShell from the repository root. Screenshots go into `Build/Captures`. Use a separate log for each player.

[Visual checks](#visual-checks) | [Multiplayer](#multiplayer) | [Performance](#performance-checks) | [Known issues](../docs/open-points.md)

## Visual checks

### Village and interiors

Inspect `WatermillRail.png` and `WatermillWheel.png` for the fence decorations. In the survival log, check for `Rear church corner escape=True` and `Church escape=True pockets=0`.

For Grotestraat, compare `Grotestraat.png` and `GrotestraatFar.png` with their `Baked` counterparts. The smoke test lowers the LOD bias for `GrotestraatLowDetail.png` to show the distant fallback from the same camera. Check that the windows line up with the same building in `GrotestraatNorth.png` and `GrotestraatCompact.png` after the Survival shift. Inspect `GrotestraatSeam.png` for detached panels where buildings are omitted.

Compare `StreetDoor.png` with `StreetDoorBaked.png` and inspect the lintels and foundation at an angle in `StreetCorner.png`. Check the same northern entrance in `StreetDoorNorth.png` and `StreetDoorCompact.png`. A lintel needs wall support above both ends. Distant views should retain reflective glass and pale door surrounds.

The rooms behind the closed windows have no geometry. [OplooRoom.hlsl](Assets/Oploo/OplooRoom.hlsl) works out per pixel which wall or piece of furniture the view meets, and `StreetRoom` in [HouseWindows.cs](Assets/Oploo/World/HouseWindows.cs) gives every window its room. At Very low the rooms have no furniture. In `Grotestraat.png`, `CrossEast.png` and `HallCompact.png`, the rooms should shift with the view and stay inside their frames.

Check the church and the statue in `Church.png`, `ChurchTower.png`, `ChurchLawn.png`, `ChurchStatue.png`, `ChurchSide.png`, `ChurchSouth.png` and `Belfry.png`. No old spire, dark tower window or red door panel should show through.

`HouseFront.png`, `HouseCorner.png` and `HouseBack.png` show the starting house. [HouseFacade.cs](Assets/Oploo/World/HouseFacade.cs) builds its roof, eaves, brick bands, bay balustrade, garage and fence when the game starts, and removes the older baked parts listed in `replaced`.

The second floor is a ruin: [HouseUpstairs.cs](Assets/Oploo/World/HouseUpstairs.cs) builds it when the game starts, and [Upstairs.cs](Assets/Oploo/Gameplay/Upstairs.cs) holds its measurements, colliders and walking routes. Compare `HouseHole.png` (from the bend of the road), `HouseUpstairs.png`, `HouseDrop.png` and `HouseStair.png`. The smoke test walks up the stair, against the boards and out through the broken corner (`House climb ... passed=True`). The Survival test sends walkers, hell mussen and bots after a player up there and down again (`Upstairs ... passed=True`).

The `CrossEast`, `CrossWest` and `CrossRow` captures cover the adjoining residential street. Compare each with its `Baked` (original panels with roof corrections), `Far` (forced distant detail) and `Compact` (Survival layout) views. Check the upper windows against the roof edges and look for overlapping trim at shared walls. Review the `Street roof fit` and `Street facades` counts after survey changes. The convoy renderer reads the full village's Sill mesh during startup, so keep that mesh readable.

The movement smoke test descends the house stairs at 30, 60 and 144 Hz. Look for `House descent` with `smooth=True` at each rate.

### Survival captures

Look for `Career XP=3050 passed=True`. Check the Profile, Weapons and Records pages in `Career1.png` to `Career3.png`. Verify `Ticket office passage=True` and inspect `TicketOffice.png`. Check `SharedKeys.png` for two red bindings assigned to the same input. Check that C and Mouse 4 are the default melee inputs after a key reset. Inspect `QualityAdvice.png` for the sample 32 FPS recommendation and both buttons. To check a live recommendation, cap the game at 30 FPS on Medium, play for at least 10 focused seconds and finish the game. Apply Low, restart and verify the preset persisted. Restore the original limit and preset afterwards.

Inspect `Nightfall.png`, `Singleplayer.png`, `MenuCompact.png`, `MenuWide.png`, `Keys.png`, `HudSettings.png`, `ColoursCompact.png`, `CustomCompact.png`, `EndlessReserve.png`, `EndlessAmmo.png`, `NoReloads.png`, `RoundStart.png`, `TipShoot.png`, `TipPower.png`, `TipJuggernog.png`, `TipCompact.png`, `LiveWater.png`, `Sparrows.png` (hell mussen), `Mussenvoer.png`, `Farmer.png` (the farmer and two pigs) and `Stats.png`. Look for `Sparrow flock` (squads), `Sparrow nest` (staying at the Watermolen) with `=True`, and `Sparrow flight`, `Farmer schedule` and `Mussenvoer spread` with `passed=True`.

### Weapons and gameplay

In the survival log, check for `Shot effects` with `passed=True` for `op12` (M1911), `reiger` (DSR-50) and `schar` (SCAR-H). Each test fires once and redraws the same state across multiple frames. The flash should expire, one case should eject and neither shot nor reload audio should retrigger.

The graphics Survival test also saves `Pistol*.png` for the Classic at 4:3, 16:9 and 21:9. Inspect hip, aim, sprint, fire, partial and empty reloads, insertion and release. Look for `Pistol views passed=True` and the individual Classic sight, slide and magazine measurements in the log.

Check the DSR-50 in `reigerAim.png`, `ScopeCompact.png` and `ScopeWide.png`. The round lens should show the room through the centre with no rifle or hands across the reticle. `SightReflex*.png`, `SightScope*.png` and `SightZoom1.png` to `SightZoom3.png` show the attached sights while aiming, and `SightHip*.png` shows the 3x scope on the gun. The red dot has to stand in the middle of a clear window, and every `Sight` line in the log should report `passed=True`. In `PointsStack.png`, seven awards should produce five rows. Read from top to bottom and expect +30, +60, +100, +10 and +400. The Survival checks also exercise the board payout cap and the nuke pickup. Look for `Squad timing` with `passed=True` for guest smoothing and shot rewind.

Look for `Perk pricing through eight drinks=True` and `Swap input passed=True`. The first checks purchases and insufficient funds for perks five through eight. The second checks a continuous scroll burst and closely spaced key presses.

The bus check logs `Bus passed=True` at the end. In the `Bus ride` line, expect `impact=True` for the walker in front and `leapt=True` for the one beside the bus. `Bus lane` lists every collider within 10 cm of its road, so rerun it after moving wrecks, barriers or street furniture near the Grotestraat. The lane is fitted in [Shuttle.cs](Assets/Oploo/Gameplay/Shuttle.cs). Inspect `BusStop.png`, `BusInside.png`, `BusLeap.png`, `BusBoarding.png`, `BusRide.png`, `BusDriving.png`, `BusResting.png` and `BusWaiting.png`.

The title on the start page and the loading screen is `Resources/Title.png`, painted around the village sign by `python tools/make_logo.py`.

The defence check tests a clear shot across deep water, blocked walker access before pumping and open access afterwards. Compare `Pump.png` and `PumpRunning.png` for the crossing before and after the water is pumped away. `DeepWater.png` and `FloodDike.png` show where the water ends, and `StreamBank.png` and `StreamWading.png` the stream at the Watermolen. Look for `Stream level=True slow=True sunk=True open=True` in the log. [Wading.cs](Assets/Oploo/Gameplay/Wading.cs) holds the depth of that stream. Inspect the painted surfaces and powered bulbs in `KermisCarousel.png`, `KermisWhirl.png`, `KermisCars.png`, `KermisClaws.png` and `KermisStalls.png`. The kermis is built by [FairKit.cs](Assets/Oploo/World/FairKit.cs) and the `Kermis*.cs` files beside it. All its paint and lettering is one sheet, `Resources/Atlases/Kermis.png`, drawn by [tools/fair](../tools/fair/art.html). The scratched and dirty paint of the ride seats is a second sheet, `KermisWorn.png`, painted by [worn.py](../tools/fair/worn.py).

## Multiplayer

### Two-player LAN test

Start the player with `-batchmode -oplooSquadTest 0 2 -oplooSquadCapture` and its own `-logFile`. When the host log prints **Host room ready**, start a second instance with `-batchmode -oplooSquadTest 1 2 -oplooSquadCapture` and a different log file. The guest joins the room named `Test0` from the room list.

Check both logs for `Team pings cues=2 passed=True`. Check the host log for `Revive fire blocked=True` while the helper attempts to shoot. Both logs should report `Squad test` with `passed=True`. Each run takes about a minute. The guest reconnects twice, once in round one and once during the first round with hell mussen, so its log should have two `Rejoined` lines with `restored=True`. In both logs, `Sparrow sync` should report `passed=True`. That line covers the warning and the flock for two of those rounds; the second warning depends on the schedule sent by the host. This exercises LAN play on the local network. The online service needs a separate test.

Compare `PartnerIdle.png` and `PartnerAim.png` from the host. The same teammate should hold the muzzle down when idle and raise the sights to eye level when aiming. `Partner.png` shows their live pose.

Add `-oplooRideTest` to both commands to test the bus instead. The guest pays, gets in, shoots a zombie on board while the bus drives, drops the connection and returns during the ride. Both logs should report `Ride test` with `passed=True`. With `-oplooSquadCapture`, inspect `BusPartner.png` for the guest aboard. It takes about 40 seconds.

Add `-oplooGustTest` to both commands to test the Klap v/d molenwiek instead. The guest fires one gust at six zombies. Both logs should report `Gust test` with `passed=True`, which means that all six died and their bodies flew on that screen. The host's weapon box rolls at the same time: the guest's log should also report `Box roll on the guest` with `passed=True`. With `-oplooSquadCapture`, inspect `GustPartner.png` (host) and `GustGuest.png` (guest). It takes about 15 seconds.

### Match areas

Run the game with `-oplooGround` to measure the village and check the areas for matches between players (`Gameplay/Arenas`). It writes `GroundCells.txt` and `GroundHeights.txt` with the walls and heights, takes pictures of every area and its minimap (`Chart*.png`), and fails when an area has a gap, a place to come back that is cut off, or ground that is missing on the minimap. The log should end with `Match areas passed=True`.

### Host transfer

Add `-oplooLiveTransfer` to three LAN players with seat arguments `0 3`, `1 3` and `2 3`. Expect `ping=True resumed=True` on all three and one successor. Repeat with `0 2` and `1 2` to verify that the remaining player can continue the wave alone.

Repeat with `-oplooHostLoss` instead of `-oplooLiveTransfer`. The host shuts down the connection without sending a handover. Allow up to 85 seconds for the guests to retry the original host and find the replacement. Check for the same match ID and wave (reported as `resumed=True`), one new host and a fresh frame on the other guest. For a transport timeout, terminate just the host process after the second snapshot, at least five seconds into play. Only the guests should finish the test in that case. Compare the guests' `gapSeconds` values from their last original host update until play resumes. Ignore that field on the departing host.

Use three players for each of the following checks, replacing `-oplooLiveTransfer` on all three. Repeat with `-oplooHostLoss` added to each command and terminate the host about five seconds into the match. Both surviving players should log `After transfer` with `passed=True` and `resumed=True`.

- `-oplooBossTransfer` stages round 12 with the Watermolen gate open and the giant at 30,000 of 90,000 HP. Check the broken bench, open routes, wake count and remaining summons on the new host. The test gives the giant a target and applies 100 damage. Both players should see movement and 29,900 HP.
- `-oplooTeamTransfer` stages Team Deathmatch at 9-7 with 200 HP. Check the teams, timer, class equipment, assists and shots. The new host simulates a kill. Both players should see 9-8 and the victim respawn at 200 HP.

The survival test also checks a fourth survivor joining a round 24 squad. Look for `Round 24 fourth seat` with routes, movement, spawning, feed and garden clearance all true. Check `Consecutive grenade throws=True` for two independent fuses. The same run checks `Rising swipe=True` and `Four passengers spread=True retarget=True`. The latter verifies different approach points at the windows and a new destination when the first passenger steps off.

For a separate two-player run, replace `-oplooLiveTransfer` with `-oplooJoinTest` on both players to test mid-wave entry into a match with a bot. Expect `Join in progress` and `passed=True`. Repeat on separate internet connections before relying on relay timing.

The following test checks lobby transfer separately.

Start each instance with `-batchmode` and its own `-logFile`. Run three players with `-oplooSquadTest 0 3`, `-oplooSquadTest 1 3` and `-oplooSquadTest 2 3`, adding `-oplooTransferTest` on all three. Wait for `Host room ready` on seat 0 before starting the guests. Check for `Transfer seat` and `passed=True` in each log. The host ends the match, adds a bot and leaves. The two guests should reconnect to each other with the bot still in the room.

### Packet loss on one PC

Start a separate copy of [lan_loss.py](../tools/lan_loss.py) for each guest. The proxy listens on loopback only and forwards game traffic to the Windows player on port 28964. Room discovery is unaffected. Use separate terminals for the following commands.

```powershell
python tools/lan_loss.py 29841 --loss 10
python tools/lan_loss.py 29842 --loss 10
```

Run the three-player host loss test above. Add `-oplooTestProxy 29841` to guest 1 and `-oplooTestProxy 29842` to guest 2. Each proxy uses its port as the random seed and reports dropped and total datagrams on exit. It stops after 150 seconds by default. This checks random loss in both directions. It does not simulate Relay or network latency.

For a stalled initial connection, run `python tools/lan_loss.py 29851 --loss 5` and use the two-player LAN test with `-oplooKickTest` on both players and `-oplooTestProxy 29851` on the guest. The proxy drops datagrams 2 and 5. Check admission, automatic recovery after the host disconnects the guest, and the later manual rejoin during a sparrow round. Expect two `restored=True` lines and both squad checks to pass.

### PvP

Add `-oplooVersusTest` to both [LAN commands](#two-player-lan-test) to test the matches between players instead. The room plays team deathmatch, free for all and gun game one after the other without reconnecting. Team deathmatch uses 150 HP and Free for All uses 200 HP to check health sync and respawning. Check the death screen for the killer’s arms, weapon and Watching label. The host checks for `settings=True` after returning to the lobby and `firstPerson=True` while looking through the killer’s sights. Check for `aligned=True` in the shooting guest’s log after transitioning from a sprint to aiming. In each mode the guest shoots the host twice, once for a respawn and once to win. Both logs should report `Versus test finished` with `passed=True`. With `-oplooSquadCapture`, inspect the pictures that start with `Versus`: the room, countdown, death screen and scoreboard of the host, and the view and scoreboard of the guest. It takes about a minute and a half. The rules without a network are part of the survival test, which logs `Versus tables` with `passed=True`.

### Bots

To test the bots, start one instance with `-batchmode -oplooSquadTest 0 1 -oplooBotTest -oplooSquadCapture`. No guest is needed. It adds, changes and removes bots in the room, and then plays every mode with three bots, three times as fast as normal. In Zombies the bots have to revive the host. The log should report `Bot test finished` with `passed=True`. Inspect the pictures that start with `Bots`. It takes about a minute and a half. The survival test also plays parts of matches with only bots and logs `Bots` with `passed=True`.

### Online and reconnects

To test the online service from one PC, add `-oplooOnline` to both [LAN commands](#two-player-lan-test). Add `-oplooLateDrop` to the host to check that a guest can return before the host notices the drop. The host log should report `Return checks` with `passed=True`. With `-oplooSquadCapture`, inspect `Spectator.png` for the chat line and, for online runs, `RejoinRooms.png` for the rejoin button. Close other copies of the online test first, because the guest picks the public room named `Test0`.

## Performance checks

Add `-oplooCombatPerf` to the survival test to check boot contact over 64 poses and save `Resident*.png` in the capture folder. Compare the walk, face, turn, strike, hit and fall with the live vault views in `Hurdle.png`, `Breach.png` and `Infected.png`.

The same flag kills villagers in five ways, against a wall and with a grenade, and saves `Bodies*.png`. The `Bodies` lines report how many lie still and what came off, with `passed=True`. [Corpse.cs](Assets/Oploo/Presentation/Corpse.cs) moves the bodies and `GraphicsLevel.Bodies` sets how many stay.

The same flag runs two offscreen 1440p samples of 360 frames each after 60 warm-up frames. The garden sample animates 24 active villagers in fixed positions using the normal outfit mix, without pathfinding or damage. The stationary House sample starts on round 20 and includes the HUD, enemies and one simulation tick per frame. Neither sample includes screen presentation. Footsteps follow distance travelled, and the nearest active villager emits positional groans. Listen for changes in direction while turning between the two doors in House.

With `-oplooCombatPerf`, the five-round Survival script also renders every tick of its first wave at 1920 × 1080 offscreen. The `Wave 1080p` line reports the 99th percentile, longest frame and count above 16.67 ms. The timer includes the frame boundary and excludes PNG encoding. Check `WaveShot1.png` through `WaveShot3.png` for muzzle alignment and enemy visibility. Compare `HouseImpactBefore.png` with `HouseImpact.png` for the masonry hit. Smoke adds `HouseKerbDusk.png` and `GardenRain.png` for the weather pass.

The optional benchmark takes the player through House and the garden, along Grotestraat and past the community hall to the church. It uses an uncapped 2560 × 1440 offscreen camera in the Windows player. It excludes screen presentation, HUD, multiplayer and enemies. The default player limit is 144 FPS. Players can change this in Settings → Display.

```powershell
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -oplooBenchmark -logFile `"$PWD\Build\benchmark.log`""
Select-String 'OPLOO' Build/benchmark.log
```

Each of three 90-second runs follows a five-second warmup. The test verifies render counts, scale, changed pixels and route accuracy. The 1% low is the reciprocal of the mean duration of the slowest 1% of frames. Add `-oplooQuick` for one ten-second accelerated route check. Use the full test when comparing performance.

Add `-oplooQuality 1` to `-oplooQuality 5` to any test to run it at that graphics level, from Very low to Ultra. Scripted tests default to Ultra. New players get a hardware estimate on first launch. [GraphicsLevel.cs](Assets/Oploo/World/GraphicsLevel.cs) sets what each level draws. Add `-oplooWithout light,mirrors` to leave effects out and find the one that causes a problem. The names are `light`, `mirrors`, `probes`, `fill`, `smooth` and `samples`. Tests in `-batchmode` do not show pictures in a window and missed a crash on High and Ultra, so also run `-oplooTest -screen-fullscreen 0 -screen-width 1280 -screen-height 720` before a release.

The game can follow bounced light with rays (URP's Surface Cache, in `PC_Renderer_Bounce`), but only on graphics cards that trace rays themselves. It is off on every level, because it crashes: see [the open points](../docs/open-points.md). Add `-oplooBounce 3` to try it, with 1 to 4 for coarse to fine. Without it, everything keeps the even light of the sky. `Bounced light leaves out` in the log counts the meshes that take no part, such as leaves and grass. It cannot read a mesh without triangles, so look for `Render Graph Execution error` after adding geometry. It also needs the default mesh buffer target to stay on Raw in the Graphics settings, and static batching to stay off. [Fill.cs](Assets/Oploo/World/Fill.cs) keeps a share of the even light where no other light comes, so rooms stay readable at night: check `Kitchen.png`, `KitchenDusk.png` and `Nave.png`. The light gathers over several frames. Captures now submit one view to avoid a burst of 40 extra renders. [Reflections.cs](Assets/Oploo/World/Reflections.cs) pictures the village and each room for whatever shines.

[Trees.cs](Assets/Oploo/World/Trees.cs) grows the lindens, oaks and birches, with leaves from `tools/make_trees.py`. [Roofs.cs](Assets/Oploo/World/Roofs.cs) adds eaves, gutters and chimneys to the survey houses and logs `Roof edges`. Check them in `GrotestraatFar.png`, `CrossRow.png`, `HouseVerge.png` and `VillageOuter.png`.

The offscreen target has one sample, so use the presented horde profile for MSAA costs. The survival test checks the graphics selector in both directions, Custom preset isolation and dynamic resolution bounds. Look for `Graphics quality arrows choices=6 passed=True`. On the Display page, click the left arrow and the space immediately beside it, then use Left and Right while hovering the row and again with keyboard focus. Medium should step left to Low and right to High. Very low wraps left to Custom. Look for `Custom graphics passed=True`, check the reported upscaler and compare `Display.png` and `DisplayCompact.png` with `CustomGraphics.png` and `CustomGraphicsCompact.png`. Check that the five tabs and the left column stay in place when Custom is selected. Verify both columns respond to the arrows and check `CustomFSR.png`. Confirm that resetting Display preserves Custom and resetting the custom controls keeps the base preset. Try switching Display between Custom and each preset after restarting the player. A Custom edit must leave the named presets unchanged.

### Managed code stripping

The standalone player uses [Minimal managed stripping](https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/script-compilation/managed-code-stripping/configure). Run [the audit](../tools/audit_stripping.ps1) after the [Windows build](README.md#run-the-checks) while its input assemblies are still in `Game/Library/Bee/PlayerScriptAssemblies`. The script reads metadata using Unity's bundled Mono.Cecil. It checks type names, serializable flags, field and method signatures for the game, Authentication, Multiplayer, Netcode and Transport. It also checks the URP getter used by `Fill.Find`. This cannot detect every runtime dependency.

For changes to stripping, check `Save records=True` and `Career` in the Survival log. Use the scripted temporary save path. Run [online discovery and reconnects](#online-and-reconnects) and [host loss](#host-transfer) to exercise network services and JSON snapshots. Rebuild the player after any comparison so the player and package use the intended setting.

On 29 December 2026 three Windows x64 Mono builds on Unity 6000.7.0f1 used the same game sources. Each package used `package_windows.py`, the same 0.1.24 launcher and the project's Inno Setup compression settings in an isolated output directory. Installed payload counts uncompressed ZIP entries and excludes launcher and uninstaller overhead. All sizes are bytes.

| Stripping | Managed DLLs | DLL bytes | Installed payload | Portable ZIP | Installer |
| --- | ---: | ---: | ---: | ---: | ---: |
| Disabled | 169 | 41,174,968 | 1,262,306,837 | 648,575,841 | 646,080,890 |
| Minimal | 101 | 21,295,616 | 1,242,407,005 | 641,369,026 | 638,917,943 |
| Medium | 97 | 17,974,784 | 1,239,026,269 | 640,069,732 | 637,629,556 |

Minimal retained all checked members and saved 19.9 MB installed and 7.2 MB in the installer. Both stripped builds retained all 143 instance fields in the save and four transfer types. Medium saved another 1.3 MB in the installer but removed game and networking members. Its online guest reconnected twice and then failed the sparrow synchronization check. That run does not establish the cause.

The final Minimal player passed the windowed smoke test, Survival, career and save checks, two online reconnects, three-player LAN host loss and planned LAN host transfers during the giant encounter and Team Deathmatch. The online tests used two clients on the same PC.

### Village mesh visibility estimate

A geometry check sampled the [benchmark route](Assets/Oploo/Diagnostics/VillageBenchmark.cs) once a second for 90 samples. It used the five source meshes Sill, Frame, Glass, Door and Plinth, a 1.52 m eye height, a 60-degree vertical field of view and 16:9 aspect ratio. Each triangle belonged to the grid cell containing its centre. Each cell's bounding box included the full triangles. The table counts the triangles in boxes touching the camera frustum, averaged over the route.

| Grid | Visible mesh sections | Triangles in those sections |
| --- | ---: | ---: |
| Original | 5 | 74,782 |
| 128 m | 21 | 39,368 |
| 64 m | 51 | 29,776 |
| 32 m | 126 | 23,973 |

For Sill alone the 128 m estimate dropped from 40,958 to 21,126 triangles with about four visible sections. The estimate excludes runtime mesh edits, compact map changes, shadow passes and occlusion. It does not predict FPS.

### Sill benchmark

Add `-oplooSillTest` to the benchmark to compare the original Sill renderer with 128 m sections built after village generation. Both versions use the same Windows player and the same full village route. The three pairs run in original/split, split/original and original/split order. Each run has its own five-second warmup and 90-second sample. Add `-oplooQuick` for one accelerated pair to check setup.

```powershell
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -oplooBenchmark -oplooQuality 5 -oplooSillTest -logFile `"$PWD\Build\SillUltra.log`""
Select-String 'Sill trial|Sill split|OPLOO run|OPLOO verified|OPLOO route' Build/SillUltra.log
```

Check that each run has a draw and triangle sample for every rendered frame. Unity reports submissions across the scene, including additional passes. These counts cover more than the triangles visible to the main camera. For a visual check, add `-oplooSillTest` to `-oplooTest` and compare the Original and Split captures for both `SillFull` and `SillCompact` in `Build/Captures`.

On 28 December 2026 the RX 6900 XT ran all six routes at 2560 × 1440 Ultra, scale 1. The table shows arithmetic means of the three runs per version. Every frame rendered and the largest route error was 0.01 m.

| Sill | FPS | 1% low FPS | 99th percentile (ms) | Draw calls/frame | Triangles/frame |
| --- | ---: | ---: | ---: | ---: | ---: |
| Original | 245.7 | 146.9 | 6.21 | 1,466.8 | 1,927,352 |
| 128 m | 246.2 | 151.4 | 6.08 | 1,476.1 | 1,798,040 |

The split reduced triangle submissions by 6.7% and added 9.3 draw calls per frame. Paired FPS differences were +4.8, −4.4 and +1.1. The second pair also reversed the improvement in the 1% low. Keep the original renderer in play. This route did not establish a repeatable speedup or measure CPU and GPU time separately.

The full village retained all 31,846 runtime Sill triangles in 11 sections and the compact village retained all 22,606 in 10 sections. In paired 960 × 540 doorway captures, 804 full and 896 compact pixels differed by more than 8 levels in any RGB channel. Neither view showed missing trim. The compact layout was checked visually only.

### GPU occlusion benchmark

Use the [Windows build command](README.md#build-the-windows-player) with `-executeMethod OplooBuild.BuildOcclusionTest` for this experiment. It temporarily enables GPU Resident Drawer and camera occlusion on the PC asset and keeps all BatchRendererGroup (BRG) shader variants. Check for `GPU test BRG variants KeepAll` in the build log. The first shader compilation can take a long time. **Rebuild with OplooBuild.Build after the experiment** to restore the normal player before playing or packaging.

```powershell
$player = "$PWD\Build\Windows\Call of Oploo Zombies.exe"
foreach ($mode in 'Base','Occlusion','Drawer') {
    $flag = if ($mode -eq 'Base') { '' } else { "-oploo$mode" }
    $log = "$PWD\Build\Gpu$mode.log"
    $run = Start-Process $player -Wait -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -oplooGpuTest -oplooBenchmark -oplooQuality 5 $flag -logFile `"$log`""
    if ($run.ExitCode) { throw "Check $log" }
    Select-String 'GPU Resident Drawer created|GPU test|OPLOO run |OPLOO verified|OPLOO route' $log
}
```

Only the latter two modes should log `GPU Resident Drawer created`. Only Occlusion should report `occlusionActive=True`. Add `-oplooQuick` to capture the route endpoint in `GpuBase.png`, `GpuCull.png` and `GpuDrawer.png`. Inspect the church and street before accepting timings. A stripped BRG build passed the route checks while most of the village was missing.

Replace `-oplooBenchmark` with `-oplooTest` to check rapid camera changes and geometry updates. Save each mode's captures before starting the next. Compare `StreetDoorCompact` and `HouseDoorOpen` with their next-frame counterparts `GpuCompact` and `GpuDoorOpen`. Compare `GpuNave` with `GpuTurnBack` after the cut to `GpuMeadow`.

On 28 December 2026 the RX 6900 XT ran three 90-second routes per mode in the same Windows test build at 2560 × 1440 Ultra, scale 1, DirectX 12. The modes ran in baseline, occlusion, drawer-only order. Each row averages three runs. All nine matched render counts and stayed within 0.01 m of the route.

| Mode | FPS | 1% low FPS | 99th percentile (ms) | Draw calls/frame | Reported triangles/frame |
| --- | ---: | ---: | ---: | ---: | ---: |
| Baseline | 242.4 | 147.1 | 6.30 | 1,463.4 | 1,927,077 |
| GPU Resident Drawer | 239.2 | 156.3 | 6.00 | 1,412.8 | 1,932,478 |
| Drawer with GPU occlusion | 211.4 | 130.4 | 7.16 | 1,742.9 | 1,213,777 |

Occlusion ran at 208.5–213.4 FPS, below every baseline and drawer-only run. Relative to the baseline, Unity reported 37.0% fewer triangles, 19.1% more draw calls and 12.8% lower FPS. The counters include multiple passes and cannot establish how many triangles the GPU actually discarded. Keep both features off for this configuration.

Both drawer modes showed the previous door and map transforms in immediate scripted camera renders. The following frame showed the correct open door and compact street. The church, meadow, cut back to the nave and route endpoint showed no obvious missing geometry with BRG variants retained. These offscreen checks do not establish whether the same delay occurs during normal screen presentation.

### Distant tree billboard benchmark

For a gameplay preview, launch the normal player with `-oplooTreeCards` and select Low in Display. This flag applies to every preset for that session. Restart without it to restore the usual meshes. It does not change saved graphics settings. Look for `Tree preview cards=True` in the player log. Check the walk from the water towards the windmill for changes in crown shape as the trees switch detail levels.

Use the normal Windows player. Run the two commands separately from the other graphics experiments. The first captures the trees and the second compares performance on Low.

```powershell
$player = "$PWD\Build\Windows\Call of Oploo Zombies.exe"
foreach ($test in 'Test','Benchmark') {
    $log = "$PWD\Build\Tree$test.log"
    $run = Start-Process $player -Wait -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -oplooTreeTest -oplooQuality 2 -oploo$test -logFile `"$log`""
    if ($run.ExitCode) { throw "Check $log" }
    Select-String 'Tree trial|Tree cards|OPLOO run |OPLOO verified|OPLOO route|OPLOO smoke' $log
}
```

[TreeTrial](Assets/Oploo/Diagnostics/TreeTrial.cs) projects the nearest bark and leaf meshes for each of nine shapes into a 256 × 256 cutout. The 139 trees share these textures, about 3 MiB including mipmaps. Each camera-facing quad replaces the distant trunk and leaf meshes together. The original LOD thresholds, crossfade widths, near meshes and colliders stay in place. The cards use sun, sky and fog with a fixed silhouette. Projection and readback happen before the timed runs. The test keeps both versions in memory.

Compare `TreeDay` and `TreeDusk` captures in `Build/Captures`. The numbers 145, 132 and 120 refer to camera positions along the water with automatic LOD selection. The 110 view forces the farthest level on all trees for close inspection. Compare each `Mesh` image with its `Card` counterpart. The forced view exaggerates the change in crown density. Still images do not measure shimmer or popping in motion.

The benchmark runs mesh/card, card/mesh and mesh/card pairs. Each route lasts 90 seconds after five seconds of warmup. Add `-oplooQuick` for one ten-second run per version to check setup.

On 28 December 2026 the RX 6900 XT ran all six routes on Low, 2560 × 1440 offscreen at 0.8 scale. The table averages the three runs per version. All render counts matched and maximum route error was 0.01 m.

| Distant trees | FPS | 1% low FPS | 99th percentile (ms) | Draw calls/frame | Triangles/frame |
| --- | ---: | ---: | ---: | ---: | ---: |
| Meshes | 463.0 | 249.8 | 3.65 | 550.2 | 587,721 |
| Billboards | 477.1 | 281.4 | 3.32 | 534.8 | 585,253 |

Paired FPS differences were +17.4, +2.5 and +22.4. The cards reduced average draw calls by 2.8% and raised average FPS by 3.0%. The 1% low rose 12.7%. The route does not isolate GPU time or foliage overdraw. Daylight and dusk captures show fuller silhouettes with fewer gaps between branches. Keep the preview optional pending motion checks and tests on lower-end hardware.

### Graphics measurements, 28 December 2026

Windows player on a Ryzen 7 3700X and RX 6900 XT. The village columns compare one quick route per preset at 2560 × 1440 before and after tuning. Use the full route for repeatable comparisons. The combat columns are separate 20-second presented horde samples after tuning, at 1920 × 1080 with a 144 FPS limit. All five kept 24 enemies active with zero frames above 16.67 ms.

| Preset | Route FPS before / after | Route 1% low before / after | Combat FPS | Mean GPU ms | Combat p99 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Very low | 635.7 / 644.7 | 399.1 / 366.5 | 144.0 | 2.40 | 7.16 |
| Low | 432.4 / 501.8 | 224.3 / 295.7 | 143.9 | 4.03 | 7.14 |
| Medium | 322.5 / 331.5 | 174.0 / 174.8 | 143.9 | 4.75 | 9.38 |
| High | 285.5 / 300.2 | 160.3 / 174.2 | 143.3 | 4.97 | 11.17 |
| Ultra | 248.0 / 251.5 | 147.6 / 151.9 | 143.7 | 5.01 | 10.22 |

Very low moved from 480 to 720 internal lines on this route. Its 1% low fell about 8%. Recheck frame pacing on integrated graphics before assuming the extra pixels are affordable on laptops. Low moved from 75% to 80% scale. High retains reflection probes and leaves screen-space reflections for Ultra or Custom.

### Presented horde profile

The [Windows build](README.md#build-the-windows-player) enables Unity frame timing statistics for dynamic resolution and restores the original editor setting after building. Run this test in a visible window, with other players closed.

```powershell
& ".\Build\Windows\Call of Oploo Zombies.exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -oplooHorde -oplooQuality 5 -logFile "$PWD\Build\Horde.log"
```

The test starts a round-20 encounter in the garden, stages 24 active villagers and keeps player and enemy health replenished. It runs the simulation at 60 ticks per second with firing, attacks, navigation, reloads and the HUD. The normal display camera targets 144 FPS with VSync off. After three seconds of warmup, it samples 20 seconds. A passing run needs 24 enemies throughout, 1920 × 1080 camera renders, presentation timestamps, timing and drawing counters, an average of at least 60 FPS and a 99th percentile at or below 16.67 ms. Hidden windows can skip rendering. A hidden run with zero camera renders is invalid.

The log reports mean main thread and GPU times, mean draw calls and the peak Unity allocation sampled every 60 frames. These are separate from total frame duration, process working set and VRAM. Check `overBudget` and the slowest frame even when the run passes.

### HUD and village rendering check, 28 December 2026

One visible horde run per build on the Ryzen 7 3700X and RX 6900 XT at 1080p Ultra, scale 1. Both runs held 24 enemies and had zero frames over 16.67 ms.

| Windows player | FPS | Main thread (ms) | GPU (ms) | 99th percentile (ms) | Peak Unity allocation (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Before | 143.9 | 3.45 | 4.54 | 7.68 | 721.2 |
| After | 143.9 | 3.29 | 4.66 | 8.01 | 720.6 |

Both runs reached the frame cap. These samples check the frame budget. Small timing differences need repeated runs to establish a trend.

In the separate offscreen checks, the 1440p crowd sample went from 204.2 to 197.6 FPS and House combat held 111.4 FPS. The 1080p first wave took 10.98 ms before and 10.17 ms after at the 99th percentile. Both waves had two frames over 16.67 ms, with a longest frame of 79.72 ms before and 80.02 ms after.

For HUD regressions, switch from a long settings page to the game, then open and close the map. Check that unused labels disappear, rounded cards keep their edges and the minimap turns with the player. Check wet street reflections in `HouseKerbDusk.png` and the lamp glow through a day-to-night transition.
