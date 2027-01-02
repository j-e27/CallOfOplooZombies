# Village survey and art sources

Open [the village map](Oploo-map.html) locally to see the six zones. The map uses the aerial images beside the HTML file. The 240 × 400 m survey covers 191 building records. The interiors, gardens and playable routes include fictional details.

The match layout cuts a 110 m stretch of Grotestraat and shifts the northern district 11 m west to line up the road. Concrete cordons, fencing and warning lamps narrow the routes. Sandbags hold back floodwater at the windmill. The map stitches two survey strips together for survival. Free exploration keeps the original survey and adds a shorter Vloetweg loop in [SchoolRoute.cs](../Game/Assets/Oploo/World/SchoolRoute.cs). The route starts on the west edge by the existing bicycle shop. Its streets and shop fronts are approximations based on the PDOK aerial, address points, local photographs and player-supplied Street View references. The [school](https://www.basisschoolmatthias.nl/) and [Van Katwijk sculpture](https://www.bhic.nl/ontdekken/verhalen/kok-wielerfamilie) are modelled separately. The [café and snack bar](https://deneijewaard.nl/) share a frontage in the village and have adjoining signs in the game. The in-game map switches to a street plan outside the original crop.

## Regenerate the map

Run `python Survey/survey.py` from the repository root. It reads the saved 3DBAG pages and [HTML template](survey-template.html), writes the map and exports the zone boundaries to [ZonePlan.json](../Game/Assets/Oploo/ZonePlan.json). This step works offline with the Python standard library.

## Rebuild the scene

The checked-in scene includes baked meshes. To regenerate them, run these commands from the repository root with Python 3.13.

```powershell
python -m pip install -r Survey/requirements.txt
python Survey/survey.py
python Survey/import_oploo.py
python Survey/streets.py
python Survey/materials.py
```

This decodes per-page CityJSON transforms, triangulates LoD 2.2 surfaces with holes and writes Build/Oploo.bin. Each building temporarily uses the lowest 3D shell height as its local zero. The 2026 aerial in Game/Assets/Oploo/Ground.jpg is a copy of Survey/Oploo-2026.jpg.

**Save any work before regenerating.** The Oploo menu command **Rebuild survey scene** replaces the generated scene and meshes. Keep manual art in separate scenes. For batch mode, close the editor and run the following command from the repository root.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force Build | Out-Null
$scene = Start-Process $unity -Wait -PassThru -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath `"$PWD\Game`" -executeMethod OplooBuild.Generate -logFile `"$PWD\Build\scene.log`""
if ($scene.ExitCode) { throw 'Check Build/scene.log' }
```

[Build and test the player](../Game/README.md) after regeneration. Open [the village preview](Oploo-preview.html) locally after running the graphics smoke test. Use **Hide names** to check landmark recognition.

## Data sources

Aerial imagery from PDOK, 2026. Projected building outlines derived from [© 3DBAG by tudelft3d and 3DGI](https://docs.3dbag.nl/en/copyright/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

Survey/bgt.json holds the wider survey in RD New coordinates. The [BGT](https://api.pdok.nl/kadaster/bgt/ogc/v1?f=html) is released under CC0. The optional fetch_bgt.py script replaces the snapshot with the latest data for the current crop. Skip that step to reproduce the checked-in version. streets.py clips geometry to the pilot and seeds plants deterministically. materials.py produces original repeating material patterns and cloud noise.

## Dusk and surface credits

The brick is drawn by `tools/make_brick.py`. The [surface credits](../Game/Assets/Oploo/Surfaces/CREDITS.md) list the Poly Haven sources and licences. [The download script](../tools/fetch_surfaces.py) fetches 2K textures. [SurfaceBake](../Game/Assets/Oploo/Editor/SurfaceBake.cs) packs smoothness into the mask alpha channel.

Dusk adds animated fire and smoke, patio lights, mist and stylised wet patches with simulated highlights. The effects have no colliders. Press T in exploration to compare daylight and dusk.

## Asset tools

- [Weapons, the crate and the pack](../tools/weapons/build_weapons.py) and the [gloved hands](../tools/weapons/build_hands.py) export to `Game/Assets/Oploo/Resources/Arms`. Run `python tools/weapons/build_weapons.py [name]` with the `bpy` module installed after editing the parts.
- [Characters](../tools/characters/README.md) export to `Game/Assets/Oploo/Resources/Hollow`. That page lists their sources and licences.
- The [outside of Sint Matthias](../tools/church/build_church.py) and the [Sacred Heart statue](../tools/church/build_statue.py) export to `Game/Assets/Oploo/Resources/Church`. Both follow photographs. The statue starts from the CC0 body listed with the characters and needs the same sources. `ChurchExterior` draws them and removes the old tower dressing from the baked scene.
- [Street props](../tools/make_props.py) and [foliage](../tools/make_leaves.py) have separate generators.
- The [roof tiles](../tools/make_house_tiles.py) of the starting house are drawn by a script.
- [Audio credits](../Game/Assets/Oploo/Resources/Audio/CREDITS.md) accompany the source assets.
- The UI uses Barlow and Barlow Condensed under the [SIL Open Font License](../Game/Assets/Oploo/Resources/OFL.txt). The place-name signs use a modified Overpass Bold under the [same licence](../Game/Assets/Oploo/Resources/SignLettering-OFL.txt).
- The villagers and survivors are changed [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) avatars under the [MIT licence](../Game/Assets/Oploo/Resources/Hollow/Rocketbox-LICENSE.txt). See [character sources](../tools/characters/README.md).
