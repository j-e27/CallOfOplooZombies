# Call of Oploo Zombies

Open [Oploo-map.html](Oploo-map.html) locally to explore the six proposed zones. See [the design plan](Oploo-plan.md) for milestones, source references and playtests.

Run `python survey.py` from the repository root to regenerate the map from the saved 3DBAG survey pages and survey-template.html. This also exports the same boundaries to Game/Assets/Oploo/ZonePlan.json for the scene generator. No network access or packages required. The aerial images must stay next to the generated HTML.

## Oploo quarantine

Survival cuts a 110 m stretch of Grotestraat and shifts the northern district 11 m west to line up the road. Concrete cordons, fencing and warning lamps narrow the routes. Sandbags hold back floodwater at the windmill. The map stitches two survey strips together for survival. Free exploration keeps the original village layout.

The first wave starts immediately at night. Daylight fades in over the first 0.65 seconds of each ten-second break. All actions remain available. The next tally blinks three times and night returns over the first three seconds of the next wave. The next round opens ten seconds after the last zombie falls, and its first arrival waits two seconds more, as in Black Ops II. Damage interrupts recovery. After 2.4 seconds without a hit, regeneration restores 100 health a second. The full bar holds for a second and fades over 0.75 seconds.

| Machine | Location | Points | Run-long effect |
|---|---|---:|---|
| Oploo Oranje | House garden wall (start compound) | 2,000 | 20% faster sprint |
| Molen Mout | Churchyard north strip | 3,000 | Half reload time |
| Matthias Mint | Church forecourt | 1,100 | Recovery begins after 1.2 seconds |
| Double Tap II | Grotestraat hedge | 2,000 | Double bullet damage, 33% faster fire |
| Deadshot | North road plaza | 1,500 | Double headshot damage |
| Pack-a-Punch | De Korenbloem, with the generator running | 5,000 | Upgrades the weapon in hand; 2,000 re-packs an attachment |

Zombies follow the Black Ops II curve: 150 health on round 1, +100 a round to 950 on round 9, then ×1.1 a round (1,045 on round 10, 2,710 on round 20). Health never changes with the squad size, only the round total does. Solo totals run 6, 8, 13, 18, 24, 27, 28, 28, 29 through round 9 and follow the BO2 round formula from round 10 (33 on round 10, 60 on round 20); two, three and four players send more per round (240 on round 20 for four). At most 24 walkers are on the map at once and the rest wait in reserve, feeding in as the herd thins, so a lone survivor lets the player breathe. Spawns come every 2 seconds on round 1 and tighten by 5% a round to an 0.08 second floor on round 64. A swipe always deals 50, so 150 health is three hits and 250 is five.

Every bullet weapon deals a flat base damage that never scales with the round. It drops off between 8 and 28 metres and a headshot multiplies it by class: M1911 Classic ×2, MP5 Tactical ×4, Remington 870 ×0 (no headshot bonus, four pellets of 310 at the muzzle), AK-74 Rifle ×5, RPD Light Machine ×4, M9 Service Pistol ×3, .44 Magnum ×4, MP40 Classic ×3, AN-94 Rifle ×5, M16A1 Rifle ×5, AA-12 Auto Shotgun ×0 (four pellets), DSR-50 Sniper ×8. The knife deals 150 and one-shots a round-1 walker. Pack-a-Punch replaces the numbers (M1911 Classic becomes Mustang & Sally, twin grenade launchers with a 2.2 metre splash), tops the magazine and refills the reserve. Double Tap II doubles bullet damage and fires a third faster but never doubles explosives; Deadshot doubles headshot damage.

Walk over a glowing zombie drop within 26.5 seconds to collect it; it blinks for the last eleven and a half. A drop is armed when earned points pass 2,500 in solo, and every arm raises the next threshold by a 2,000 increment that grows 14%; each kill also carries a 3% random chance. At most four drops a round, only on ground you can walk to, and the four kinds cycle before any repeats. Insta-Kill lasts 30 seconds and Double Points lasts 30 seconds. Nuke clears active zombies and grants 400 points. Max Ammo refills both slots.

The title screen shows a live walker outside Sint Matthias. The infected share an articulated rig with three outfits, glowing eyes and different strides. Rounds 1 and 2 have walkers only. The runner share grows by nine percentage points per round from round 3, rounded to whole zombies and capped at a target of 80%. A stumble briefly slows pursuit.

From round 2, watch the south side of the garden doorway when you're in the House. One infected at a time can vault the striped timber barrier and climb through the open kitchen window. The route is specific to those two obstacles. Other entrances still use the normal path grid. Dusk adds mist, worn limewash and subdued street colours. Use T in exploration to compare the two lighting treatments.

