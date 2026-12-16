# Call of Oploo Zombies

Open [Oploo-map.html](Oploo-map.html) locally to explore the six proposed zones. See [the design plan](Oploo-plan.md) for milestones, source references and playtests.

Run `python survey.py` from the repository root to regenerate the map from the saved 3DBAG survey pages and survey-template.html. No network access or packages required. The aerial images must stay next to the generated HTML.

## Phase 2 - Street detail prototype

Open the Game folder with Unity 6000.7.0f1. Open Assets/Scenes/Oploo.unity and press Play. For Windows use Build/Windows/Call of Oploo Zombies.exe after building. Keep the executable alongside its data folder. The source repository excludes local builds.

Walk with WASD, sprint with left Shift and look with the mouse. T changes daylight, R returns to House, Escape releases the mouse, left click recaptures it and F10 exits the player.

You start in the living room facing east. Walk through the kitchen to the patio and follow the path right to leave through the hedge. Turn around at spawn to leave through the street door. Both routes stay open. The ground floor and garden are fictional and the upper floor is scenery.

The pilot uses 228 surveyed building records and level ground using the PDOK aerial. All six zones are open for exploration. Streets, footpaths, parking, waterways and planted areas use the [PDOK BGT](https://api.pdok.nl/lv/bgt/ogc/v1) survey. Tree placement, windows, doors, materials and mill details are artistic approximations. The kerbs and waterways are visual only. Only House has a playable interior. Multiplayer and zombie rounds are pending.

## Rebuilding the survey

The checked-in scene includes baked meshes. Python is only needed to regenerate them. From the repository root with Python 3.13 run:

```powershell
python -m pip install -r requirements.txt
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

Check walk.log for OPLOO smoke passed=True. The smoke test checks the street exit, kitchen, garden gate, hedge collision and return to the living room. It runs the sunset switch but does not benchmark frame time.

Aerial imagery from PDOK, 2026. Projected building outlines derived from [Â© 3DBAG by tudelft3d and 3DGI](https://docs.3dbag.nl/en/copyright/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).


## Street survey

Survey/bgt.json holds the clipped-area query results in RD New coordinates. The [BGT](https://api.pdok.nl/kadaster/bgt/ogc/v1?f=html) is released under CC0. The optional fetch_bgt.py script replaces the snapshot with the latest data. Skip that step to reproduce the checked-in version. streets.py clips geometry to the pilot and seeds plants deterministically. materials.py produces the five original repeating texture patterns.

Run the smoke test without -nographics to capture House, its garden, both mills, the church, the hall and the café in the working directory. These captures test rendering and support visual review. They do not measure performance.
