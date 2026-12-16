# Call of Oploo Zombies

Open [Oploo-map.html](Oploo-map.html) locally to explore the six proposed zones. See [the design plan](Oploo-plan.md) for milestones, source references and playtests.

Run `python survey.py` from the repository root to regenerate the map from the saved 3DBAG survey pages and survey-template.html. No network access or packages required. The aerial images must stay next to the generated HTML.

## Phase 1 • Village walk

Open the Game folder with Unity 6000.7.0f1. Open Assets/Scenes/Oploo.unity and press Play. For Windows use Build/Windows/Oploo.exe after building. Keep the executable alongside its data folder. The source repository excludes local builds.

Walk with WASD, sprint with left Shift and look with the mouse. T changes daylight, R returns to House, Escape releases the mouse, left click recaptures it and F10 exits the player.

The walk starts in front of House. The pilot has 228 exterior shells and level ground using the PDOK aerial. All six zones are open for exploration. The map design, interiors, vegetation, multiplayer and zombie rounds remain future work.

## Rebuilding the survey

The checked-in scene includes baked meshes. Python is only needed to regenerate them. From the repository root with Python 3.13 run:

```powershell
python -m pip install -r requirements.txt
python import_oploo.py
```

This decodes per-page CityJSON transforms, triangulates LoD 2.2 surfaces with holes and writes Build/Oploo.bin. Each building temporarily uses the lowest 3D shell height as its local zero. The 2026 aerial in Game/Assets/Oploo/Ground.jpg is a copy of Oploo-2026.jpg.

Save any work before regenerating. The Oploo menu command Rebuild survey scene replaces the generated scene and meshes. Keep manual art in separate scenes. With the editor closed, use the same commands in batch mode:

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
Start-Process $unity -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath $pwd\Game -executeMethod OplooBuild.Generate -logFile $pwd\scene.log"
Start-Process $unity -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath $pwd\Game -executeMethod OplooBuild.Build -logFile $pwd\windows.log"
Start-Process .\Build\Windows\Oploo.exe -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -oplooTest -logFile $pwd\walk.log"
```

Check walk.log for OPLOO smoke passed=True. The smoke test checks building collider count, movement and the House wall. It runs the sunset switch but does not benchmark frame time.

Aerial imagery from PDOK, 2026. Projected building outlines derived from [Â© 3DBAG by tudelft3d and 3DGI](https://docs.3dbag.nl/en/copyright/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