The survival test captures the menu, HUD and route to the mill. Inspect CheckpointMap.png, MillApproach.png, Generator.png, Online.png and MillPursuit.png in the working directory. It also checks the locked barrier, payment, switch, pursuit into the ground floor and pursuit up the stairs.

Open the Game folder with Unity 6000.7.0f1. Open Assets/Scenes/Oploo.unity and press Play. For Windows use Build/Windows/Call of Oploo Zombies.exe after building. Keep the executable alongside its data folder. The source repository excludes local builds.

Run `python package_windows.py` after the build to create Build/Call of Oploo Zombies.zip with the Windows runtime, data and player notes. Extract the entire archive before starting the game.

For side-by-side builds set OPLOO_BUILD_DIR to the absolute path of Build/Survival/Windows before building and run `python package_windows.py --survival`. The updated player and ZIP then live under Build/Survival.

Windows starts in borderless fullscreen at desktop resolution. **F11** switches between fullscreen and a resizable window.

During survival, tap **V** for melee. Rebind it under **Settings → Survival**. A swing hits one nearby zombie and has a 0.52 second cooldown; the knife deals 150. Regular kills earn 60 points, headshot kills earn 100, melee kills earn 130 and explosive kills earn 50, exactly as in Black Ops II. Double Points doubles each payout. Nonlethal hits earn 10.

Hold **right mouse** for ADS in survival and release to return to the normal view. Under **K → Look**, drag the single sensitivity slider for both horizontal and vertical movement. The slider saves on release. The zoom blends both axes to the selected weapon's ADS percentage. Weapon names appear for 2.5 seconds on switch, including the fade. The skull in the pause menu shows kills this run.

**C** opens Custom Match. Choose round 1, 3, 5 or 10 with left and right, then press Enter. Retry keeps that round. Quick start from the main menu always opens round 1. **K** opens Settings. Look adjusts sensitivity and Display switches window mode. Click an action under Movement, Survival or Interface, then press a key or mouse button to save it. Esc cancels a binding. Open Settings from pause to make changes during a run. Back returns to pause and Resume continues the same round.

Press **Enter** for first-person survival or **V** for free exploration. **Tab** returns to the menu. Each left click triggers one action. R reloads. Escape pauses, M opens the map and R restarts after defeat. Rounds continue until you go down.

### Spending points

Approach a station and look at it. Rebind **F** under Settings → Survival → Interact. Purchases last for the current run.

* Tap **B** at the front door or garden gate to fit up to three boards per entrance. Each board earns 10 points and delays incoming zombies for 1.6 seconds.
* Press **F** once at either entrance to spend 750 points on the Grotestraat loop. Both exits open permanently for this run and barricades are removed. Follow the street south and turn east to reach the rear gate.
* The red cabinet on Grotestraat, against the garden hedge, is Juggernog: 2,500 points raises current and maximum health to 250.
* After opening Grotestraat, press **M** to locate the southern checkpoint. Press **F** at the striped barrier to spend 1,000 points. Follow the amber lamps southwest and enter De Korenbloem through the green frame at ground level.
* Press **F** at the switch inside. Power lights the route and starts the Pack-a-Punch machine on the mill floor, where 5,000 points upgrades the weapon in hand and 2,000 re-packs an attachment. Power and unlocks reset on retry.

* Once Grotestraat opens, press **F** at the northern gate for 1,500 points. Follow the road past the wrecks to Sint Matthias. The tower gallery stairs are on the right as you enter. Zombies can climb them too.
* Keep left of the altar to reach the rear gate. Press **F** to open the direct graveyard shortcut for 750 points, or go around the fence to the free north and south openings.
* With power on, press **F** at the Sanctuary in the northeast corner of the graveyard. For 500 points it restores full health once when you would otherwise die.

The church interior, gallery, graveyard layout and mill utility room are fictional. De Oude Heerlijkheid and Watermolen remain exploration destinations. The crypt and tunnel are deferred.

### Wall buys and random boxes

Press **F** at a glowing silhouette. The first purchase fills your second slot. Further purchases replace the selected weapon. Press **Q** or scroll to swap. Rebind Q under Settings → Survival. Revisiting a wall for an owned weapon refills its reserve for half price, even when stowed.

