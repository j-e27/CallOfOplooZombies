# Call of Oploo Zombies — realism upgrade plan

> Historical document. For the current project, see [development](../../Game/README.md) and [player instructions](../../Survival-guide.md).

> Combat update added recoil, sustained spread, weapon fire modes, penetration, impact-based explosions, animated hit zones, crawlers, handling delays, frag grenades, noise lures, crouching, jumping and diving. See the [survival guide](../../Survival-guide.md) for controls.

Audience: the implementing agent (lead) and its subagents. Written 2026-12-17 against
HEAD `3cb6baf` (working tree then carried ~100 uncommitted files from the previous session — see Phase 0).

Goal: make the game read as a *grounded, dusk-soaked zombie horror* (Black Ops II / Treyarch tone) instead of a
clean low-poly blockout. Workstreams cover textures, materials, shaders, lighting/post, particles, animation,
audio, and the geometry that shows through every frame (weapons, zombies, graves, foliage, wrecks).

---

## 0. How to use this document

1. Read §1 (baseline), §2 (rules), then **only your own WS section** in §3.
2. Every workstream lists **Owns** (files you may edit) and **Do not touch** (someone else's). Respect that
   literally — all subagents share one working tree and Unity compiles all-or-nothing (§2.4).
3. A change only counts when the **gates** in §5 have run on a build that contains it and the named captures
   were inspected. "It compiles" is not done.
4. Record progress by ticking the checkboxes in §3 and appending to the **Change log** at the bottom of this file.
5. Open design choices for the user are in §7 — do not silently decide those.

Required reading for every agent: skills `oploo-zombies`, `unity-workflow`, `unity-shader-scene`
(+ `parallel-agent-coordination`, `blender:blender` where relevant). They hold the verified build/publish
commands, gotchas and Blender setup.

---

## 1. Verified baseline

### 1.1 How anything gets into the game

| Layer | Where | Notes |
|---|---|---|
| Static world | `Game/Assets/Oploo/Editor/*.cs` → `OplooBuild.Generate()` writes `Game/Assets/Scenes/Oploo.unity` | Procedural. **Hand edits to the scene are lost** on regenerate; all scene changes are code. Dressing is batched per material into combined meshes (`VillageDetails.cs` `details`/`Batch`). |
| Materials | `Game/Assets/Oploo/*.mat` (53), created/edited by `OplooBuild.Paint()` and `Editor/SurfaceBake.cs` | 19 textured from 7 Poly Haven sets; ~30 are flat colour. |
| Runtime props/characters | `WatchView.cs`, `GearView.cs`, `SupplyView.cs`, `RewardView.cs`, `Hollow.cs`, `Aftermath.cs`, `Rainfall.cs` | Built from primitives + `WeatheredMesh` atlases at `Switch(Mode.Survive)`. |
| Weapons | `tools/make_guns.py` (Blender 5.3.1 headless) → `Game/Assets/Resources/Weapons/<key>.obj` | 12 guns, 4 `usemtl` groups (metal, wood, brass, glow) mapped in `GearView.Mount()` to 4 shared materials. |
| Zombie head | `extract_hollow_head.py` → `Resources/HollowHead.bytes` (MakeHuman hm08, CC0) | Plain float mesh, face UVs painted into the last atlas tile. |
| Shaders | `Oploo/OplooSky.shader`, `Oploo/Resources/{OplooAir,OplooFlood,OplooBeacon,OplooSign,HollowEyes}.shader` | Hand-written URP HLSL, no Shader Graph. |
| Lighting/tod | `VillageWalk.ApplyLight(dusk)` + `OplooBuild.Generate` (sun, ambient, fog) + `Rainfall` (post Volume, lamps) | Single blend scalar `dusk` 0..1, also global `_OplooDusk`. |
| Simulation | `NightWatch.cs` (balance, spawns, damage), `Rewards.cs`, `SupplyPoints.cs`, `MillPower.cs` | **Frozen** for this plan except for clearly marked read-only display fields (WS-5). |

Runtime code is split over `partial class WatchView` / `partial class VillageWalk` (several files each).
**Extend with new partial files instead of editing shared bodies.**

### 1.2 Rendering stack facts (verified)

- Unity **6000.7.0f1**, URP **17.7.0**, renderer `Assets/Settings/PC_Renderer.asset`: **Forward+** (`m_RenderingMode: 2`),
  SSAO renderer feature on (intensity 0.4, radius 0.3, `Source: 1`), native render pass. `PC_RPAsset`:
  HDR on, **MSAA 1 (off)**, renderScale 1, depth + opaque textures required, main light shadows 2048 / 4 cascades,
  shadow distance 50 (RP) but **40 in `QualitySettings.asset`** (PC and Mobile), additional lights 4/object (Forward+ lifts the
  per-camera limit), additional-light shadows supported (2048 atlas, tiers 256/512/1024), light cookies on,
  light layers on, GPU resident drawer off. `CurrentQuality: 1` (PC), `antiAliasing: 0`, `vSyncCount: 0`.
- Camera additional data does not exist in the scene → antialiasing mode **None**.
- `RenderSettings`: Trilight ambient, Linear fog 95→320 m, skybox reflections (`m_DefaultReflectionMode: 0`),
  skybox = `OplooSky.mat`. No baked GI, no light probes, no reflection probes, no decals.
- Surface textures imported at up to 2048 px with **`aniso: 1`** (no anisotropic filtering).
- Runtime Volume (`Rainfall` ctor, `Rainfall.cs:10-22`): Bloom 0.24 / threshold 1.02, Vignette 0.21,
  ColorAdjustments contrast +7 / saturation −9; `volume.weight = dusk` (nothing in daylight). No tonemapping override.
- `Rainfall.Pool()` and `Aftermath` lights never set `shadows` → **no runtime lamp casts shadows**.
- **No `ParticleSystem`, no `Animator`/`AnimationClip`, no NavMesh, no decals in the project.**
- Headroom (`-oplooBenchmark` / `-oplooCombatPerf` logs on RX 6900 XT, 2560×1440 offscreen):
  daylight walk **~850 fps avg / 1.9 ms p99**; round-10 combat (peak 14 walkers) **393 fps**. Plenty of budget.

### 1.3 Audit: what currently breaks realism

| # | Finding | Seen in | Root cause / where | WS |
|---|---|---|---|---|
| F1 | Weapons are boxy slabs with no bevels, sights, trigger guards or hands; flat 128 px mottled atlas; no normal/roughness; tiny amber sphere as muzzle flash | `Aim.png`, `RoundFive.png`, `KitchenDusk.png`, `Wide.png`, `Convoy.png` | `tools/make_guns.py`; `GearView.Mount()` / `BuildGear()` (palette `WeatheredMesh.Finish`); `WatchView.cs:129-143` (blaster, `flash`), L230-252 (pose/kick) | WS-4 |
| F2 | Weapon motion is sine bob + `kick` from cooldown; ADS is a position lerp; no inertia, spring recoil, switch raise, reload motion, shell/smoke | code | `WatchView.cs` `Draw()` ~L223-252 | WS-4 |
| F3 | Zombies: every outfit/weapon/debris material is the same 512² 16-tile Perlin-blotch atlas (128 px/tile); face is hard-coded ellipse sockets in the last tile; eyes are full 12×10 cm additive HDR quads (1.7, 2.1, 2.4) → neon goggles; spindly arms, spike fingers, mostly 1-bone weights | `Infected.png`, `Wide.png`, `Aim.png` | `WeatheredMesh.Finish()` L7-76, `Hollow.Wardrobe` L6-22, `Hollow` ctor L33+, `HollowEyes.shader` | WS-5 |
| F4 | Zombie locomotion is pure kinematic sin/cos: stride amplitude fixed per type (feet slide/float), arms never aim at the player, attack = one forward swipe, death = rigid 96° tilt + sink, no look-at, no idle | code + any capture | `Hollow.Pose()` L177-225; `NightWatch.Walker.Stride/Stumble` | WS-5 |
| F5 | Interior plaster/wainscot are the blotchy atlas scaled over metres → looks like grey marble smoke; identical to zombie/weapon texture | `Wide.png`, `KitchenDusk.png`, `Aim.png` | `WeatheredMesh.Finish` reused; flat `Paint` colours | WS-1 |
| F6 | 28 of 52 materials (53 minus the skybox) are flat colour, `_Smoothness .08`, no texture/normal. Exact list: `Amber Board Brass Bronze Charcoal Coat Couch Door Fabric Frame Glass Gold Graphite Ink Ivory Kerb Limestone Linen MillGreen MillRed Pane Render Rug Sill SlateTrim Soil Water WindowGlass` (`Amber`/`Glow` are emissive by design; the rest are unfinished) | `GravesSouth.png` (white boxes), `Convoy.png` (van), `Nave.png` | `OplooBuild.Paint()`; `SurfaceBake.FinishSurfaces()` only covers the 7 Poly Haven sets (19 mats) | WS-1 |
| F7 | 5 materials get a diffuse only, no normal/smoothness: `Copper` (Roofing.png), `Plinth` (Brickwork.png), `Leaf`/`Hedge` (Foliage.png), `Survey` (aerial, fine); tree trunks/branches use `Timber` (wood-floor set) | `Garden.png`, `DayBreak.png` | `VillageDetails.cs:281-288` `Texture(...)`; `Plant()` → `Octagon("Timber", …)` | WS-6 / WS-1 |
| F8 | Foliage = faceted 8×4 sphere blobs (`Crown`), hedges = blobs, flowers = coloured spheres; no wind, no translucency | `Garden.png`, `DayBreak.png`, `RoundFive.png` | `VillageDetails.cs:117-175` | WS-6 |
| F9 | "Abandoned vehicle" is 3 boxes on flat disc wheels; fence panels are huge flat planes | `Convoy.png` | `Editor/StreetWrecks.cs` | WS-6 |
| F10 | No particle systems at all. Effects are `OplooAir` mesh quads (`Rainfall.cs`: puddles, smoke columns, cartoon flames, glow sprites, mist) and 440 drifting cinder quads (`Aftermath.cs:Count=440`) that are **visible indoors** | `Convoy.png` (flame), `Nave.png`/`Aim.png`/`Wide.png` (specks indoors) | `Rainfall.cs`, `Aftermath.cs:135-163`, `OplooAir.shader` | WS-3, WS-7 |
| F11 | Lamps never cast shadows; no GI; day ambient trilight 0.78/0.69/0.52 with sun 1.62 gives flat daylight | `DayBreak.png`, `Wide.png` | `Rainfall.Pool()`, `Aftermath` lights, `VillageWalk.ApplyLight()` L245-259 | WS-2 |
| F12 | No AA; no tonemapping override; no per-period grade; night sky has no moon/stars; aniso off on all tiling surfaces | `DayBreak.png` edges; `RoundFive.png` sky | `PC_RPAsset`, `QualitySettings.asset`, `OplooSky.shader`, `*.jpg.meta` | WS-2, WS-1 |
| F13 | Every sound is synthesised by `WatchView.Tone()` (decaying sine + noise); no ambience bed, no reverb, one recipe per gun, 12-voice pool | code | `WatchView.cs:54-76`; `GearView.BuildGear` voices; `PlayNearby` | WS-8 |
| F14 | Mill-race water is procedural colour only (no refraction/foam/normals); `Water.mat` flat | `OplooFlood.shader` | WS-3 |

### 1.4 Performance envelope

| Measure | Baseline | Budget for this work (must hold at every wave) |
|---|---|---|
| `-oplooBenchmark -oplooQuick` avg FPS (1440p offscreen, day, solo) | ~850 | **≥ 400** (low1 ≥ 200) |
| `-oplooSurvivalTest -oplooCombatPerf` combat FPS (1440p, round 10) | 393 | **≥ 200** |
| Startup (`Switch(Mode.Survive)` first call) | not measured — measure in Phase 0 | ≤ +150 ms over baseline |

---

## 2. Rules of engagement

### 2.1 What "more realistic" means here
- Grounded Treyarch-style horror: wet, warm-lit dusk village; worn PBR surfaces; muzzle smoke and blood;
  zombies that look human-turned, not glowing-eyed robots. No neon HDR colours except diegetic lamps/drops,
  and those stay moderate. Daylight is soft but contrasty (ACES), never washed out.
- The village must still be recognisable and readable at night; HUD and gameplay timing are untouched.

### 2.2 Asset rules
- CC0 only: Poly Haven (already used), in-repo generated art, or user's own work. No paid/attributed-only assets.
- Guns stay Blender-generated by `tools/make_guns.py` (user preference in `oploo-zombies` skill) — do not download gun meshes.
- **Audio recordings are a user decision (§7, D2).** Default until answered: everything synthesised in code.
- Every new Poly Haven set is fetched by script and recorded (asset id + URL + licence) in
  `Game/Assets/Oploo/Surfaces/CREDITS.md`. Poly Haven API (verified 2026-12-17):
  `GET https://api.polyhaven.com/files/<id>` → keys `Diffuse`, `nor_gl`, `Rough`, `arm`, `Displacement`;
  `[size]["jpg"]["url"]` with sizes `1k|2k|4k`. Pick `2k` jpg for tiling surfaces (matches current 2048 import).
- Preserve every `.meta`. New assets get their `.meta` from a Unity import run (the first build after adding
  files); never hand-write GUIDs, never regenerate unrelated metadata.

### 2.3 Frozen files (nobody edits without the lead's explicit say-so)
`Game/Assets/Oploo/Gameplay/NightWatch.cs` (except the read-only display fields in WS-5), `Gear.cs`, `Rewards.cs`,
`SupplyPoints.cs`, `MillPower.cs`, `HousePaths.cs`, `VillageMap.cs`, `PorchDoor.cs`, `OplooBindings.cs`,
`NightWatchPlayer.cs` (test harness & HUD), `VillageWalk.cs` **except** WS-2, `Editor/OplooBuild.cs` **except** WS-2.
Never renumber `NightWatch.Sites[]`, `Gear.Catalogue[]` order or the 4 weapon submesh order.

### 2.4 Coordination protocol (one working tree, Unity compiles all-or-nothing)
- **File ownership matrix** is in each WS header and summarised in §4.3. A subagent that needs a change in
  someone else's file writes a note to the lead in its final report; it does not edit the file.
- New code goes into **new files** (`WatchView.Fx.cs`, `Grade.cs`, `SoundBank.cs`, `Fx.cs`, `Rain.cs`, shaders,
  `.mat`/texture assets, `tools/fetch_surfaces.py`) or new `partial` members. Only the owner edits existing bodies.
- **Builds are serialised** by the lead only. Subagents do not run Unity. They must keep the tree compiling:
  before reporting, re-read their diff for API misuse against the exact Unity/URP 17.7 API, and state in the report
  that they did not build (lead builds at integration).
  If the lead delegates a build, take an atomic lock first: `mkdir Build/.build.lock` (fails if held) and
  `rmdir` it afterwards; never start a build while another Unity process runs (`tasklist | grep -i unity`).
- One agent per file at a time. If two WSs want the same file, the lead sequences them (see §4.2 waves).
- `git`: the lead stages per-WS file lists only. Never `git add -A`. The tree already carries someone else's work.

### 2.5 Art-direction guardrails per system
- Keep the HUD (`NightOverlay.cs`) and the sign system (`RewardView.Sign` / `OplooSign.shader`, `Drape(label)`) as-is.
- All 3D labels must keep `Drape(...)` (else they show through walls).
- Do not touch the House interior layout, the path grid, spawn points or collision volumes (`HousePaths`).
  New static dressing has **no colliders** (existing rule) and must stay out of walkable envelopes (`DressedVillage`
  pattern: `details` batches).
- Particle/shader work must not allocate per frame (pool everything created at runtime).

---

## 3. Workstreams

Each WS: **Mission · Owns · Tasks · Acceptance**. Estimates are relative sizing (S/M/L), not hours.

### WS-1 — Surface & texture pipeline (M) — *foundation; do first* 

**Mission:** no flat or blotchy-looking surface anywhere; every tiling material has diffuse + normal + smoothness,
correct filtering, honest scale.

**Owns:** `materials.py`, `Editor/SurfaceBake.cs`, `WeatheredMesh.cs`, `Game/Assets/Oploo/Surfaces/*`,
`Game/Assets/Oploo/*.mat` (except those WS-4/WS-6 allocate to new sets), new `tools/fetch_surfaces.py`,
new `tools/bake_atlases` if used.
**Do not touch:** any runtime draw code apart from `WeatheredMesh.cs` (keep its public API compatible:
`Finish(Material source, string[] colours, float smooth, float wear=1, int villager=-1)`, `Loft`, `Oval`, `Eye`, `Head`,
`FinishMesh`, `bone`, `pivot`, `rotation`, `roundness`). Consumers WS-4 (weapons) and WS-5 (zombies) pass their own
palettes/tiles with no code change.

**Facts to start from:** `SurfaceBake.FinishSurfaces()` (L11-63) wires `Surfaces/<set>_{Diffuse.jpg, nor_gl.jpg, Rough.jpg,
Smooth.png}` into URP/Lit (`_BumpMap` + `_BumpScale`, `_MetallicGlossMap` = packed PNG with R=0,G=0,B=0,A=1-rough,
`_Smoothness`, keywords `_NORMALMAP`, `_METALLICSPECGLOSSMAP`). `WeatheredMesh.Finish` makes a 512² RGBA atlas of
16 tiles (128 px each) at runtime with `System.Random(77)`.

**Tasks**
- [x] **T1.1 Anisotropic filtering.** In `SurfaceBake.FinishSurfaces()` (and for the new sets) set
  `TextureImporter.anisoLevel = 8` and save/reimport for every diffuse/normal/mask under `Surfaces/`, plus the
  atlas PNGs (`Brickwork`, `Roofing`, `Foliage`, `Paving`, `Slabs`, `Grain`, `Lawn`). Fixes stretched ground at
  grazing angles (F12). Keep `maxTextureSize` 2048.
- [x] **T1.2 New CC0 surface sets.** Write `tools/fetch_surfaces.py` (stdlib `urllib`, idempotent, skips existing
  files, writes CREDITS.md) and add sets in `SurfaceBake.FinishSurfaces()` via `Apply(set, repeat, relief, sheen, …)`.
  Suggested ids (verified to exist on Poly Haven):
  | Purpose | Set id | Wires to (tint) |
  |---|---|---|
  | interior plaster / limewash | `worn_plaster_wall` (or `plastered_wall` day variants) | `Render` (warm off-white), plus a new `Plaster` set for House rooms |
  | damp/mossy plaster for mill & garden walls | `worn_mossy_plasterwall` | `MillBase` alt or new `MillPlaster` |
  | grave stone / church masonry | `granite_tile` or `worn_rock_natural_01` | `Limestone` (grey 0.82), `Sill`, `Frame` |
  | timber beams, doors, boards, pickets | `brown_planks_05` / `weathered_peeling_timber` | `Timber` (beam), `Door`, `Board`, `SlateTrim` |
  | bark for trunks/branches | `bark_brown_02` | new `Bark` (WS-6 swaps `Octagon("Timber")` → `"Bark"`) |
  | metal plate / rust for cordons, wrecks, bins | `metal_plate`, `rusty_metal_02` | `Graphite`, `Charcoal` (+ metallic flag) |
  | soil / bare earth | `dirt_floor` or `brown_mud_02` | `Soil` |
  | clay roof tiles (red) | `clay_roof_tiles_02` | `Tile` (replaces grey-tile-tinted-orange) |
  | cobbles (church yard / mill) | `cobblestone_floor_08` | new `Cobble` (WS-6 assigns) |
  | soft goods (curtains, sofa, rugs) | `denim_fabric_03`, `brown_leather` | `Couch`, `Fabric`, `Linen`, `Rug` |
  Keep each existing tint via `Apply`'s `name/tint` argument. Extend `Apply` with an optional `metal` factor:
  for metals read Poly Haven `arm` jpg and pack `_MetallicGlossMap` R = arm.B (metal), A = 1 − rough (G is unused).
- [x] **T1.3 Rebuild `WeatheredMesh.Finish` art, not just resolution.**
  - 1024² atlas (256 px tiles) with 8 px inset padding; keep determinism (`Random(77)`).
  - Cut the blotch contrast: replace `tone = .58 + .53*patch + .32*speck + …` + dark-brown patch lerp with
    (a) a low-contrast large tonal drift, (b) tile-specific micro structure (cloth weave for tiles 5/7/14, skin pores
    for the face tile, brushed/patina streaks for metal tiles 0/1/3), (c) edge darkening + dirt gradient in tile-local
    V for garments, (d) a small set of per-tile blood/grime masks that only `villager>=0` uses.
  - Generate a matching `_BumpMap` (from the same height field: `Texture2D` with `TextureFormat.RGBA32`, linear,
    mark `_NORMALMAP`) and a per-tile `_MetallicGlossMap`-style smoothness map so cloth is matte and metal is not.
    Set them on the returned material; keep the signature.
  - Measure the cost of `Finish()` once with a `Stopwatch` and log `OPLOO atlas ms=…`; if a full wardrobe
    (3 outfits) + patina + debris exceeds ~120 ms at startup, bake the atlases to `.asset` textures in
    `SurfaceBake` (editor) and `Resources.Load` them.
- [x] **T1.4 Flat-colour cleanup.** Every material in `Paint()` that stays flat must be intentional (emissive: `Amber`/glow
  variants; transparent: `Pane`, `WindowGlass`). The remaining flat ones get either a SurfaceBake set (T1.2) or a cheap
  256² procedural noise+grain texture generated in `OplooBuild` (albedo + normal, real smoothness) so nothing is a pure
  colour with `_Smoothness .08`: `Limestone Render Soil Door Board Frame Kerb Sill MillGreen MillRed SlateTrim Brass Gold
  Bronze Ivory Charcoal Graphite Ink Coat Fabric Couch Linen Rug`. Also add PBR maps to the 5 diffuse-only materials
  `Copper Plinth Leaf Hedge` (and leave `Survey` alone).
- [x] **T1.5 Glass & water materials.** Give `Glass`/`WindowGlass` a smudge/rain-streak roughness variation and
  fresnel-friendly smoothness (0.82 already); `Water` gets the WS-3 flood material (coordinate: WS-3 owns shader, WS-1
  owns the `.mat`).

**Acceptance**
- Re-run `Generate`→`Build`→test; inspect `KitchenDusk.png`, `Aim.png`, `GravesSouth.png`, `Patio.png`, `Nave.png`,
  `DayBreak.png`, `Garden.png`: no untextured colour blocks, no visible tiling inside 6 m, plaster reads as plaster
  (not marble blotches), ground stays sharp to the horizon.
- Log line `OPLOO atlas ms=…` present and ≤ 120 ms.
- Benchmark unchanged within 5 %; `Survival passed=True`.

---

### WS-2 — Lighting, sky, post-process, quality settings (M)

**Mission:** one coherent grade per time of day, a real night sky, shadows where they sell the scene, anti-aliasing on,
and no more flat daylight.

**Owns:** `VillageWalk.cs` (`ApplyLight`, `SetLight`, `FadeRoundLight`, `Init` args), `Editor/OplooBuild.cs`
(defaults for sun/ambient/fog/sky), `OplooSky.shader`, `OplooSky.mat`, `Game/Assets/Settings/PC_RPAsset.asset`,
`PC_Renderer.asset`, `Game/ProjectSettings/QualitySettings.asset`, new `Grade.cs` (+ `OplooGradeProfile.asset` if used).
**Do not touch:** `Rainfall.cs`, `Aftermath.cs` (WS-3 — they hold runtime lamps and the old Volume; coordinate: WS-2
creates the new global volume in `Grade.cs`, WS-3 removes/empties the old one in `Rainfall` and the lead switches both at once).

**Facts:** see §1.2. `ApplyLight(dusk)` L245-259 sets fog distances/colours, ambient trilight, sun rotation/colour/intensity,
`_OplooDusk`, and fades `lamps` (scene "Porch light" sources, 2.45 × dusk). `Rainfall.Animate` drives the old Volume weight
and the pool-lamp flicker using its own `Dusk` copy. Day default: sun Euler(52,−40,0) intensity 1.62 colour (1,.95,.86),
ambient 0.78/.69/.52, fog (.8,.87,.93) 95→320.

**Tasks**
- [x] **T2.1 Tonemapping + grade.** New `Grade.cs` owning a global `Volume` (runtime profile, like `Rainfall` does) with
  `Tonemapping` (ACES), `ColorAdjustments`, `ShadowsMidtonesHighlights` or `SplitToning`, `Bloom`, `Vignette`,
  `FilmGrain` (0.08–0.15), plus `ChromaticAberration`/`LensDistortion` driven only by `state.Hurt`. Two authored profiles
  lerped by `dusk` (and a short-lived "dawn" state already exists — see `DawnSeconds=.65`, `DuskSeconds=3`):
  day: sun-warm highlights, cool shadows, contrast +12, saturation −8; night: teal shadows / amber highlights
  (matches the existing lamp palette), bloom ~0.35 threshold ~1.0, vignette 0.28. Expose `Grade.Apply(float dusk)` called from `ApplyLight`.
- [x] **T2.2 Sky shader.** Add to `OplooSky.shader`: hash-based stars (fade in with `_OplooDusk`, fade near horizon
  and behind clouds), a moon disc with halo at a fixed direction, dusk horizon gradient tightened, night cloud tint
  warmer near lamps? (no — keep neutral). Keep sun disc/glow for day. No new textures required (hash noise in shader).
- [x] **T2.3 Anti-aliasing.** Set `m_MSAA: 4` in `PC_RPAsset` (Forward+ + Render Graph). If the build shows MSAA is
  ignored, enable `AntialiasingMode.SubpixelMorphologicalAntiAliasing` on the camera's `UniversalAdditionalCameraData`
  in `VillageBenchmark`/`VillageWalk` init (`camera.GetUniversalAdditionalCameraData().antialiasing = …`) and leave MSAA 1.
  Verify in a capture at 1600×900 (fence bars, roof lines).
- [x] **T2.4 Shadows.** Raise `QualitySettings` shadow distance to 60–70 (RP asset already 50 → set both equal).
  Add a small **shadow pool** in `Grade.cs`: each frame (or every 0.25 s) the 2–4 nearest lamp lights get
  `LightShadows.Soft`, `shadowStrength ≈ .8`, and the previous ones are reset to `None`. Budget: URP additional
  light shadow atlas 2048 handles ~4 lights at 512. Source of lights: `Rainfall.lamps` (expose `IReadOnlyList<Light>`)
  and the 5 "Porch light" objects found in `VillageWalk.Init` (`lamps` field).
- [x] **T2.5 Daylight balance.** Day: sun 2.0–2.3, ambient trilight ~0.55–0.62 (cooler sky, warmer ground), fog start ~120.
  Verify against `Garden.png`/`DayBreak.png`: the gable and eaves should throw readable shadows on the forecourt.
- [x] **T2.6 vSync/frame pacing.** Leave `vSyncCount: 0` in project settings but note the option; do not change
  `targetFrameRate` handling used by the benchmark.

**Acceptance**
- Captures (same names, re-shot): `DuskMid.png`, `NextNight.png`, `DawnMid.png`, `DayBreak.png`, `RoundFive.png`,
  `Watch.png`, `Nave.png` — night sky has stars and a moon; day has contrast and cast shadows; no aliasing on fence/roof
  edges at 1600×900; lamps near the player throw soft shadows (check `Patio.png`-like view via test captures).
- FPS: combat ≥ 200, benchmark ≥ 400.
- `Survival passed=True` (do not change intervals; only `ApplyLight`'s colours/values).

---

### WS-3 — Atmosphere FX: rain, fog, fire, embers, water (M)

**Mission:** weather that doesn't contradict itself: fire and smoke only where there is fire, embers only near fires,
fireflies only outdoors at night, optional drizzle, real mist, better water.

**Owns:** `Rainfall.cs`, `Aftermath.cs`, `OplooAir.shader`, `OplooFlood.shader`, new `Rain.cs`, `Water.mat` assignment
(WS-1 owns the texture set), new shader files if needed.
**Do not touch:** `VillageWalk.cs`, `OplooSky.shader` (WS-2), `WatchView*.cs` (WS-4), `Hollow.cs` (WS-5).
Coordinate the old Volume hand-off with WS-2 (both switched in one integration build).

**Facts:** `Rainfall` builds one combined mesh of quads, each tagged `(w, h, kind, seed)`: kind 0 puddle
(38 quads along Grotestraat + 3 in mill), kind 1 smoke column (11 stacked quads + glow per fire), kind 2 flame
(7 wisps per fire), kind 3 light glow sprite (lamps, cable bulbs), kind 4 mist band (13 quads). Fire positions:
(−1.94,1.11,−20.56), (15.7,1.1,−31.85), (8.76,1.08,55.76) with warm `Pool` lights. `Aftermath` holds the debris mesh,
3 fire lights, and 440 cinder quads animated in a 12 m (4 m indoor) box around the camera (`Animate`). Both toggle with
`Aftermath.Show(evening)` / `SetLight` — dusk only.

**Tasks**
- [x] **T3.1 Soft particles.** In `OplooAir.shader` (URP `SampleSceneDepth` + `LinearEyeDepth` from
  `DeclareDepthTexture.hlsl`) fade alpha by scene-depth difference for smoke/flame/mist kinds so they stop intersecting
  geometry with hard edges. Depth texture is already required by the RP asset. Cheap: 1 texture sample.
- [x] **T3.2 Embers/fireflies discipline.** `Aftermath`: drop `Count` 440 → ~90 fire embers spawned in a small volume
  above each of the 3 fires + ~110 fireflies only in garden/graveyard/lawn at night with blinking (0.5–1.8 s), slow
  noise drift, 2–4 mm apparent size at 3–6 m. Never indoors: translate the existing `i<120` indoor split into explicit
  exclusion boxes (House interior approx x 9.6–18.9, z −20.6…−15.4, y < 4; Church nave; Mill ground floor) — check
  `Editor/House.cs`/`ChurchRooms.cs`/`MillInterior.cs` bounds and keep them as constants with a comment. Fixes the
  specks in `Nave.png`, `Wide.png`, `Aim.png`.
- [x] **T3.3 Fire upgrade.** (landed as: other session's `Flames.cs` flame cards + embers replaced the baked kind-2 wisps; WS-3 rebuilt kind-2 as scrolling-noise flame + sparks; no ParticleSystem/flipbook) Replace the 7 slanted flame wisps with either a `ParticleSystem` (flipbook atlas generated
  in `Fx`-style code: 4×4 noise flame frames stretched billboard, additive HDR ~2.5, life 0.35–0.6 s, 40/s) or a better
  `OplooAir` kind-2 (two scrolling noise layers, licks, base heat). Add spark particles (gravity −0.2, noise) and a lit
  smoke plume using the pool light for tint. Keep the 3 `Pool` lights and their flicker (`Rainfall.Animate` L102-110).
- [x] **T3.4 Mist.** Height mist cards in the graveyard, mill pond bank and church yard: soft-particle quads with slow
  world-space noise drift + fade with distance; alpha scaled by dusk. Use the existing kind 4 path but keep it out of
  building interiors.
- [ ] **T3.5 Drizzle (conditional on §7 D1).** New `Rain.cs`, toggled by a `-oplooRain`/setting: camera-following pool of
  ~2500 stretched-billboard streak particles (9–11 m/s, ~8° wind, 0.35 m quads) or a `OplooAir` kind-5 cylinder; splash
  rings spawned on the existing puddle quads only (shader: animated ring noise), buildings excluded by sampling rain
  against the ground plane only. Wet look while raining: multiply `_Smoothness` up on `Asphalt/Footway/Drive/Pavers/Cycle`
  and darken their colour 10–15 % (material property tweak from `Rain`). **If D1 = no rain, do not implement.**
- [x] **T3.6 Water.** `OplooFlood.shader`: refracted opaque texture sample (`_CameraOpaqueTexture` via
  `DeclareOpaqueTexture.hlsl`, offset by a cheap normal from the ripple gradient) with a depth-based edge foam term,
  fresnel sky tint, sun glint, and a flow direction along the mill race. Assign to `Water.mat` (WS-1 keeps it textured).
- [x] **T3.7 Removal of the old Volume.** Once `Grade` (WS-2) exists, delete the `Volume` creation from `Rainfall` ctor
  and move the pool-lamp flicker calls it drives (`Rainfall.Animate`) unchanged.

**Acceptance**
- `Nave.png` and `Wide.png` free of indoor specks; `Convoy.png` flame reads as fire with sparks/smoke; garden at night
  shows fireflies only outdoors; mist visible in `Graveyard`/`MillApproach`-style captures.
- Combat ≥ 200 fps; `Survival passed=True`.

---

### WS-4 — Weapons & first-person view model (L) — *highest visibility per frame*

**Mission:** guns stop being blocks. Proper silhouettes and materials, gloved hands, spring recoil, real ADS,
muzzle flash as an event.

**Owns:** `tools/make_guns.py`, `Game/Assets/Resources/Weapons/*` (+ new split OBJs), `GearView.cs`, `WatchView.cs`
(the `Draw()` view-model part, `Paint`, ctor weapon/boot shapes), new `WatchView.ViewModel.cs`,
new `OplooGun.shader` (optional), weapon materials in `Oploo/` (`patina` etc. — replace `WeatheredMesh` patina call
with dedicated gun materials; WS-1 owns `WeatheredMesh.cs` itself), `OplooBuild.Player` is WS-2's file — if the hidden first-person body needs a change, request it via the lead.
**Do not touch:** `Gear.cs` (stats/names frozen). Per-gun **visual** offsets live in `GearView` (indexed like `Catalogue`).

**Facts:** `make_guns.py` builds each gun with a `Build` helper (box/cyl/prism primitives in "blaster units", muzzle +Z,
up +Y), `detail(name, b)` adds serrations/ports/scope/belt links, `scale_z` normalises, export writes 4 `usemtl` groups in
order OplooMetal, OplooWood, OplooBrass, OplooGlow. `GearView.Mount()` loads `Resources/Weapons/<key>`, rotates
`Euler(0,180,0)`, scales .88, offsets (0,−.004,.07), assigns `[patina, wood, brass, accent]`, computes `muzzles[i]`
from bounds. Parent `blaster` scale .36. Pose in `WatchView.Draw()`: resting `Lerp((.177,−.151,.516), (0,−.081,.568), aim)`,
sway `(.012 sin, .009 sin2)` × `bob`, kick from `Cooldown/FireDelay`, `dip = sin(π·Reload/ReloadDuration)`,
`flash.SetActive(kick>.7)`.

**Tasks — geometry**
- [x] **T4.1 Bevels & normals.** Add a bevel pass (Blender bevel modifier, width ~0.004–0.008 units, 2 segments, angle
  limit 30°) + weighted normals in `Build`/`make()`; verify face counts (`GUN <key>: N faces` log) stay sane
  (< ~6k tris each; 12 guns in memory at once only as skins, one active).
- [x] **T4.2 Parts per gun.** Trigger + trigger guard (real opening), slide/bolt with serrations, rear notch + front post
  sights, magazine with baseplate, hammer/selector, rails/handguard vents, stock details, sling loops. Each gun must
  read correctly by silhouette at 1.5 m. Fix known weak ones first: `op12`, `spark`, `k12`, `vespers`.
- [ ] **T4.3 Split moving parts (optional, if cheap).** Export `<key>_slide.obj` (and `_mag`/`_pump`) as separate
  OBJs in the same 4-group material layout; `Mount()` parents them under the skin and records their transforms in a
  `GunRig` struct for the animation pass. Blowback slide travel ≈ 0.03–0.05 units; shotgun pump; bolt cycle for DSR-50.
- [x] **T4.4 Hands.** Two simple gloved arm meshes (lofted forearm + palm + 3–4 finger segments) built procedurally in
  `WatchView.ViewModel.cs` or as OBJ from `make_guns.py`; right hand wraps the grip, left supports the fore-end /
  magazine. Sleeve material = existing `boots`/`trim` coat palette; dark leather glove. They must not clip through
  walls at the video camera near plane (nearClip .04–.045).
- [x] **T4.5 Gun materials.** Replace the 128 px patina atlas for weapons with a dedicated 1024² atlas
  (blued steel, parkerized, worn aluminium, walnut, brass) with normal + smoothness maps; wood = Poly Haven
  `american_walnut_veneer` (2k, tinted) or the grain painted into the atlas; brass cartridge parts kept bright.
  Optional `OplooGun.shader` (URP Lit pass + curvature-based edge wear from a vertex colour attribute) only if the
  atlas alone looks flat in the capture.

**Tasks — animation (only after T4.1-4.4 landed)**
- [x] **T4.6 Spring view model.** Replace sway/kick math in new `WatchView.ViewModel.cs` with a critically damped
  spring state (pos + rot) driven by impulses: per-class recoil (pistol snap ~0.35/3°, SMG ~0.25/2°, shotgun ~0.9/6°,
  sniper ~1.2/8°), pitch kick with return-to-zero, camera kick handled where `NightWatch` already signals shots
  (`state.Shots`), camera yaw/pitch delta inertia lag (use `view.transform.rotation` delta), breathing idle, bob synced
  to `phase`. Expose `ViewModel.Update(state, aim, dt)` called from `Draw()`.
- [x] **T4.7 ADS per gun.** Blend to a per-gun `AimOffset`/`AimRotation` so the iron sights/front post line up with the
  screen centre (tune in captures, store table in `GearView` by catalogue index); ADS time 0.17 s (keep the
  `AimView` FOV factor .68 in `NightWatchPlayer` — frozen).
- [x] **T4.8 Switch/reload motion.** Lower/raise 0.25 s on `GearIndex` change (hook: the frame a new `skins[i]` is
  activated — currently in `Draw`), reload: dip + roll, mag hand drop/replace timed to `state.Reload`, bolt release on
  reload end; melee slash stays.
- [x] **T4.9 Hook methods for other WSs (must be in the first WS-4 commit).** In a new `WatchView.Hooks.cs` add empty
  methods called from `Draw()`: `FxShot(Vector3 muzzleWorld, bool lastShot)`, `FxHit(bool head, bool killed)`,
  `FxHurt()`, `FxReloadStart()`, `FxMeleeHit()`, plus `public Vector3 MuzzleWorld` and `SoundBank` hooks
  (`OnShot(bool killed)`, `OnReloadEvent(bool done)`). WS-7/WS-8 fill these in Phase 2; nothing else in `WatchView.Draw`
  changes then.
- [x] **T4.10 Muzzle flash v1 (in WS-4, upgraded by WS-7).** Even before WS-7: replace the 6 cm amber sphere with a
  short-lived HDR quad + `Light` pulse in `ViewModel`.

**Acceptance**
- Captures `Aim.png`, `RoundFive.png`, `KitchenDusk.png`, `Convoy.png` show a recognisable firearm with bevel highlights,
  wood/metal distinction, and gloved hands; ADS capture (add `ADS.png` beside `Aim.png` in `NightWatchPlayer`? that file
  is frozen — use existing `Aim.png`, which is already the ADS shot) shows the front post near centre.
- `VerifyUpgrades` still logs `Roster guns=12 ok=True`; `Survival passed=True`; combat fps ≥ 200.
- No hands/gun poking through geometry in `KitchenDusk.png` (tight interior).

---

### WS-5 — Zombies: textures, shader, animation (L) — *second biggest payoff*

**Mission:** human-turned infected with a readable face, subdued glowing eyes, weight-bearing gait, telegraphed
attacks, believable collapses.

**Owns:** `Hollow.cs`, `HollowEyes.shader`, `extract_hollow_head.py` + `Resources/HollowHead.bytes`, new
`HollowAnim.cs` (partial/static helper), the three outfit palettes passed to `WeatheredMesh.Finish`, and **one**
additive change in `NightWatch.cs`: read-only display fields set in `ResolveHit`/`Blast`
(e.g. `public Vector3 LastHitPoint; public bool LastHitHead; public bool LastHitKilled; public float LastHitTime;`).
**Do not touch:** `NightWatch` constants/curves/spawn logic; `WatchView.cs`/`GearView.cs` (WS-4); `WeatheredMesh.cs` (WS-1).

**Facts:** `Hollow.Wardrobe` builds 3 outfits: `WeatheredMesh.Finish(source, 16 colours, .13f, 1, style)`; meshes are baked
once (first `Hollow` with style 0 recursively bakes 1 and 2, `Hollow.cs` ctor end); 29 bones (`spine, head, jaw,
thigh/shin/arm/fore ×2`, root), one weight per vertex except the lower face (jaw blend, `WeatheredMesh.Head`). Head
geometry comes from `HollowHead.bytes`; its UVs are a planar front projection into atlas tile 15 (`u = 448 + x·56`,
`v = 448 + (y−7.26)·43` px at 512) where the face features are painted by ellipses. Eyes: `m.Eye(centre, s)` — 12.2 × 9.9 cm
quads facing forward, additive shader `HollowEyes` (HDR core `(1.7,2.1,2.4)` + halo, fades 21→48 m). `Pose()` reads
`e.Stride` (travel × 2.89 runner / 4.65+0.17·(slot%3) walker), `e.Stumble` (sin¹⁰ of stride × .34), `e.gait` (0..1 smoothed),
`e.swing` (attack timer .84→0), `e.vault`, `e.fall`, `e.age`, `e.critical`, `e.runner`, `e.slot`; body offset already
handles crouch, stumble, vault, rise, fall and sink.

**Tasks — look**
- [x] **T5.1 Eyes.** (partial: `HollowEyes.shader` retuned to subdued pale amber, HDR ~1.05, halo fade 9→24 m; quad size still 12×10 cm) Shrink to ~4.5 × 3.0 cm iris quads recessed in darkened sockets (paint sockets almost black in the
  face tile); `HollowEyes.shader`: HDR scale ~0.8–1.3 instead of 2+; walkers: sickly pale yellow-white `(1.0, .92, .62)`,
  runners: hotter amber; faint halo only within 12 m; no long-range visibility; disable for fallen zombies (`e.fall > 0`);
  optional slow flicker. Colour passed per style via material property.
- [x] **T5.2 Wardrobe palettes.** Move from the 16-colour "rust/plaid" palette to 4+ outfit styles that read as
  townsfolk: (0) worn work coat + scarf, (1) stained shirt + braces, (2) apron/overall, (3) raincoat/dark cardigan.
  Add: skin palette (pale grey-green `#8f9a8c`, bruised `#6b5a66`, livor `#5a4a52`), blood on mouth/chest/hands,
  dirt gradient at hems, desaturate everything ~20 % vs current. Depends on WS-1 T1.3 atlas quality; supply the colour
  arrays, do not edit `WeatheredMesh.cs`.
- [ ] **T5.3 Face.** Raise the face tile from 128 px to the full tile (WS-1 gives 256 px/tile): paint a proper face
  (eye sockets with dark rims, brow shadow, sunken cheeks, nose shadow, open mouth with teeth, blood from mouth and nose,
  scars, hairline) using the existing planar mapping; optionally bake per-vertex AO from the head mesh into the atlas
  painting. Verify in `Infected.png`.
- [x] **T5.4 Body silhouette.** Add neck, deltoid/shoulder caps, fuller forearms, 3-segment fingers with a curl pose
  (replacing spike fingers), boot soles, belly/chest volume; weld seams so normals don't pinch; raise loft sides for
  limbs from 12 to 14–16 where cheap. Target: reads as a person at 2 m.
- [ ] **T5.5 Skinning.** Add weights: neck (head↔spine blend by height), shoulder blend on upper arm top ring, knee blend;
  keep ≤ 2 influences per vertex so the SMR stays cheap. Required for T5.6 look-at/head turns.

**Tasks — animation** (new `HollowAnim.cs`; call from `Pose()` or replace it; keep the early-out structure)
- [ ] **T5.6 Foot planting / no sliding.** Procedural locomotion: derive step phase and duty factor from ground speed
  (walker ~1.4–2.2 m/s, runner up to 4.35) — one foot in stance moves backwards at ground speed relative to the body,
  the other swings forward with a bent knee; hip height = f(stance leg extension) so the body drops on stance. Body
  `y` still adds crouch/stumble/vault/rise/fall/sink terms from the existing code. Acceptance: in a 6-frame walk strip the
  planted foot stays on the same floor point.
- [ ] **T5.7 Upper body life.** Pelvis counter-rotation and chest lean into the turn; arms: walkers reach toward the
  player's chest height when within ~3.5 m (use `distance` and relative direction), otherwise swing opposite legs with
  one arm limp (slot%3 variant); runners lean 15–20° forward with wide arm drive; head: stabilise to world horizon and
  look at the player within ±50° yaw / ±20° pitch, with a per-slot twitch (sin at 0.7–1.9 Hz, small amplitude).
- [ ] **T5.8 Attack.** Use `e.swing` (wind-up .84→.45, strike .45→.13, recover): slot-parity arm chosen; wind-up = arm
  cocked high/back, torso twisted away, jaw open, slight rear weight; strike = lunge 8–12 cm forward, arm sweeps
  through the player's chest line, torso rotates through, front foot steps in; then recover to reach. No timing changes.
- [ ] **T5.9 Hit & death.** Flinch direction from `LastHitPoint` (torso → shoulder/head snap away); critical = sharper
  head snap; kill → 2-stage collapse: knees buckle (0–0.35 s), then fall to back/side (variant by `slot%3`) with limbs
  folding, staying within the 2 s `fallen` lifetime; no more rigid 96° plank. Optional: `Fx` dust on ground contact
  (WS-7 hook).
- [ ] **T5.10 Idle/variety.** Per-slot stance offsets (hunch, head tilt, sway phase), occasional head twitch,
  jaw chatter for walkers. Runners hunched and faster cadence.
- [ ] **T5.11 (Stretch, needs user sign-off)** Crawlers or crawler-on-kill — changes `NightWatch` speed logic → out of
  scope for this pass; list as follow-up.

**Acceptance**
- New captures: add `Infected.png` (already exists — re-shot) plus ask the lead to add a temporary debug capture or use
  existing ones; check at 2.5 m in dusk and day: face reads, eyes subdued, hands have fingers, walkers plant feet.
- `Garden vault=True window=True landed=True pursuit=True runners=…`, `VerifyScaling`, `VerifyRunners`,
  `Survival passed=True`; combat fps ≥ 200 (up to 24 skinned walkers + 24 fallen).
- No zombie feet below the floor plane or floating in a 6-frame strip.

---

### WS-6 — World dressing: foliage, graves, wrecks, interiors, flat props (L)

**Mission:** the environment that fills 80 % of every frame stops looking like unpainted geometry.

**Owns:** `Editor/VillageDetails.cs`, `Editor/Landmarks.cs`, `Editor/ChurchRooms.cs`, `Editor/House.cs`,
`Editor/HouseStreet.cs`, `Editor/ReferenceDetails.cs`, `Editor/StreetWrecks.cs`, `Editor/MillInterior.cs`,
new `OplooFoliage.shader` (+ `.mat`), new materials they introduce (mats for `Bark`, `Cobble`, flowers, etc. — coordinate
names with WS-1), any new textures generated in `tools/`.
**Do not touch:** `SurfaceBake.cs`, `WeatheredMesh.cs`, `materials.py` (WS-1), `OplooBuild.cs` (WS-2), runtime files.

**Facts:** all dressing is batched by material through `VillageDetails` (`Box`, `Panel`, `Octagon`, `Beam`, `Crown`,
`Plant`, `Disc`). `Crown` = 8×4 sphere patch with ±16 % radial noise (`radius` ~ `h·.233` for the main crown and 6
satellite crowns per tree). `Plant()` places trunk (`CapsuleCollider` "Trunk" + `Octagon("Timber", …)`) and crowns;
`garden=true` keeps plumbings inside House garden bounds. `DressVillage()` ends with `Texture("Foliage","Leaf","Hedge")`
(diffuse only) and `FinishSurfaces()` (WS-1). Graves: `Landmarks.cs` around L219-232 (`Barrier(church,"Grave bed",…)`,
`Block("Limestone", …)`); Church interior in `ChurchRooms.cs`; House ground floor in `House.cs`; vehicles in
`StreetWrecks.cs` (`Car(p,yaw,paint,van)` from `Panel` boxes).

**Tasks (ordered by payoff)**
- [x] **T6.1 Graves & churchyard.** Textured stone (WS-1 `Limestone` set), rounded/chamfered headstones (bevelled profile
  instead of pure boxes: arch/rounded top via `Octagon`/loft or a bevelled box), recessed inscription panels with real
  text via `RewardView.Sign`-style `Drape` (names/dates, a few in Dutch), soil mounds with grass cover, leaning stones
  (±3°), moss at bases (darker vertex tint or a moss mask in the material). Removes the white box look in `GravesSouth.png`.
- [x] **T6.2 Trees & hedges.** Replace faceted crowns with (a) 2–3× subdivided, vertex-perturbed crown blobs with smooth
  normals **plus** (b) alpha-cutout leaf-card clusters (crossed quads with a generated 512² leaf-cluster atlas, 2–3 cards
  per satellite crown) using new `OplooFoliage.shader` (URP Lit-compatible: albedo + normal + alpha clip + two-sided +
  vertex wind sway scaled by world height + gentle translucency). Trunks/branches → `Bark` material (WS-1). Hedge rows:
  box-ish core + leaf cards on edges. No wind on non-vegetation. Must respect the mill-green and sail sweep exclusions
  already in `Plant()` (`Vector3.Distance(p, (-42,0,-58)) < 17f` and the north-road box).
- [x] **T6.3 Garden flowers.** Coloured spheres → small leaf-card clusters + petal quads with the generated atlas;
  keep flower-bed bounds.
- [x] **T6.4 Interiors (House, mill utility, church).** Plaster/wainscot via WS-1 sets; add depth where the eye rests:
  skirting boards, door casings, window sills + curtains, picture frames, kitchen counter clutter, crockery in the
  cabinet, ceiling pendant with an actual lit bulb at night, wall switch, a rug, a coat rack. Keep all new geometry in
  the `details` batches (no colliders) and out of the walkable envelope; check `HousePaths` footprint reservations.
- [ ] **T6.5 Wrecks (`StreetWrecks.cs`).** Proper van/car silhouette: wheel arches, tyres as revolved cylinders on hubs,
  windscreen/glass (existing `WindowGlass` or opaque dark reflective), bumpers, mirrors, light clusters, grille, rust
  on lower panels (WS-1 metal/rust set), sagged suspension. Keep their collision footprints unchanged.
- [ ] **T6.6 Roofs/facades.** Ridge tiles, gutters + downpipes, chimneys caps, a few facade details where the
  survey mesh is bare (window frames/sills exist via `Facade`; add shutters, house numbers, satellite dish, awning on
  the café). Low priority after T6.1-6.5.

**Acceptance**
- Captures `Garden.png`, `GravesSouth.png`, `Cemetery.png`, `Convoy.png`, `DayBreak.png`, `KitchenDusk.png`, `Patio.png`,
  `ChurchApproach.png`, `MillApproach.png` show textured, detailed geometry; no faceted "rock" hedges.
- Regenerate + build; benchmark ≥ 400 fps (geometry tri count will rise — log `details.Count`/triangle totals in
  `DressVillage`'s existing `Debug.Log` and keep them reasonable; alpha-card overdraw is the real cost — watch it).
- `Survival passed=True`, garden vault route unchanged (foliage must not add colliders).

---

### WS-7 — Combat VFX & particles (M) — *needs WS-4 hooks (Phase 2)*

**Mission:** every trigger pull, hit, death and pickup has a physical, readable, grounded reaction.

**Owns:** new `Fx.cs` (pooled particle systems + materials/shaders it needs, e.g. `OplooSpark.shader`,
`OplooPuff.shader`), new `WatchView.Fx.cs` (implements the WS-4 hook methods), exposure of last-hit info from WS-5.
**Do not touch:** `WatchView.cs`, `GearView.cs` (WS-4) — fill the hooks instead; `Rainfall.cs`/`Aftermath.cs` (WS-3);
`Hollow.cs` (WS-5).

**Facts:** `WatchView.Draw()` knows: `state.Shots` increment (fire), `state.Cleared` increment (kill), `state.Hit > 0`
(hit frame), `state.Hurt` increase (player hit), `state.Reload` crossing `.34` (reload done), `state.MeleeTime > 0`,
per-walker `Stepped` (footstep), `Fallen` list (corpses). No world-space hit position exists yet → WS-5 exposes
`LastHitPoint/LastHitHead/LastHitKilled/LastHitTime`; `MuzzleWorld` comes from WS-4.
No particle textures exist → generate small textures at runtime in `Fx` (radial puff, spark, ring, blood-drop atlas,
tracer) — keep them tiny (64–128 px) and pooled.

**Tasks**
- [x] **T7.1 Fx core.** `Fx` singleton created once by `WatchView` (parented under the root), owning a fixed pool of
  `ParticleSystem`s (≤ 8 systems, each ~64–256 max particles, `Play()` burst, `Clear(true)` not per frame) plus pooled
  point lights (2–3, flash 0.04 s) and pooled quads for tracers/decals. Zero per-frame allocations. A budget cap
  (e.g. 400 live particles) that skips non-critical effects when exceeded.
- [x] **T7.2 Muzzle.** Short HDR star/quads flipbook at the muzzle (2 frames, 1–2 frames at 60 Hz), wisp of smoke
  (life 0.6 s, rising, drifts), 1 point light pulse (range 6–8 m, warm, intensity by gun class), optional barrel
  heat haze later. Tracer for every shot: thin additive quad from muzzle to the hit point or 25 m.
- [x] **T7.3 Impacts.** Raycast hit from the camera/aim line (exclude the player layer): sparks (8–12, additive, short),
  dust/chip puff (grey for brick/render, brown for wood, green-brown for leaf), small chip decal quad aligned to the
  surface (dark, 0.03–0.06 m, fade after ~20 s) — pooled, max ~32 decals; scale by surface using existing
  `Physics.Raycast` collider name/gameobject layer (BAG buildings = brick, ground = paving/grass).
- [x] **T7.4 Blood.** Hit: dark red puff + 6–10 drops (gravity, short range), headshot: bigger burst + mist; kill:
  extra spray along the shot direction using `LastHitPoint`; corpse: growing blood pool decal (max 24, 20 s) on the
  ground under the body for the 2 s `Fallen` lifetime (stay after for 6–10 s if cheap). Keep it restrained; near-black red,
  no bright red.
- [x] **T7.5 Death/footsteps.** Dust puff on collapse contact; walker/runner footstep dust on grass/gravel only (every
  `Stepped`, 1–2 particles); melee slash hit spray; garden-vault/hurdle no special effect.
- [x] **T7.6 Explosions (Mustang & Sally, nuke).** `NightWatch.Blast` fires — hook on `state.Shots` when packed
  pistol fires (fireball 2–3 quads + smoke + light pulse + scorch decal). Nuke: brief white flash via `Grade`/`Fx`.
- [x] **T7.7 Pickups & stations.** Subtle rising sparks on drop spawn/pickup, perk purchase flash (small ring), a
  pop when the box lid opens, the power switch spark (ones each). Keep small.

**Acceptance**
- Captures during firing (`Aim.png` is the ADS shot; the test also captures `RoundFive.png` while firing/killing):
  muzzle star visible on the firing frame, casings/tracers, blood spray on hit frames, no particle visible through
  walls/indoors unless it belongs there, no z-fighting on decals.
- Combat fps ≥ 200 (check with 14 walkers + firing); `Survival passed=True`; captures still named the same.

---

### WS-8 — Audio realism (M) — *Phase 2; conditional on §7 D2*

**Mission:** replace synthetic beep-gun sounds with layered, spatial, reverberant audio.

**Owns:** new `SoundBank.cs`, new partial `WatchView.Audio.cs`, audio hook implementations (WS-4 hooks), audio
clips/samples under `Game/Assets/Oploo/Audio/` (if D2 allows), `AudioReverbZone` setup in `VillageWalk` init args?
(prefer creating filters on the existing listener camera from `SoundBank`), edits to `WatchView.cs` audio lines **only
after WS-4 lands** (or via its hooks).
**Do not touch:** `Gear.cs`, `NightWatch.cs`.

**Tasks**
- [ ] **T8.1 Synthesis engine (default).** `SoundBank`: offline-generated `AudioClip`s at 44.1 kHz mono: gunshot =
  sharp noise transient (2 ms) + filtered noise body (bandpass sweeping down) + low sine "thump" + short tail, per gun
  class; zombie voice = formant-filtered saw/noise pulse trains with pitch contour (3–4 variants, 0.8–1.4 s), hiss/rasp;
  footsteps 4 surfaces (wood, paving, grass, gravel) noise bursts with envelope differences; reload foley (mag out click,
  insert clunk, bolt rack); bullet impacts; meaty hit thud / headshot crack; drop pickup chime; ambience bed loops
  (wind, distant crows/dogs, church bell every ~60 s from the tower, rain if D1).
- [ ] **T8.2 (If D2 = allowed) CC0 samples.** Fetch/verify per-clip licence (CC0 only), store at
  `Game/Assets/Oploo/Audio/`, import as Unity `AudioClip`s (`.meta` from Unity), and layer with the synth as needed.
  Record sources in `Audio/CREDITS.md`.
- [x] **T8.3 Spatialisation & reverb.** `PlayNearby` pool 12 → 24 with low-pass (`AudioLowPassFilter`) on distant
  voices; an `AudioReverbFilter`/`AudioReverbZone` (Room / Alley presets) toggled when the listener is inside House,
  church or mill (same indoor boxes as WS-3 T3.2); distance attenuation for gunshots with a short slap-back tail outdoors.
- [x] **T8.4 Mix.** Ambience bed at −22 dB relative to gunshots; zombie groans every 1.2–2.2 s per nearby walker
  (existing `voiceTimer` logic), footsteps triggered by `Hollow.Stepped` (already wired, louder for runners), footsteps
  for the player from `VillageWalk` stride (hook into `WatchView`/new partial, no gameplay change).

**Acceptance**
- Sound can't be asserted in the batch test: verify by the log (no `AudioClip` errors), by a manual listen when the
  user runs the build, and by code review of clip lengths/levels. `Survival passed=True`; no new per-frame allocations.

---

### WS-9 — Integration, verification, publishing (lead)

- Owns the tree, builds, gates, commits, `package_windows.py`, publication to `Build/Windows`.
- Runs Phase 0 baselines, executes the waves in §4.2, arbitrates file conflicts, wires cross-WS hooks, keeps the change
  log and ticks boxes.

---

## 4. Execution plan

### 4.1 Phase 0 — guardrails (lead, ~30 min)
- [x] `git status --short`; commit the previous session's uncommitted work as its own commit **before** any realism
  change (or leave it and keep a separate file list — never mix). Record HEAD. → committed as `143449e`; the realism
  work then moved to its own git worktree `D:/Projects/Unity/CallOfOplooZombies-realism` on branch `realism-upgrade`
  because another agent session was editing the main checkout concurrently. Note: `143449e` carried an in-flight edit
  from that other session (`RewardView.cs` referenced `powerLevel` not yet in `MillPower.cs`); the worktree synced
  those four files from main before the baseline build.
- [x] Copy the current root screenshots to `Build/baseline-shots/` (they are untracked; copy, don't move):
  `Aim.png Wide.png Watch.png RoundFive.png DuskMid.png NextNight.png DawnMid.png DayBreak.png Nightfall.png Garden.png
  DayBreak.png KitchenDusk.png HouseDusk.png Patio.png Nave.png Convoy.png GravesSouth.png GravesEast.png MillApproach.png
  Infected.png Checkpoint.png StreetLock.png Skyward.png`.
- [x] Run a baseline build + survival test + both perf probes and store logs as `Build/baseline-*.log`
  (commands §5). Record combat fps and benchmark numbers here: combat **254.0 fps** (peak=6, renders=420; the
  combat-mode run logs `Survival passed=False` because `peak>=8` is asserted and only 6 walkers were alive in
  that snapshot — pre-existing, the plain survival run is `Survival passed=True`), benchmark **avgFPS 354.5 /
  low1FPS 93.5 / p99 5.94 ms** (measured while the other agent's Unity + game process were running; treat as the
  floor to hold, not the plan's 850).
- [x] Add `Build/` to `.gitignore` if not already (check); add `tools/fetch_surfaces.py` skeleton owner = WS-1.

### 4.2 Waves (max parallelism without file conflicts)

| Wave | Parallel WS | Sensitive files touched | Notes |
|---|---|---|---|
| **A** | WS-1, WS-2, WS-4a (geometry+materials only, incl. T4.9 hooks), WS-6a (graves, trees, flowers) | WS-1: `SurfaceBake`, `WeatheredMesh`; WS-2: `VillageWalk.ApplyLight`, settings; WS-4: `GearView`, `WatchView` (view model), `make_guns.py`; WS-6: Editor dressing files | WS-1 lands first in the integration build (its `WeatheredMesh` API stays compatible so WS-4/6 don't wait). WS-4 and WS-6 both alter generated output → one `RefreshAndBuild` after all four. |
| **B** | WS-5 (zombies), WS-3 (atmosphere), WS-7 (combat VFX, fills WS-4 hooks), WS-6b (interiors, wrecks) | WS-3+WS-2 both touch the old Volume → remove it in `Rainfall` and rely on `Grade` in the same commit; WS-7 uses `NightWatch` fields added by WS-5 (sequence WS-5's `NightWatch` change first in B) | WS-8 audio starts only after WS-4 landed hooks. |
| **C** | WS-8 (audio), polish for all WSs from Phase A/B capture review | — | Re-baseline looks; final perf; publish. |

Every wave ends with: `RefreshAndBuild` → survival test → review the named captures against `Build/baseline-shots/` →
perf probes → one commit per WS (message lists WS ids and what changed) → tick boxes.

### 4.3 Ownership matrix (files → owner)

| File(s) | Owner |
|---|---|
| `materials.py`, `Editor/SurfaceBake.cs`, `WeatheredMesh.cs`, `Surfaces/*`, `tools/fetch_surfaces.py`, `*.mat` (flat-→textured) | WS-1 |
| `VillageWalk.cs` (light/tod), `Editor/OplooBuild.cs`, `OplooSky.shader/.mat`, `Settings/*`, `ProjectSettings/QualitySettings.asset`, `Grade.cs` | WS-2 |
| `Rainfall.cs`, `Aftermath.cs`, `OplooAir.shader`, `OplooFlood.shader`, `Rain.cs`, `Water.mat` (use) | WS-3 |
| `tools/make_guns.py`, `Resources/Weapons/*`, `GearView.cs`, `WatchView.cs` (ctor/Draw view model), `WatchView.ViewModel.cs`, `WatchView.Hooks.cs`, gun materials | WS-4 |
| `Hollow.cs`, `HollowAnim.cs`, `HollowEyes.shader`, `HollowHead.bytes`, `extract_hollow_head.py`, `NightWatch.cs` (display fields only) | WS-5 |
| `Editor/{VillageDetails,Landmarks,ChurchRooms,House,HouseStreet,ReferenceDetails,StreetWrecks,MillInterior}.cs`, `OplooFoliage.shader` | WS-6 |
| `Fx.cs`, `WatchView.Fx.cs`, `OplooSpark.shader`, `OplooPuff.shader`, particle textures | WS-7 |
| `SoundBank.cs`, `WatchView.Audio.cs`, `Audio/*` | WS-8 |
| `NightWatchPlayer.cs`, `Gear.cs`, `Rewards.cs`, `SupplyPoints.cs`, `MillPower.cs`, `HousePaths.cs`, `VillageMap.cs`, `NightOverlay.cs`, `OplooBindings.cs` | frozen (lead only) |

### 4.4 Subagent brief template
> You are a subagent on *Call of Oploo Zombies* (Unity 6000.7.0f1, URP 17.7, repo `D:\Projects\Unity\CallOfOplooZombies`).
> Read `Oploo-realism-plan.md` §1, §2, and your section **WS-x** in full; load skills `oploo-zombies`, `unity-workflow`
> (`unity-shader-scene` for shaders/materials, `blender:blender` for Blender work). You own only the files listed under
> **Owns**; never edit another owner's file or a frozen file — report needed changes to the lead instead. Keep the tree
> compiling; do not run Unity yourself (the lead builds). Finish every task in your section or explain precisely what
> remains. Final report: files changed, what each task does, anything unverified, any cross-WS request, and the
> checkboxes you ticked.

---

## 5. Build and visual checks

The [development guide](../../Game/README.md) maintains the current build, test and benchmark commands. New captures go to `Build/Captures`. The original baseline screenshots and temporary logs have been retired.

## 6. Definition of done (overall)

1. All WS checkboxes ticked or explicitly deferred with a reason in the change log.
2. `RefreshAndBuild` clean, survival test exit 0, benchmark ≥ 400 fps, combat ≥ 200 fps.
3. Capture review: weapons, zombies, interiors, graves, foliage, fire, sky and post all read as authored realism; no
   floating indoor specks; no flat untextured large surfaces; no aliasing at 1600×900.
4. `Build/Windows/` contains the verified player. The optional distribution ZIP belongs in `Build/`.
5. Plan change log complete; follow-ups (crawlers, optional drizzle, any user decisions) listed.

---

## 7. Decisions for the user (do not guess)

- **D1 — Weather:** is "after rain" (puddles, mist, no falling rain) the intended fiction, or should light drizzle /
  rain streaks be added (WS-3 T3.5)? Default if unanswered: **after rain only**, no falling rain.
- **D2 — Audio sources:** is shipping CC0 recorded samples (e.g. Kenney/OpenGameArt/freesound CC0, stored in repo with
  credits) acceptable, or must all audio stay code-synthesised? Default: synthesised, improved quality.
- **D3 — Gore level:** restrained BO2-style blood (default) vs heavier.
- **D4 — Zombie base:** keep the procedural MakeHuman-head + lofted-body approach (default) or allow a CC0 full-body
  rigged character mesh? (The plan assumes procedural.)
- **D5 — Any new Unity packages** (e.g. Cinemachine, Shader Graph)? Default: none — continue with hand-written shaders.

---

## 8. Change log

| Date | Wave | WS | What changed | Gates run |
|---|---|---|---|---|
| 2026-12-17 | — | — | Plan written from audit of HEAD `3cb6baf` | investigation only |
| 2026-12-18 | A | WS-1,2,3,4,6a | Surfaces (12 new CC0 sets, aniso 8, flat-colour cleanup, glass), rebuilt WeatheredMesh atlas (1024, normal+gloss), Grade.cs (ACES/split-tone/bloom/vignette/grain + lamp shadow pool + hurt pulse), sky stars+moon, MSAA 4, shadow dist 64, daylight rebalance, NightFinish plaster keeps baked plaster, rebuild guns (bevel/parts/atlas), hands, spring/ADS/reload view model, hooks, muzzle flash, graves/foliage/flowers + OplooFoliage shader, soft particles/embers/fireflies/mist/OplooFlood water, old Volume removed; folded in other session's church trap/zombie/decor/fire/wreck/hand work; added weapon import postprocessor (isReadable) | `RefreshAndBuild` exit 0, `Survival passed=True`, benchmark 432.8 fps avg / 219.2 low1, combat 218.5 fps (peak=6→`Survival passed=False` pre-existing assert), captures reviewed (`Aim/Wide/RoundFive/NextNight/DayBreak/KitchenDusk/GravesSouth/Infected/Convoy/Nave`) |
| 2026-12-18 | B | WS-7,6b,8,1b | Combat VFX (`Fx.cs`, `WatchView.Fx.cs`, OplooSpark/OplooPuff, hooks filled), interiors & church/mill/café dressing, SoundBank + 24-voice spatial/reverb audio, baked cast atlases under Resources/Atlases (13–16 ms each), lamp shadow rights moved to Grade pool (all other runtime lights shadows=None) | `RefreshAndBuild` exit 0, `Survival passed=True`, `OPLOO atlas ms=13–16 source=baked`, `OPLOO audio ms=214 clips=33 ok=True`, captures reviewed (RoundFive muzzle flash, KitchenDusk, Nave); perf probes contended (337/181 while other chats built) — re-measure quiet |
| 2026-12-18 | C | WS-1,2,4,6,8 | Cleared garden trim, unified hedge lighting, reviewed six perk placements, stabilized sights and movement, reset pooled audio and reused shadow buffers. Published player and verified ZIP. | Survival and walking passed. All 408 fuzz trials passed. RX 6900 XT at 1440p offscreen averaged 523 FPS on the quick route (295 low 1%, 0.04 m deviation) and 313.5 FPS in combat (10 peak, zero crossings). |

### Wave C review

The benchmark now passes east of the abandoned vehicle. This changes the camera path, so comparisons with the old blocked route are approximate. The walker stress test reached 24 active enemies without measuring frame rate.

All 81 WAV files in Resources/Audio have manifest entries and credits and use 44.1 kHz mono PCM16. The recorded bank loaded without synthesis. The missing-recording fallback and a listening pass remain unverified.

Day and dusk captures confirmed a clear kitchen opening and continuous hedge faces. The mill machine was moved off the workbench to the diagonal wall. Further character animation, moving weapon parts and facade detail remain separate polish tasks. Drizzle and crawlers remain optional.

### 2026-12-19 — Survival balance and realism follow-up

The lower facade uses the upper storey's brick finish. Rooms retain plaster. Vehicles gained raked glass, grilles, trim and spoked wheels. Fences now have braces and flood walls use rounded sacks. Six solid striped barriers stagger the south street, north road and mill approach. The northern pair account for the survival map offset.

At 8.4 m/s the two-walker regression stopped forward progress after 0.476 m. Retreat and lateral movement stayed open. Walkers now shift their weight and drag the weaker foot. Weapon actions cycle during shooting and reloads. Re-packing cycles six visible attachments per gun. The survival guide records their effects.

The listening pass covered indoor and outdoor pistol fire, reloads and nearby walkers. The 12.59-second mono capture peaked at 0.436 full scale. Missing-file fallback, stereo placement and a full roster listening session remain unverified.

Windows checks passed for the regenerated scene, round six, walking and 408 randomized trials. The RX 6900 XT averaged 518.4 FPS on the 1440p offscreen route (291.4 FPS 1% low, 0.04 m deviation) and 301.4 FPS in combat (10 peak, zero wall crossings). Further playtesting should focus on high-round escape routes and attachment readability across all twelve weapons.

### 2026-12-19 — Village defences and flood routes

Added twelve repairable frames in the house, hedge, church, mill and Cafe De Sluis. These use authored walker entry lanes at the inner faces of the walls. The walls remain solid for players. Carpenter restores the frames and locked exits. The payout cap is shared by all manual repairs and increases each round.

The evacuation cafe is a new shelter near the mill crossing. Its sliding doors and the drainage control each open once per run and refresh walker routing. Koffie reduces board replacement time. The church rope triggers an eight-second defensive bell, and the gallery marker leads to a one-way fall into the nave. The graveyard gains rising walkers and stone dividers. Grotestraat gains parked vehicles and side closures. A burning wreck marks the flooded outskirts.

Initial tests found a blocked window at a mill bench and an electrical hazard that prevented pursuit. Moving the entry to the diagonal wall and providing dry spawn approaches restored pursuit. The Windows survival check exercises all twelve entry lanes, a strike through a partial barricade, repair income, Carpenter, a grave rise, bell cooldown, shock damage, door and drain collisions and the gallery landing. All 408 randomized trials passed. Long-session balance and cooperative play remain outside these checks.

### Kom Thai Vietnamese food stand

Kom Thai replaces Cafe De Sluis at the mill crossing. The truck uses the supplied photos as references for the red body, gold slats, black cab, serving ledge and rooftop banner. Sliding serving panels preserve access to the prep yard, defensive counter and two rear breaches. The Koffie machine is retired. The 1,000-point Kip Saté Speciaal on the right-hand ledge halves reload time for every gun.


### De Korenbloem fair and solo perk update

The survival district adds a walk-in marquee, a bumper-car pavilion, six stalls, a generator, a trampoline and two rotating rides. The marquee faces the diagonal road from the southeast bank beside Kom Thai. The southwest bumper cars leave room for the mill stairs. Power drives the rotors and brightens the bulbs. The attractions serve as scenery and cover.

Mule Kick replaces the mill reload dispenser. The third slot keeps its own ammunition and attachments. Solo Tombstone takes priority over Quick Revive and gives the player 90 seconds to retrieve the previous loadout. Quick Revive has a three-purchase limit. Oranje extends sprint duration, Mint shocks walkers on reload and Deadshot affects handling. See Survival-guide.md for controls and prices.

### Survival perimeter and water

VillageBoundary.cs defines the bends in the street fences and mill sandbags. The map overlay and walker grid read those same outlines. The shallow flood surface follows the movement and damage area, and the deeper drainage cut uses its own convex collider. Keep the two checkpoint openings aligned with the gates when moving the fence endpoints.


### Evacuation, terrain and interactive fairground

The survival district adds roadside grass, reeds, shaped silt banks, fallen timber, tyre marks, puddles and weathered masonry. Grotestraat has a marked ambulance and a police vehicle. Dutch notices, bikes, a discarded Kom Thai meal, loose tickets and an overturned table show where people left in a hurry.

The marquee side exit opens after four bullet impacts. Rebuilding the walker field on the final hit makes that route available to both sides. Shooting gallery targets reset after three seconds and the bar bottles break for the run. The survival test fires through the boards, checks clearance on both sides and restores the exit.

Nine gun models separate the feed assembly from the original mesh for reload motion. The Remington, revolver and bolt-action rifle retain their existing handling. A reusable pool simulates ejected casings and ground impacts. The revolver retains its brass.

### Zombie pursuit and attacks

Walkers use the shared route field to check alternate lanes when crowded or stalled. Nearby walkers steer apart before body contact. In open space, some walkers anticipate the player's movement and approach from opposite sides. Stair traversal, window breaches and the lure retain their own targets.

Left and right swipes, runner lunges and two-handed grabs share the existing damage cooldown. Attacks lock direction during the wind-up and check range, facing and cover at contact. A grab slows movement for 0.48 seconds.
