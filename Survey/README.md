# Village survey and art sources

Open [the village map](../Oploo-map.html) locally to see the six zones. The map uses the aerial images beside the HTML file. The 240 × 400 m survey covers 191 building records. The interiors, gardens and playable routes include fictional details.

The match layout cuts a 110 m stretch of Grotestraat and shifts the northern district 11 m west to line up the road. Concrete cordons, fencing and warning lamps narrow the routes. Sandbags hold back floodwater at the windmill. The map stitches two survey strips together for survival. Free exploration keeps the original village layout.

## Regenerate the map

Run `python survey.py` from the repository root. It reads the saved 3DBAG pages and [HTML template](../survey-template.html), writes the map and exports the zone boundaries to [ZonePlan.json](../Game/Assets/Oploo/ZonePlan.json). This step works offline with the Python standard library.

## Rebuild the scene

The checked-in scene includes baked meshes. To regenerate them, run these commands from the repository root with Python 3.13.

```powershell
python -m pip install -r requirements.txt
python survey.py
python import_oploo.py
python streets.py
python materials.py
```

This decodes per-page CityJSON transforms, triangulates LoD 2.2 surfaces with holes and writes Build/Oploo.bin. Each building temporarily uses the lowest 3D shell height as its local zero. The 2026 aerial in Game/Assets/Oploo/Ground.jpg is a copy of Oploo-2026.jpg.

**Save any work before regenerating.** The Oploo menu command **Rebuild survey scene** replaces the generated scene and meshes. Keep manual art in separate scenes. For batch mode, close the editor and run the following command from the repository root.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
Start-Process $unity -Wait -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath $pwd\Game -executeMethod OplooBuild.Generate -logFile $pwd\scene.log"
```

[Build and test the player](../Game/README.md) after regeneration. Open [the village preview](../Oploo-preview.html) locally after running the graphics smoke test. Use **Hide names** to check landmark recognition.

## Data sources

Aerial imagery from PDOK, 2026. Projected building outlines derived from [© 3DBAG by tudelft3d and 3DGI](https://docs.3dbag.nl/en/copyright/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

Survey/bgt.json holds the wider survey in RD New coordinates. The [BGT](https://api.pdok.nl/kadaster/bgt/ogc/v1?f=html) is released under CC0. The optional fetch_bgt.py script replaces the snapshot with the latest data for the current crop. Skip that step to reproduce the checked-in version. streets.py clips geometry to the pilot and seeds plants deterministically. materials.py produces original repeating material patterns and cloud noise.

## Dusk and surface credits

The House, garden and Grotestraat share scanned surfaces from [Poly Haven](https://polyhaven.com/license) under CC0. The source sets are [Brick Wall 001](https://polyhaven.com/a/brick_wall_001), [Worn Asphalt](https://polyhaven.com/a/worn_asphalt), [Wood Floor Worn](https://polyhaven.com/a/wood_floor_worn), [Grey Roof Tiles](https://polyhaven.com/a/grey_roof_tiles), [Rectangular Paving](https://polyhaven.com/a/rectangular_paving), [Grass Ground](https://polyhaven.com/a/grass_ground) and [Square Brick Paving](https://polyhaven.com/a/square_brick_paving).

The survey rebuild maps the 1K textures onto projected UVs, recalculates tangents and converts roughness to smoothness in the mask alpha channel. Dusk adds animated fire and smoke, patio lights, mist and stylised wet patches with simulated highlights. The effects have no colliders. Press T in exploration to compare daylight and dusk.

## Infected villagers

The head geometry in `Game/Assets/Oploo/Resources/HollowHead.bytes` is extracted from the [MakeHuman hm08 base mesh](https://github.com/makehumancommunity/makehuman/blob/master/makehuman/data/3dobjs/base.obj), released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) by Data Collection AB, Joel Palmius and Jonas Hauquier (2020). The game adds facial deformation, jaw weights, skin textures, outfits and animations. No MakeHuman software is linked or distributed.

To regenerate from the repository root, run `python extract_hollow_head.py path/to/base.obj`. The source OBJ has SHA-256 `8E761E6624B8F54536409135D1636DA63B32486A90D4897F84E121D144F6FB4C`. The checked-in binary uses little-endian data, starting with a 32-bit vertex count, followed by float XYZ triples and 16-bit triangle indices.

## Asset tools

- [Weapon meshes](../tools/make_guns.py) export to `Game/Assets/Resources/Weapons`. Run `blender --background --python tools/make_guns.py` after editing the parts.
- [Street props](../tools/make_props.py) and [foliage](../tools/make_leaves.py) have separate generators.
- [Surface credits](../Game/Assets/Oploo/Surfaces/CREDITS.md) and [audio credits](../Game/Assets/Oploo/Resources/Audio/CREDITS.md) accompany the source assets.
- The UI uses Barlow and Barlow Condensed under the [SIL Open Font License](../Game/Assets/Oploo/Resources/OFL.txt). The place-name signs use a modified Overpass Bold under the [same licence](../Game/Assets/Oploo/Resources/SignLettering-OFL.txt).
