# Unity development

Open `Game/` in Unity **6000.7.0f1**, load [Oploo.unity](Assets/Scenes/Oploo.unity) and press Play. The scene and meshes are checked in. Only run [survey generation](../Survey/README.md) when rebuilding the world, because it replaces the generated scene.

The Windows build starts in [Startup.unity](Assets/Scenes/Startup.unity) and loads Oploo. Run the commands below from the repository root.

[Build](#build-the-windows-player) | [Basic checks](#run-the-checks) | [Detailed tests](Testing.md) | [Packaging](#package-for-distribution)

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
| [Audio](Assets/Oploo/Resources/Audio) | Recordings, effects and music. `python tools/make_music.py` and `python tools/make_sfx.py` rebuild the generated files. `python tools/make_soundscape.py`, after `make_sfx.py`, makes the gunshots, echoes, voices, steps and village sounds from the recordings in `tools/audio_sources`; see [audio credits](Assets/Oploo/Resources/Audio/CREDITS.md) for sources. |
| [Diagnostics](Assets/Oploo/Diagnostics) | Multiplayer tests, fuzzing, timing, audio and world checks. |
| [Editor](Assets/Oploo/Editor) | Scene generation, asset import and Windows builds. |

Known problems and missing checks are in [the open points](../docs/open-points.md), and later plans in [improvement ideas](../docs/game-ideas.md).

Keep each Unity asset with its matching `.meta` file. Folder moves preserve scene references when the GUID stays the same.

## Match simulation

[NightWatch.cs](Assets/Oploo/Gameplay/NightWatch.cs) sets enemy health, squad totals and wave timing. Enemy health rises from 150 in round one to 950 in round nine, then grows by 13% per round through round 30. After that each round closes 22% of the gap to 18,000 HP on Normal. Round 20 has 60 enemies solo and 240 with four players. Only 24 can be active at once. More players increase the wave size, with a smaller increase per additional guest beyond four in later rounds.

[Gear.cs](Assets/Oploo/Gameplay/Gear.cs) holds the weapon catalogue, including magazine sizes, fire intervals, damage falloff and aim sensitivity. [Gunplay.cs](Assets/Oploo/Gameplay/Gunplay.cs) handles firing. [Rewards.cs](Assets/Oploo/Gameplay/Rewards.cs) covers health recovery and pickups. Check the [player guide](../Survival-guide.md) when changing prices, perks, controls or ammunition rules.

## Build the Windows player

Run `python tools/installer/release.py --check` from the repository root for the build and all basic checks in one command. See [release automation](../tools/installer/README.md#automated-windows-release) for prerequisites. The individual commands follow.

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
python tools/test.py
if ($LASTEXITCODE) { throw 'Tests failed' }
python tools/audit_cadence.py
if ($LASTEXITCODE) { throw 'Cadence audit failed' }
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools/audit_stripping.ps1 -Unity $unity
if ($LASTEXITCODE) { throw 'Managed stripping audit failed' }
```

`tools/test.py` runs the movement test beside the Survival test, which is split over three copies of the game. See [which test to choose](Testing.md#choose-a-test) for single parts and multiplayer. Each test still works on its own with the arguments below.

Test runs are muted. The game still plays every sound, but at zero volume. Only `-oplooSurvivalTest -oplooAudioPass` stays audible, because it records and measures the mix.

| Check | What to verify |
| --- | --- |
| `-oplooTest` | `OPLOO smoke passed=True` covers movement, doors, map zones, mill stairs and lighting. Open [the preview](../Survey/Oploo-preview.html) locally to inspect landmarks. |
| `-oplooSurvivalTest` | Look for `Survival passed=True`, and `Guide passed=True` for the tips. See [survival captures](Testing.md#survival-captures) for the detailed checklist. |
| [Cadence model](../tools/audit_cadence.py) | Compare automatic fire rates at 30, 45, 60 and 144 FPS. This is a separate model of the firing loop. |
| [Managed stripping](Testing.md#managed-code-stripping) | Compare the game and networking assemblies with the inputs from the same Unity build and check the lighting getter used through reflection. |

For targeted checks, see [scene and weapon captures](Testing.md#visual-checks), [multiplayer](Testing.md#multiplayer), and [performance](Testing.md#performance-checks).

## Package for distribution

Run `python tools/installer/package_windows.py` to create `Build/Call of Oploo Zombies.zip` from the Windows player. The packager includes the runtime, player notes, survival guide and font licences. It checks the archive before replacing the previous ZIP. See [installer and update instructions](../tools/installer/README.md) for signing, release versions and upgrade tests.

## Project history

The [archived village plans and shooting audit](https://github.com/j-e27/CallOfOplooZombies/tree/c4f6118b9dfb056aeabddc0da739fb34702cf847/docs/history) record earlier design decisions. See [open points](../docs/open-points.md) for current work.
