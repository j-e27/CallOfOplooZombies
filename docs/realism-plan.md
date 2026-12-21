# Oploo realism overhaul

## Resume here

Read this file, [AGENTS.md](../AGENTS.md), [the Unity guide](../Game/README.md) and [survey notes](../Survey/README.md). Check `git status -sb` and the latest commits. Take the first open item in order, keep the change independently playable, and update this section and the evidence below before committing and pushing. Record incomplete checks and the next concrete action. Keep unrelated work out of the commit. Ask before publishing any release.

Baseline is `44b5567`. Work in Unity 6000.7.0f1 on the Windows PC URP profile. Keep the existing scene, survey dimensions, asset GUIDs, collision, door and vault openings, multiplayer state, weapon timing, saves and controls. The survey generator replaces the scene and baked meshes. Keep visual additions reproducible from source. Never regenerate just to build a player.

## Art direction

Make a familiar North Brabant street feel recently abandoned. Use weathered red brick, chalky painted wood, dark green shutters, damp pavers and zinc. Preserve daylight material detail under overcast light and readable infected silhouettes against cool dusk and warm lamps. Use real dimensions, grazing highlights, surface variation and coherent motion. Check the image at player height before adding more detail.

Use original or appropriately licensed assets. Record author, source, license, attribution and import recipe alongside each new asset. Keep the local identity, HUD and landmark silhouettes. Evaluate HDRP only if a documented visual limitation survives a measured URP prototype.

## Work queue

Finish the House prototype before repeating its parts across the map. A checked box means the result has been inspected in the player.

- [x] **01A · Street windows.** Add physical trim depth, glass and varied interior shading to the sealed west and south windows. Compare House and Side from the same cameras, a close oblique shot and dusk.
- [x] **01B · Entrance and masonry.** Inspect the door from the pavement and inside. Add panel relief attached to the swinging leaf, worn threshold, brick lintels and damp foundation transitions. Check free walk, locked, paid and vault states against `World/PorchDoor.cs` and `Gameplay/NightWatch.cs`. Preserve the bay and shutters.
- [x] **01C · Street and garden.** Replace faceted trees and dress the hedge near House with layered branch and leaf geometry and distance levels. Break up kerb edges with drainage, weeds and damp seams. Inspect foliage from both sides, in the existing after-rain lighting and at distance. Keep paths and sightlines clear.
- [ ] **01D · Interior.** Dress the lounge and kitchen with worn joinery, fabric, lived-in clutter and plausible light sources. Verify Kitchen, Lounge, Patio and RoundFive at combat exposure. Keep prompts, enemies and pickups legible.
- [ ] **02 · One infected resident.** Prototype a rigged, clothed villager behind `Presentation/Hollow.cs` and `HollowAnim.cs`. Check foot contact, turning, vaults, attacks, hit reactions and death at close range. Preserve simulation and hit volumes. Profile 24 active villagers before adding variants.
- [ ] **03 · One pistol and arms.** Prototype articulated gloves, sleeves, moving slide and magazine in `Presentation/WatchView.ViewModel.cs` and `GearView.cs`. Sync reload and recoil to existing events. Check aim alignment, clipping, sprint and empty reload at supported aspect ratios. Recheck cadence.
- [ ] **04 · Light and combat.** Compare indirect light, shadows, reflections, wetness and exposure in `World/Grade.cs`, `NightFinish.cs` and `Rainfall.cs`. Tune impacts and muzzle flash for short, readable feedback. Compare the same route in daylight, rain and dusk. Check a full wave for visibility and frame spikes.
- [ ] **05 · Scale out.** Review the prototype against baseline before extracting reusable modules. Move shared dimensions into one source before applying the kit beyond House. Roll out by street, then landmarks, residents and remaining weapons. Verify both full exploration and compact Survival positions, including distant LOD transitions.
- [ ] **06 · Performance and release review.** Profile CPU, GPU, memory, draw calls and frame times on declared hardware and presets. Test a presented 1080p match with a full horde against a provisional 60 FPS goal. Run the two-player reconnect check, summarize visible changes and ask about a release.

