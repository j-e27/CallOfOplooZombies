# Windows player tests

[Build the player](README.md#build-the-windows-player) and [run the basic checks](README.md#run-the-checks) first. Use PowerShell from the repository root. Screenshots go into `Build/Captures`. Use a separate log for each player.

[Choose a test](#choose-a-test) | [Visual checks](#visual-checks) | [Multiplayer](#multiplayer) | [Performance](#performance-checks) | [Known issues](../docs/open-points.md)

## Choose a test

`tools/test.py` starts the game as often as needed, runs tests side by side and prints the lines that failed. It needs a [built player](README.md#build-the-windows-player). Logs go into `Build/Tests`, pictures into `Build/Captures`. On the RX 6900 XT machine the standard check takes about one minute, and `lan map` about four.

| After a change to | Run |
| --- | --- |
| Anything, before it goes to main | `python tools/test.py` |
| The bus or its road | `python tools/test.py bus ride` |
| Tôntje | `python tools/test.py giant handover-giant` |
| How zombies climb or hit | `python tools/test.py climb swings paces` |
| Hell mussen or the farmer | `python tools/test.py sparrows farmer` |
| PvP, classes or bots | `python tools/test.py versus bots versus-lan bots-lan` |
| Shops, perks, the mill or the dikes | `python tools/test.py supplies` |
| Walls, fences, roots or streets | `python tools/test.py walk ground ruins` |
| Rooms, connections or what players send each other | `python tools/test.py lan bad` |
| The room service, or before a release | `python tools/test.py online` |

`--list` shows every name and `--pictures` adds the pictures of the LAN tests. `--flags="-oplooQuality 1"` passes arguments on to the game. Lower `--games` when the PC has too little memory for six copies of the game.

In the Survival test, `-oplooOnly bus,giant` runs only those parts and `-oplooSkip bus,giant` runs everything else. Each `OPLOO check` line gives the result and time of one part. The `OPLOO part` lines give the result so far, so the first `passed=False` is where it went wrong. The last line repeats it after `failed=`. An exception ends the test at once. Add new independent checks to `Parts` in [Trial.cs](Assets/Oploo/Diagnostics/Trial.cs).

The LAN tests run in their own lanes: `-oplooLane 3` moves the ports of a room, so tests with other lanes do not find it. The online tests and `-oplooTestProxy` need the normal lane.

## Visual checks

### Village and interiors

Check `ExploreSquare.png` for the survivor and camera framing. The survival run should log `School route and flight passed=True` after crossing the former map edge, jumping, boosting, landing and walking to the school. Check `Bikes.png`, `SuperPlus.png`, `Cafe.png`, `Chapel.png`, `Playground.png`, `Wielertroon.png` and `SurvivalWielertroon.png`, `Vloetweg.png`, `VloetwegGardens.png`, `SchoolDistrict.png`, `AVIA.png`, `GP.png`, `School.png` and `SchoolMap.png` for the route. At the garage and hall, look for `Garage wall=True hall wall=True`. Compare `Hall.png` and `HallCompact.png` for the two cars, clear entrances and bell base. Inspect `WatermillRail.png` and `WatermillWheel.png` for the fence decorations. In the survival log, check for `Rear church corner escape=True` and `Church escape=True pockets=0`.

For Vloetweg, check both interior round trips and `Cafe and garage pursuit routes=True`. The player runs through the café and garage in both directions. The bus test checks that walkers can reach the same aisles and rear exits. Inspect `CafeInside.png`, `GarageInside.png`, `TerraceNight.png` and `StationNight.png` for clear exits and lighting. Compare the Survival roadblock in `Evacuation.png` with the daytime street. Check `SchoolCourt.png`, `Blauwstraat.png` and `VloetwegStop.png` for the play equipment, gardens and shelter.

Use `MatthiasEntrance.png` to check the seven brick bays, two teal windows and clearance between the lettering and entrance canopy. Compare `NeijeWaard.png` and `TerraceClose.png` for the printed signs, parasols and clear central passage. In `Joosten.png`, check the kiosk against the house and the garage sign above the canopy.

Compare `Bikes.png` with `BikeShopNight.png`, `PinDay.png` with `PinNight.png` and `WorkshopDay.png` with `WorkshopNight.png`. Painted text should follow the surface brightness while the terminal and bus displays remain readable. Inspect `BikeDetail.png` and `HouseBicycle.png` for rims, contact with the ground, pedal clearance and handlebar placement.

For Grotestraat, compare `Grotestraat.png` and `GrotestraatFar.png` with their `Baked` counterparts. The smoke test lowers the LOD bias for `GrotestraatLowDetail.png` to show the distant fallback from the same camera. Check that the windows line up with the same building in `GrotestraatNorth.png` and `GrotestraatCompact.png` after the Survival shift. Inspect `GrotestraatSeam.png` for detached panels where buildings are omitted.

Compare `StreetDoor.png` with `StreetDoorBaked.png` and inspect the lintels and foundation at an angle in `StreetCorner.png`. Check the same northern entrance in `StreetDoorNorth.png` and `StreetDoorCompact.png`. A lintel needs wall support above both ends. Distant views should retain reflective glass and pale door surrounds.

The rooms behind the closed windows have no geometry. [OplooRoom.hlsl](Assets/Oploo/OplooRoom.hlsl) works out per pixel which wall or piece of furniture the view meets, and `StreetRoom` in [HouseWindows.cs](Assets/Oploo/World/HouseWindows.cs) gives every window its room. At Very low the rooms have no furniture. In `Grotestraat.png`, `CrossEast.png` and `HallCompact.png`, the rooms should shift with the view and stay inside their frames.

Check the church and the statue in `Church.png`, `ChurchTower.png`, `ChurchLawn.png`, `ChurchStatue.png`, `ChurchSide.png`, `ChurchSouth.png` and `Belfry.png`. No old spire, dark tower window or red door panel should show through.

`HouseFront.png`, `HouseCorner.png` and `HouseBack.png` show the starting house. [HouseFacade.cs](Assets/Oploo/World/HouseFacade.cs) builds its roof, eaves, brick bands, bay balustrade, garage and fence when the game starts, and removes the older baked parts listed in `replaced`.

The second floor is a ruin: [HouseUpstairs.cs](Assets/Oploo/World/HouseUpstairs.cs) builds it when the game starts, and [Upstairs.cs](Assets/Oploo/Gameplay/Upstairs.cs) holds its measurements, colliders and walking routes. Compare `HouseHole.png` (from the bend of the road), `HouseUpstairs.png`, `HouseDrop.png` and `HouseStair.png`. The smoke test walks up the stair, straight out through the broken corner (`House climb ... passed=True`). The Survival test sends walkers, hell mussen and bots after a player up there and down again (`Upstairs ... passed=True`).

The `CrossEast`, `CrossWest` and `CrossRow` captures cover the adjoining residential street. Compare each with its `Baked` (original panels with roof corrections), `Far` (forced distant detail) and `Compact` (Survival layout) views. Check the upper windows against the roof edges and look for overlapping trim at shared walls. Review the `Street roof fit` and `Street facades` counts after survey changes. The convoy renderer reads the full village's Sill mesh during startup, so keep that mesh readable.

The movement smoke test descends the house stairs at 30, 60 and 144 Hz. Look for `House descent` with `smooth=True` at each rate.

### Survival captures

Look for `Career XP=3050 passed=True`. Check the M1911 grid in `Career4.png`, the AK-74 with Blood Trail selected in `WeaponCamos.png` and Challenges in `Career1.png`, Weapons & Camos in `Career2.png` and Stats & Records in `StatsCompact.png`. Compare `AfterAction.png` and `AfterActionCompact.png` for the XP breakdown, unlock pages and next rewards. Inspect `ClassUndo.png`, `ClassCamo.png` and `VersusCamos.png` for reset recovery, the weapon preview and multiplayer goals. Verify `Mill approach past marquee=True` and inspect `MarqueeApproach.png`. Check `SharedKeys.png` for two red bindings assigned to the same input. Check that C and Mouse 4 are the default melee inputs after a key reset. Inspect `QualityAdvice.png` for the sample 32 FPS recommendation and both buttons. To check a live recommendation, cap the game at 30 FPS on Medium, play for at least 10 focused seconds and finish the game. Apply Low, restart and verify the preset persisted. Restore the original limit and preset afterwards.

Inspect `Nightfall.png`, `Singleplayer.png`, `MenuCompact.png`, `MenuWide.png`, `Keys.png`, `HudSettings.png`, `ColoursCompact.png`, `CustomCompact.png`, `EndlessReserve.png`, `EndlessAmmo.png`, `NoReloads.png`, `RoundStart.png`, `LowHealth.png`, `NearlyDown.png`, `TipShoot.png`, `TipPower.png`, `TipJuggernog.png`, `TipCompact.png`, `LiveWater.png`, `Sparrows.png` (hell mussen), `Mussenvoer.png`, `Farmer.png` (the farmer and two pigs) and `Stats.png`. The captures draw the HUD before the colour grading, so the blood in `LowHealth.png` and `NearlyDown.png` is browner than in the game. Look for `Sparrow flock` (squads), `Sparrow nest` (staying at the Watermolen) with `=True`, and `Sparrow flight`, `Farmer schedule` and `Mussenvoer spread` with `passed=True`.

### Statistics, side quests and the player card

`python tools/test.py stats history quests` runs only these parts. Look for `Side quests places=… wrong=0` with `passed=True`. It checks that every hiding place can be reached, that the gnomes and the siren pay once, and what a guest receives. Inspect `QuestGnome*.png`, `QuestPart*.png`, `QuestPage*.png` and `QuestSiren.png`. Each object should stand on the ground with its back to a wall. The survival test saves `ReportStatistics.png`, `History.png`, `HistoryMatch.png`, `PlayerCard.png`, `PlayerGloves.png` and `Diary.png`, most of them also in a compact size. Check for cut-off text.

### Weapons and gameplay

The `acoustics` part stands in a living room, the church, the hall, the meadow and a street. Each `Acoustics` line gives the space that the rays found there and the sound of a step. It also checks that every sound of `tools/make_soundscape.py` has loaded.

In the survival log, check for `Shot effects` with `passed=True` for `op12` (M1911), `reiger` (DSR-50) and `schar` (SCAR-H). Each test fires once and redraws the same state across multiple frames. The flash should expire, one case should eject and neither shot nor reload audio should retrigger.

The graphics Survival test also saves `Pistol*.png` for the Classic at 4:3, 16:9 and 21:9. Inspect hip, aim, sprint, fire, partial and empty reloads, insertion and release. Look for `Pistol views passed=True` and the individual Classic sight, slide and magazine measurements in the log.

Check the DSR-50 in `reigerAim.png`, `ScopeCompact.png` and `ScopeWide.png`. The round lens should show the room through the centre with no rifle or hands across the reticle. `SightReflex*.png`, `SightScope*.png` and `SightZoom1.png` to `SightZoom3.png` show the attached sights while aiming, and `SightHip*.png` shows the 3x scope on the gun. The red dot has to stand in the middle of a clear window, and every `Sight` line in the log should report `passed=True`. In `PointsStack.png`, seven awards should produce five rows. Read from top to bottom and expect +30, +60, +100, +10 and +400. `Zombie swings=True` means that round 25 zombies hit a player who creeps backwards and miss one who walks back, steps aside or sprints. `Zombie pack=True` repeats that with 24 of them on the street. The Survival checks also exercise the board payout cap and the nuke pickup. Look for `Squad timing` with `passed=True` for guest smoothing and shot rewind. `Foresight` checks that a guest sees and hears their own shot at once: `shown` is the tick of the first shot and `phantom` has to be 0. `Footwork` checks that speed builds up and runs out the same at 30, 60 and 144 frames per second. Judge the rest by hand: fire at a wall, metal, wood, grass, water and the bus, hit a zombie in the body and the head, and step up a kerb while strafing. Settings, HUD, Camera movement switches the tilting and bobbing off.

Look for `Perk pricing through eight drinks=True` and `Swap input passed=True`. The first checks purchases and insufficient funds for perks five through eight. The second checks a continuous scroll burst and closely spaced key presses.

The bus check logs `Bus passed=True` at the end. Verify `School service` for the routes to the school and huisarts, split-squad pursuit, and free return. `School passenger` and `disembarked` check that the character controller crosses the cut and walks out to the post. Inspect `SchoolBus.png` for the shelter and stop. Check `Bus boarding` for one two-second extension when a guest stays beside the ramp. Check `Bus wave` for three bumper kills and an active enemy in the following round. In the `Bus ride` line, expect `impact=True` for the walker in front and `leapt=True` for the one beside the bus. `Bus lane` lists every collider within 10 cm of its road, so rerun it after moving wrecks, barriers or street furniture near the Grotestraat. The lane is fitted in [Shuttle.cs](Assets/Oploo/Gameplay/Shuttle.cs). Inspect `BusStop.png`, `BusInside.png`, `BusLeap.png`, `BusBoarding.png`, `BusRide.png`, `BusDriving.png`, `BusResting.png` and `BusWaiting.png`.

Run `python tools/make_logo.py` from the repository root to regenerate the Red Zone title and Windows icons. The loading screen, start page, pause menu and results use `Resources/Title.png`. The Quarantine shader grades `Resources/MenuMill.png`, a copy of the village test's `Windmill.png` capture. Check design 14 in [the gallery](../Design/Proposals/index.html) against `Nightfall.png`, `MenuCompact.png` and `MenuWide.png`. The mill should clear the diagonal and its location label should fit on one line. In `ExplorePreview.png`, only Explore Oploo should be red and its hint should appear below the icons.

The defence check tests a clear shot across deep water, blocked walker access before pumping and open access afterwards. Compare `Pump.png` and `PumpRunning.png` for the crossing before and after the water is pumped away. `DeepWater.png` and `FloodDike.png` show where the water ends, and `StreamBank.png` and `StreamWading.png` the stream at the Watermolen. Look for `Stream level=True slow=True sunk=True open=True` in the log. [Wading.cs](Assets/Oploo/Gameplay/Wading.cs) holds the depth of that stream. Inspect the painted surfaces and powered bulbs in `KermisCarousel.png`, `KermisWhirl.png`, `KermisCars.png`, `KermisClaws.png` and `KermisStalls.png`. The kermis is built by [FairKit.cs](Assets/Oploo/World/FairKit.cs) and the `Kermis*.cs` files beside it. All its paint and lettering is one sheet, `Resources/Atlases/Kermis.png`, drawn by [tools/fair](../tools/fair/art.html). The scratched and dirty paint of the ride seats is a second sheet, `KermisWorn.png`, painted by [worn.py](../tools/fair/worn.py).

## Multiplayer

### Two-player LAN test

Start the player with `-batchmode -oplooSquadTest 0 2 -oplooSquadCapture` and its own `-logFile`. When the host log prints **Host room ready**, start a second instance with `-batchmode -oplooSquadTest 1 2 -oplooSquadCapture` and a different log file. The guest joins the room named `Test0` from the room list.

Check both logs for `Team pings cues=3 bus=True passed=True`. Check the host log for `Revive fire blocked=True` while the helper attempts to shoot. Both logs should report `Squad test` with `passed=True`. Each run takes about a minute. The guest reconnects twice, once in round one and once during the first round with hell mussen, so its log should have two `Rejoined` lines with `restored=True`. In both logs, `Sparrow sync` should report `passed=True`. That line covers the warning and the flock for two of those rounds; the second warning depends on the schedule sent by the host. This exercises LAN play on the local network. The online service needs a separate test.

Compare `PartnerIdle.png` and `PartnerAim.png` from the host. The same teammate should hold the muzzle down when idle and raise the sights to eye level when aiming. `Partner.png` shows their live pose.

Add `-oplooRideTest` to both commands to test the bus instead. The guest pays, gets in, shoots a zombie on board while the bus drives, drops the connection and returns during the ride. Both logs should report `Ride test` with `passed=True`. With `-oplooSquadCapture`, inspect `BusPartner.png` for the guest aboard. It takes about 40 seconds.

Add `-oplooGustTest` to both commands to test the Klap v/d molenwiek instead. The guest fires one gust at six zombies. Both logs should report `Gust test` with `passed=True`, which means that all six died and their bodies flew on that screen. The host's weapon box rolls at the same time: the guest's log should also report `Box roll on the guest` with `passed=True`. With `-oplooSquadCapture`, inspect `GustPartner.png` (host) and `GustGuest.png` (guest). It takes about 15 seconds.

### Match areas

Run the game with `-oplooGround` to measure the village and check the areas for matches between players (`Gameplay/Arenas`). It writes `GroundCells.txt` and `GroundHeights.txt` with the walls and heights, takes pictures of every area and its minimap (`Chart*.png`), and fails when an area has a gap, a place to come back that is cut off, or ground that is missing on the minimap. The log should end with `Match areas passed=True`.

Run the game with `-batchmode -oplooRuins` after moving roots, fissures or damaged walls ([Ruin.cs](Assets/Oploo/World/Ruin.cs), [GiantRoots.cs](Assets/Oploo/World/GiantRoots.cs)). It checks that no thick root stands where walkers arrive or where the bus drives, and takes `Ruin*.png`. The log should end with `Ruins arrivals blocked=0 lane=0 passed=True`.

Run the game with `-batchmode -oplooClimb` after changing how the infected climb ([Climb.cs](Assets/Oploo/Gameplay/Climb.cs), [HollowClimb.cs](Assets/Oploo/Presentation/HollowClimb.cs)). It sends one out of the ground and over every fence, gate, window and railing, checks that the hands hold the edge and the hips pass above it, and takes `Climb*.png`. The log should end with `Climb passed=True`.

### Host transfer

Add `-oplooLiveTransfer` to three LAN players with seat arguments `0 3`, `1 3` and `2 3`. Expect `ping=True resumed=True` on all three and one successor. Repeat with `0 2` and `1 2` to verify that the remaining player can continue the wave alone.

Repeat with `-oplooHostLoss` instead of `-oplooLiveTransfer`. The host shuts down the connection without sending a handover. Allow up to 85 seconds for the guests to retry the original host and find the replacement. Check for the same match ID and wave (reported as `resumed=True`), one new host and a fresh frame on the other guest. For a transport timeout, terminate just the host process after the second snapshot, at least five seconds into play. Only the guests should finish the test in that case. Compare the guests' `gapSeconds` values from their last original host update until play resumes. Ignore that field on the departing host.

Replace `-oplooHostLoss` with `-oplooHostReturn` to cut the connection of the host instead. The other two go on with the match, and the old host comes back to it as a guest. All three should report `resumed=True`, and the points and seat stay the same.

The host breaks windows in these tests. `Windows after the change` should report `same=True`, which means that the same number of windows is broken on that screen as before.

Use three players for each of the following checks, replacing `-oplooLiveTransfer` on all three. Repeat with `-oplooHostLoss` added to each command and terminate the host about five seconds into the match. Both surviving players should log `After transfer` with `passed=True` and `resumed=True`.

- `-oplooBossTransfer` stages round 12 with the Watermolen gate open and the giant at 40,000 of 120,000 HP. Check the broken bench, open routes, wake count and remaining summons on the new host. The test gives the giant a target and applies 100 damage. Both players should see movement and 39,900 HP.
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

Run the three-player host loss test above. Add `-oplooTestProxy 29841` to guest 1 and `-oplooTestProxy 29842` to guest 2. Each proxy uses its port as the random seed and reports dropped and total datagrams on exit. It stops after 150 seconds by default. Add `--delay 90 --jitter 80` for a slow connection (milliseconds each way), `--burst 6 400` to lose everything for 400 ms every 6 seconds, `--cut 20 5` for one gap of 5 seconds, and `--host-port` for a test in another lane. `python tools/test.py bad` runs the LAN tests this way by itself. It does not go through Relay: `python tools/test.py online` does, without added loss.

For a stalled initial connection, run `python tools/lan_loss.py 29851 --loss 5` and use the two-player LAN test with `-oplooKickTest` on both players and `-oplooTestProxy 29851` on the guest. The proxy drops datagrams 2 and 5. Check admission, automatic recovery after the host disconnects the guest, and the later manual rejoin during a sparrow round. Expect two `restored=True` lines and both squad checks to pass.

### PvP

Add `-oplooVersusTest` to both [LAN commands](#two-player-lan-test) to test the matches between players instead. The room plays team deathmatch, free for all and gun game one after the other without reconnecting. Team deathmatch uses 150 HP and Free for All uses 200 HP to check health sync and respawning. In each mode the guest shoots the host twice, once for a respawn and once to win.

- The host log should show `settings=True` after returning to the lobby, `replay=True` for recorded frames before the kill and `firstPerson=True` for the killer's sights and lethal weapon. Gun Game should show the gun that earned the promotion.
- Check for `aligned=True` after the guest stops sprinting to aim. The shooting guest should report `drops=True picked=True` in Team Deathmatch and Free for All and `drops=False picked=False` in Gun Game. Inspect `VersusPickup*` for the swap prompt.
- Both players should report `fallen=True`, `final=True` and ultimately `Versus test finished passed=True`. The host checks that the body disappears on respawn.
- With `-oplooSquadCapture` inspect `VersusDeath*`, `VersusBody*`, `VersusFinal*` and `VersusBoard*` for the ordinary replay, resting pose, final replay and scoreboard. The run takes about a minute and a half.
- The survival test checks spawn facing, pickup range, ammo, attachments, expiry and Gun Game restrictions offline. Look for `Versus tables` with `pickups=True` and `passed=True`.

### Bots

To test the bots, start one instance with `-batchmode -oplooSquadTest 0 1 -oplooBotTest -oplooSquadCapture`. No guest is needed. It adds, changes and removes bots in the room, and then plays every mode with three bots, three times as fast as normal. In Zombies the bots have to revive the host. The log should report `Bot test finished` with `passed=True`. Inspect the pictures that start with `Bots`. It takes about a minute and a half. The survival test also plays parts of matches with only bots and logs `Bots` with `passed=True`.

### Online players, direct messages and invites

Start two players together from the repository root. Supply the same fresh random suffix to keep test profiles separate from normal players. The test uses Unity services, two anonymous test accounts, a private relay room and temporary saves.

```powershell
$tag = [guid]::NewGuid().ToString("N")
$runs = foreach ($role in 'A','B') {
    Start-Process "$PWD\Build\Windows\Call of Oploo Zombies.exe" -WorkingDirectory $PWD -PassThru -WindowStyle Hidden -ArgumentList "-batchmode -oplooPresence $role $tag -logFile `"$PWD\Build\presence$role.log`""
}
foreach ($run in $runs) { $run.WaitForExit(); if ($run.ExitCode) { throw 'Check the presence logs' } }
```

Look for `2 online room=2 passed=True` in both logs and `Presence after guest exit 1 online passed=True` on A. A pauses singleplayer and B stays in the menu. Each opens the other's profile. B sends a message, A confirms room creation and B accepts the invitation. Check `ProfileA.png` and `ProfileB.png` in Build/Captures.

### Online and reconnects

To test the online service from one PC, add `-oplooOnline` to both [LAN commands](#two-player-lan-test). Add `-oplooLateDrop` to the host to check that a guest can return before the host notices the drop. The host log should report `Return checks` with `passed=True`. With `-oplooSquadCapture`, inspect `Spectator.png` for the chat line and, for online runs, `RejoinRooms.png` for the rejoin button. Close other copies of the online test first, because the guest picks the public room named `Test0`.

## Performance checks

[Horde profile](#presented-horde-profile) | [Stripping](#managed-code-stripping) | [Sill](#sill-benchmark) | [GPU occlusion](#gpu-occlusion-benchmark) | [Tree cards](#distant-tree-billboard-benchmark) | [Full December 2026 measurements](https://github.com/j-e27/CallOfOplooZombies/blob/c4f6118b9dfb056aeabddc0da739fb34702cf847/Game/Testing.md#managed-code-stripping)

The survival log includes `Late rounds HP40/50/100`. The magazine check assumes an upgraded gun with Double Tap at close range, all pellets landing and headshots where applicable. It excludes explosives, wonder weapons and Gun Game exclusives. Check `Body block staggered=True` for two nearby walkers starting a swing and `Knife range=True cooldown ticks=33 lunge=True ticks=48 step=0.60` for the player's knife at 60 Hz.

Compare `Crawler0.png`, `Crawler1.png` and `Crawler2.png` for the three injuries. The survival test samples 48 poses each and checks hand heights, ankle heights and hit zones on the remaining lower legs.

Add `-oplooCombatPerf` to the survival test to check boot contact over 64 poses and save `Resident*.png` in the capture folder. Compare the walk, face, turn, strike, hit and fall with the live vault views in `Hurdle.png`, `Breach.png` and `Infected.png`.

The same flag kills villagers in five ways, against a wall and with a grenade, and saves `Bodies*.png`. The `Bodies` lines report how many lie still and what came off, with `passed=True`. [Corpse.cs](Assets/Oploo/Presentation/Corpse.cs) moves the bodies and `GraphicsLevel.Bodies` sets how many stay.

The same flag runs two offscreen 1440p samples of 360 frames each after 60 warm-up frames. The garden sample animates 24 active villagers in fixed positions using the normal outfit mix, without pathfinding or damage. The stationary House sample starts on round 20 and includes the HUD, enemies and one simulation tick per frame. Neither sample includes screen presentation. Footsteps follow distance travelled, and the nearest active villager emits positional groans. Listen for changes in direction while turning between the two doors in House.

With `-oplooCombatPerf`, the five-round Survival script also renders every tick of its first wave at 1920 × 1080 offscreen. The `Wave 1080p` line reports the 99th percentile, longest frame and count above 16.67 ms. The timer includes the frame boundary and excludes PNG encoding. Check `WaveShot1.png` through `WaveShot3.png` for muzzle alignment and enemy visibility. Compare `HouseImpactBefore.png` with `HouseImpact.png` for the masonry hit. Smoke adds `HouseKerbDusk.png` and `GardenRain.png` for the weather pass.

The optional benchmark takes the player through House and the garden, along Grotestraat and past the community hall to the church. It uses an uncapped 2560 × 1440 offscreen camera in the Windows player. It excludes screen presentation, HUD, multiplayer and enemies. The default player limit is 144 FPS. Players can change this in Settings → Display.

```powershell
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -oplooBenchmark -logFile `"$PWD\Build\benchmark.log`""
Select-String 'OPLOO' Build/benchmark.log
```

Each of three 90-second runs follows a five-second warmup. The test verifies render counts, scale, changed pixels and route accuracy. The 1% low is the reciprocal of the mean duration of the slowest 1% of frames. Add `-oplooQuick` for one ten-second accelerated route check. Use the full test when comparing performance. The normal route never enters the Vloetweg. Add `-oplooVloetweg` to walk that street and back instead, past the garage and the café. Add `-oplooCounts` for the average draws and triangles of each run.

Add `-oplooQuality 1` to `-oplooQuality 5` to any test to run it at that graphics level, from Very low to Ultra. Scripted tests default to Ultra. New players get a hardware estimate on first launch. [GraphicsLevel.cs](Assets/Oploo/World/GraphicsLevel.cs) sets what each level draws. Add `-oplooWithout light,mirrors` to leave effects out and find the one that causes a problem. The names are `light`, `mirrors`, `probes`, `fill`, `smooth` and `samples`. Tests in `-batchmode` do not show pictures in a window and missed a crash on High and Ultra, so also run `-oplooTest -screen-fullscreen 0 -screen-width 1280 -screen-height 720` before a release.

The game can follow bounced light with rays (URP's Surface Cache, in `PC_Renderer_Bounce`), but only on graphics cards that trace rays themselves. It is off on every level, because it crashes: see [the open points](../docs/open-points.md). Add `-oplooBounce 3` to try it, with 1 to 4 for coarse to fine. Without it, everything keeps the even light of the sky. `Bounced light leaves out` in the log counts the meshes that take no part, such as leaves and grass. It cannot read a mesh without triangles, so look for `Render Graph Execution error` after adding geometry. It also needs the default mesh buffer target to stay on Raw in the Graphics settings, and static batching to stay off. [Fill.cs](Assets/Oploo/World/Fill.cs) keeps a share of the even light where no other light comes, so rooms stay readable at night: check `Kitchen.png`, `KitchenDusk.png` and `Nave.png`. The light gathers over several frames. Captures now submit one view to avoid a burst of 40 extra renders. [Reflections.cs](Assets/Oploo/World/Reflections.cs) pictures the village and each room for whatever shines.

[Trees.cs](Assets/Oploo/World/Trees.cs) grows the lindens, oaks and birches, with leaves from `tools/make_trees.py`. [Roofs.cs](Assets/Oploo/World/Roofs.cs) adds eaves, gutters and chimneys to the survey houses and logs `Roof edges`. Check them in `GrotestraatFar.png`, `CrossRow.png`, `HouseVerge.png` and `VillageOuter.png`.

The offscreen target has one sample, so use the presented horde profile for MSAA costs. The survival test checks the graphics selector in both directions, Custom preset isolation and dynamic resolution bounds. Look for `Graphics quality arrows choices=6 passed=True`. On the Display page, click the left arrow and the space immediately beside it, then use Left and Right while hovering the row and again with keyboard focus. Medium should step left to Low and right to High. Very low wraps left to Custom. Look for `Custom graphics passed=True`, check the reported upscaler and compare `Display.png` and `DisplayCompact.png` with `CustomGraphics.png` and `CustomGraphicsCompact.png`. Check that the five tabs and the left column stay in place when Custom is selected. Verify both columns respond to the arrows and check `CustomFSR.png`. Confirm that resetting Display preserves Custom and resetting the custom controls keeps the base preset. Try switching Display between Custom and each preset after restarting the player. A Custom edit must leave the named presets unchanged.

### Managed code stripping

The standalone player uses [Minimal managed stripping](https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/script-compilation/managed-code-stripping/configure). Run [the audit](../tools/audit_stripping.ps1) after the [Windows build](README.md#run-the-checks) while its input assemblies are still in `Game/Library/Bee/PlayerScriptAssemblies`. The script reads metadata using Unity's bundled Mono.Cecil. It checks type names, serializable flags, field and method signatures for the game, Authentication, Multiplayer, Netcode and Transport. It also checks the URP getter used by `Fill.Find`. This cannot detect every runtime dependency.

For changes to stripping, check `Save records=True` and `Career` in the Survival log. Use the scripted temporary save path. Run [online discovery and reconnects](#online-and-reconnects) and [host loss](#host-transfer) to exercise network services and JSON snapshots. Rebuild the player after any comparison so the player and package use the intended setting.

On 29 December 2026, Minimal retained all audited members. Medium removed game and networking members. See [open points](../docs/open-points.md#rendering-and-build-experiments) for the size comparison and reconnect issue.

The final Minimal player passed the windowed smoke test, Survival, career and save checks, two online reconnects, three-player LAN host loss and planned LAN host transfers during the giant encounter and Team Deathmatch. The online tests used two clients on the same PC.

### Sill benchmark

Add `-oplooSillTest` to the benchmark to compare the original Sill renderer with 128 m sections built after village generation. Both versions use the same Windows player and the same full village route. The three pairs run in original/split, split/original and original/split order. Each run has its own five-second warmup and 90-second sample. Add `-oplooQuick` for one accelerated pair to check setup.

```powershell
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -oplooBenchmark -oplooQuality 5 -oplooSillTest -logFile `"$PWD\Build\SillUltra.log`""
Select-String 'Sill trial|Sill split|OPLOO run|OPLOO verified|OPLOO route' Build/SillUltra.log
```

Check that each run has a draw and triangle sample for every rendered frame. Unity reports submissions across the scene, including additional passes. These counts cover more than the triangles visible to the main camera. For a visual check, add `-oplooSillTest` to `-oplooTest` and compare the Original and Split captures for both `SillFull` and `SillCompact` in `Build/Captures`.

The 128 m split preserved the trim in both layouts. FPS gains varied between runs. Keep the original renderer and measure CPU and GPU time separately on any retest.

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

The Low preset gained 3% average FPS in the December trial. Check the denser crowns in motion and measure overdraw on lower-end hardware before changing defaults.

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

### What each part of the picture costs

```powershell
& ".\Build\Windows\Call of Oploo Zombies.exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -oplooBenchmark -oplooCosts -oplooQuality 5 -logFile "$PWD\Build\Costs.log"
```

From seven fixed viewpoints, by day and at night, this leaves out one shader, effect or group of objects at a time. Each `Costs` line gives the graphics card and main thread time that it saves, and `Parts` lists what the largest groups are made of. Run it in a window: with `-batchmode` the graphics card times are zero. Add `-force-d3d11 -force-driver-type-warp` to draw with Windows' own software renderer, as a stand-in for a computer slower than any laptop graphics. It only reports frame times.

Two variants use the same `-oplooBenchmark`. `-oplooSharp` in place of `-oplooCosts` saves four views at 2560x1440 in `Build/Captures`, each from three places two centimetres apart, to compare sharpness and shimmer. `-oplooTwilight` goes from night to day and back twice at the speed of a match, and logs the slowest frames around each change.

### Presented horde profile

The [Windows build](README.md#build-the-windows-player) enables Unity frame timing statistics for dynamic resolution and restores the original editor setting after building. Run this test in a visible window, with other players closed.

```powershell
& ".\Build\Windows\Call of Oploo Zombies.exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -oplooHorde -oplooQuality 5 -logFile "$PWD\Build\Horde.log"
```

The test starts a round-20 encounter in the garden, stages 24 active villagers and keeps player and enemy health replenished. It runs the simulation at 60 ticks per second with firing, attacks, navigation, reloads and the HUD. The normal display camera targets 144 FPS with VSync off. After three seconds of warmup, it samples 20 seconds. A passing run needs 24 enemies throughout, 1920 × 1080 camera renders, presentation timestamps, timing and drawing counters, an average of at least 60 FPS and a 99th percentile at or below 16.67 ms. Hidden windows can skip rendering. A hidden run with zero camera renders is invalid.

The log reports mean main thread and GPU times, mean draw calls and the peak Unity allocation sampled every 60 frames. These are separate from total frame duration, process working set and VRAM. Check `overBudget` and the slowest frame even when the run passes.

### HUD and village rendering check

For HUD regressions, switch from a long settings page to the game, then open and close the map. Check that unused labels disappear, rounded cards keep their edges and the minimap turns with the player. Check wet street reflections in `HouseKerbDusk.png` and the lamp glow through a day-to-night transition.