| Weapon | Location | Points | Action | ADS |
|---|---|---:|---|---:|
| M1911 Classic | Equipped at spawn | Free | Tap | 78% |
| MP5 Tactical | House living room, kitchen partition | 1,000 | Rapid, hold | 72% |
| Remington 870 | De Korenbloem, above the workbench | 1,500 | Heavy, tap | 65% |
| AK-74 Rifle | Sint Matthias, left wall past the tower | 1,200 | Medium, tap | 55% |
| RPD Light Machine | Random box only | — | Rapid, hold | 62% |
| M9 Service Pistol | Random box only | — | Service pistol, tap | 78% |
| .44 Magnum | Random box only | — | .44 revolver, tap | 72% |
| MP40 Classic | Random box only | — | SMG, hold | 74% |
| AN-94 Rifle | Random box only | — | Rifle, tap | 55% |
| M16A1 Rifle | Random box only | — | Rifle, tap | 52% |
| AA-12 Auto Shotgun | Random box only | — | Auto shotgun, tap | 66% |
| DSR-50 Sniper | Random box only | — | Bolt sniper, tap | 32% |

The box roll now draws from eleven candidates (the three wall guns, the LMG and seven box-only pieces):
M9 Service Pistol 110→60 ×3 head, 9 rounds · .44 Magnum 450→120 ×4, 6 · MP40 Classic 85→50 ×3, 32 · AN-94 Rifle 120→75 ×5, 30 ·
M16A1 Rifle 170→100 ×5, 20 · AA-12 Auto Shotgun four pellets of 150→20 (no headshot bonus), 12 · DSR-50 Sniper 800→200 ×8, 5 ·
RPD Light Machine 150→70 ×4, 30. Packed versions of all twelve follow the same class rules as the original five. The meshes are modelled in [tools/make_guns.py](tools/make_guns.py) and exported from Blender to `Assets/Resources/Weapons/*.obj`; rerun `blender --background --python tools/make_guns.py` after editing the parts.

Follow the blue beam or the **?** on the map. You can look up to 85 degrees above the horizon. The brass-trimmed weapon box starts beside the north garden hedge and moves after 3–5 rolls when another location is unlocked. Possible stops include Grotestraat, the graveyard and De Korenbloem. Press **F** to spend 950 points on a random weapon you don't carry. Press **F** again within ten seconds of the reveal to take it. Passing costs the same.

Red tally marks track the first ten rounds, then a number takes over. The blue score sits above the loaded and reserve counts. Both weapons refill each wave. Partial reloads spend only the amount transferred. Emptying both counts starts a five-second emergency supply timer followed by a single reload. The health bar appears after damage.

Zombies pause briefly before a swipe. Moving out of reach or interrupting the wind-up prevents damage. A defeated zombie immediately stops blocking others and its fall animation lasts two seconds.

Add `-oplooCombatPerf` to the survival test to sample 360 offscreen 1440p frames after 60 warm-up frames. This stationary House check includes the HUD, enemies and one simulation tick per frame. It excludes screen presentation and is a short rendering check only.

Run the Windows player with "-batchmode -oplooSurvivalTest -logFile survival.log" for the defeat, reset, moving survival and exploration checks. The scripted player uses the character controller and fixed simulation ticks. With graphics enabled it also captures the HUD at 2560 × 1440 and 1902 × 963 in the working directory.

### Free exploration

Walk with WASD, sprint with left Shift and look with the mouse. M opens a north-up village map with your position, heading and straight-line distances to the pins. Press M again to close it. H hides or restores the location and controls for recognition tests. T changes daylight, R returns to House, Escape opens the pause menu and F10 exits the player.

You start in the living room facing east. Walk through the kitchen to the patio and follow the path right to leave through the hedge. Turn around at spawn to leave through the street door, which swings open automatically. The detached garage beside the garden gate is scenery. The ground floor and garden are fictional and the upper floor is scenery.