## Evidence required for each pass

1. Save relevant existing PNGs outside `Build/Captures` before tests overwrite them. Keep comparison positions in `Player/VillageWalk.cs` or the survival diagnostics. Document missing views. Never commit generated builds.
2. Follow [Game/README.md](../Game/README.md) to refresh the single `Build/Windows` player. Run graphics smoke, survival and `python tools/audit_cadence.py`. Check logs for exceptions and shader failures. Inspect new captures at full size and compare against baseline.
3. Before expanding a prototype, compare the guide's route benchmark and combat sample on the same hardware, resolution and settings. Record conditions and regressions here. Offscreen samples do not establish presented FPS. Repeat LAN checks when touching shared behaviour.
4. Review the diff, run `git diff --check`, record results here, stage only related files including Unity metadata, commit and push to the current upstream.

## Progress log

- Baseline · House already has a measured bay, shutters, blinds and downpipes. The flat window panels and faceted vegetation stand out in daylight. Existing captures are local build outputs. Rebuild the baseline revision in a separate workspace if comparisons are missing.
- 2026-12-21 · 01A complete. `World/HouseWindows.cs` supplies 13 placements to both the editor generator and runtime. Two combined meshes add stepped trim and opaque glazing with simulated curtain depth and sky reflection. The shader does not reflect nearby objects. The checked-in scene was preserved. Windows build, smoke, survival, cadence and diff checks passed. Compared `House.png`, `Side.png`, `HouseWindows.png` and `Dusk.png` in `Build/Captures`. Local originals are in `Build/RealismBaseline`. Softened bright repetitive pleats after the first capture. Trim remains dark on the shaded wall. Motion, performance and LAN are unverified.
- 2026-12-21 · 01B complete. `World/HouseEntrance.cs` builds the panelled leaf and hardware under the existing hinge and adds fixed trim, a stone step, brick lintels and a dark plinth. The plinth approximates damp masonry with a static material. No new colliders or imported assets. Compared HouseApproach, HouseDoor, HouseDoorOpen and the bay with originals saved in `Build/Realism01B`. Checked HouseDoorDusk, LockedPorch, PurchasedPorch and HouseEntry. Brightened the fittings and closed a gap under the transom. The Windows build, smoke, survival, cadence and diff checks passed. Survival compares the closed leaf bounds with a walker at the vault apex. Continuous motion, LAN and performance remain unverified.
- 2026-12-21 · 01C. `World/HouseVerge.cs` replaces two crowns and trunks at the surveyed pits, adds foliage to the south hedge, and dresses the kerb. It reuses the foliage atlas, wind shader and original colliders. `CompactVillage` filters copies of five mesh batches before splitting layouts. The current two trees account for 272 Bark, 704 Leaf, 1,184 Hedge and 60 leaf-card triangles. Recheck the selection after survey changes. Move tree selection into the generator before scaling up to avoid additional large mesh copies.
- Compared HouseVerge, HouseKerb and HouseHedge to `Build/Realism01C`. Inspected the reverse views, dusk, SurvivalVerge and both foliage levels in HouseStreetWide and HouseStreetLowDetail. Reduced canopy density, grouped weeds and restored coverage on the distant hedge. The weather system shows residual water and mist. Continuous wind motion, falling rain and LAN were not tested.
- 01C checks passed for the Windows build, smoke, Survival, cadence and diff. On an RX 6900 XT at 2560 × 1440 offscreen, combat averaged 193.9 FPS with 10 enemies at peak and zero wall crossings. The accelerated 10-second route averaged 492.6 FPS with 3.47 ms p99 and 0.03 m path error. No matched pre-change benchmark. The Survival log repeats an earlier D3D12 warning about 128 MiB of upload scratch memory. Profile startup and GPU allocations before expanding the vegetation kit.
- **Next · 01D.** Save Kitchen, Lounge, Patio, RoundFive and KitchenSightline before rebuilding. Review `Editor/House.cs` around the fitted kitchen, living room trim and worktop clutter. Improve existing furniture silhouettes and materials before adding props. Leave the passage, windows and vault routes open.