The pilot covers 240 × 400 m with 191 surveyed building records and level ground. All six zones are open for exploration. Find the bells outside De Oude Heerlijkheid in the north. Follow the outside stairs behind De Korenbloem up to its gallery. Streets, footpaths, parking, waterways and planted areas use the [PDOK BGT](https://api.pdok.nl/lv/bgt/ogc/v1) survey. Tree placement, windows, doors, materials and mill details are artistic approximations. The kerbs and waterways are visual only. Only House has a playable interior. Online co-op and village-wide survival are pending.

## Rebuilding the survey

The checked-in scene includes baked meshes. Python is only needed to regenerate them. From the repository root with Python 3.13 run:

```powershell
python -m pip install -r requirements.txt
python survey.py
python import_oploo.py
python streets.py
python materials.py
```

This decodes per-page CityJSON transforms, triangulates LoD 2.2 surfaces with holes and writes Build/Oploo.bin. Each building temporarily uses the lowest 3D shell height as its local zero. The 2026 aerial in Game/Assets/Oploo/Ground.jpg is a copy of Oploo-2026.jpg.

Save any work before regenerating. The Oploo menu command Rebuild survey scene replaces the generated scene and meshes. Keep manual art in separate scenes. With the editor closed, use the same commands in batch mode:

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
Start-Process $unity -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath $pwd\Game -executeMethod OplooBuild.Generate -logFile $pwd\scene.log"
Start-Process $unity -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath $pwd\Game -executeMethod OplooBuild.Build -logFile $pwd\windows.log"
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -oplooTest -logFile $pwd\walk.log"
```

Check walk.log for OPLOO smoke passed=True. The smoke test checks zone pins, the swing door, the street exit, kitchen, garden gate, hedge collision, return to the living room, mill stairs and sunset switch.

Aerial imagery from PDOK, 2026. Projected building outlines derived from [Â© 3DBAG by tudelft3d and 3DGI](https://docs.3dbag.nl/en/copyright/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).


## Street survey

Survey/bgt.json holds the wider survey in RD New coordinates. The [BGT](https://api.pdok.nl/kadaster/bgt/ogc/v1?f=html) is released under CC0. The optional fetch_bgt.py script replaces the snapshot with the latest data for the current crop. Skip that step to reproduce the checked-in version. streets.py clips geometry to the pilot and seeds plants deterministically. materials.py produces original repeating material patterns and cloud noise.

Run the smoke test without -nographics and with `-WorkingDirectory "$pwd\Build"` on Start-Process to save images of the map, House, its garden, both mills, the church and the hall in Build.

Open [Oploo-preview.html](Oploo-preview.html) to compare the resulting in-game views. Select **Hide names** to check recognition without hints. The captures stay in the local Build folder.

## Dusk and surface credits

The House, garden and Grotestraat share scanned surfaces from [Poly Haven](https://polyhaven.com/license) under CC0. The source sets are [Brick Wall 001](https://polyhaven.com/a/brick_wall_001), [Worn Asphalt](https://polyhaven.com/a/worn_asphalt), [Wood Floor Worn](https://polyhaven.com/a/wood_floor_worn), [Grey Roof Tiles](https://polyhaven.com/a/grey_roof_tiles), [Rectangular Paving](https://polyhaven.com/a/rectangular_paving), [Grass Ground](https://polyhaven.com/a/grass_ground) and [Square Brick Paving](https://polyhaven.com/a/square_brick_paving).

The survey rebuild maps the 1K textures onto projected UVs, recalculates tangents and converts roughness to smoothness in the mask alpha channel. Dusk adds animated fire and smoke, patio lights, mist and stylised wet patches with simulated highlights. The effects have no colliders. Press T in exploration to compare daylight and dusk.

## Infected villagers

The head geometry in `Game/Assets/Oploo/Resources/HollowHead.bytes` is extracted from the [MakeHuman hm08 base mesh](https://github.com/makehumancommunity/makehuman/blob/master/makehuman/data/3dobjs/base.obj), released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) by Data Collection AB, Joel Palmius and Jonas Hauquier (2020). The game adds facial deformation, jaw weights, skin textures, outfits and animations. No MakeHuman software is linked or distributed.

To regenerate from the repository root, run `python extract_hollow_head.py path/to/base.obj`. The source OBJ has SHA-256 `8E761E6624B8F54536409135D1636DA63B32486A90D4897F84E121D144F6FB4C`. The checked-in binary uses little-endian data, starting with a 32-bit vertex count, followed by float XYZ triples and 16-bit triangle indices.

The combat performance sample starts on round ten. Footsteps follow distance travelled, and the nearest active villager emits positional groans. Listen for changes in direction while turning between the two doors in House.

## Standalone rendering benchmark

The optional benchmark takes the player through House and the garden, along Grotestraat and past the community hall to the church. It uses an uncapped 2560 × 1440 offscreen camera in the Windows player. It excludes screen presentation, HUD, multiplayer and enemies. The normal player is capped at 144 FPS.

```powershell
Start-Process ".\Build\Windows\Call of Oploo Zombies.exe" -Wait -WindowStyle Hidden -ArgumentList "-batchmode -oplooBenchmark -logFile $pwd\benchmark.log"
Select-String 'OPLOO' benchmark.log
```

Each of three 90-second runs follows a five-second warmup. The test verifies render counts, scale, changed pixels and route accuracy. The 1% low is the reciprocal of the mean duration of the slowest 1% of frames. Add `-oplooQuick` for one ten-second accelerated route check. Use the full test when comparing performance.