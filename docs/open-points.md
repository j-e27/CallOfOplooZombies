# Open points for 0.1.22

## Multiplayer

- Repeat [host transfer and late joins](../Game/Testing.md#host-transfer) on separate internet connections. Check the new host, bots, doors, wave and loadouts after a planned handover. Planned transfers and forced host exits passed the three-player LAN boss and Team Deathmatch checks. Repeat those scenarios over Relay. The [local packet loss checks](../Game/Testing.md#packet-loss-on-one-pc) passed with 5% simulated loss during reconnects and 10% during forced host loss. Repeat over Relay with varying latency and bursts of loss. Check that a temporary outage on the backup host does not split a group into two matches. Losing both hosts can still end the session.
- Compare weather, team pings, dismemberment and score records across machines. Test the [PvP health options](../Game/Testing.md#pvp) through death, respawn and a rematch with both humans and bots.

## Graphics and performance

Use the [performance checks](../Game/Testing.md#performance-checks) with other players and heavy applications closed. The figures below are historical reference points from 0.1.16 on an RX 6900 XT at 2560 x 1440.

- **Bounced lighting remains disabled.** Windowed High and Ultra runs with driver 32.0.21043.12001 previously caused a graphics device reset (887a0007) within 30 seconds. Batch mode missed the fault. The capture test no longer repeats roughly 40 renders in one frame. The cause remains unconfirmed.
  - Only reproduce on an idle test machine where a display reset is safe. Run `-oplooTest -oplooBounce 3 -screen-fullscreen 0 -screen-width 1280 -screen-height 720`. Compare with `-oplooBounce 1` and a long fight using `-oplooHorde -oplooQuality 5 -oplooBounce 3`. Require repeated stable windowed runs and check the fallback on a GPU without ray tracing before enabling it.
- **Measure tree and roof changes.** Compare two alternating runs per build on the same machine. The old Medium quick benchmark measured 314 fps and Ultra combat measured 108 fps with 11.3 ms at the 99th percentile. Check levels 3 and 5, then try `-oplooWithout mirrors` and `-oplooWithout smooth` separately on Ultra. Inspect Grotestraat roof edges and nearby leaf shadows.
- **Inspect bodies on Low, Medium and High.** Look for ankle gaps, folded legs against walls and incorrect fall direction after bus impacts. Check that bullets pass through missing calves on crawlers and that grenade blood near the garden path lies flat.

### Rendering and build experiments

These are candidates for the [performance checks](../Game/Testing.md#performance-checks). The inspection below used the Unity 6000.7 Windows player. No frame rate gains have been measured for these changes.

1. **Frustum culling.** Unity [already checks renderer bounds](https://docs.unity3d.com/6000.0/Documentation/Manual/OcclusionCulling.html). The source meshes for Frame and Sill each span roughly 278 by 449 metres. Check which large batches survive [runtime village changes](../Game/Assets/Oploo/World/CompactVillage.cs) in the Frame Debugger. Try splitting one visible batch by block after facade extraction. Compare visible triangles, draw calls and CPU time from inside the house and along Grotestraat on both maps.
2. **Occlusion culling.** The scene has no baked occlusion data. The compact map moves buildings and the game creates geometry at runtime. Try [GPU occlusion](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/gpu-culling.html) on the PC Forward+ renderer. Compare the current settings, GPU Resident Drawer alone, then GPU Resident Drawer with occlusion. Check doorways, fast turns, the church interior and the open meadow. Keep the existing path if the added GPU work outweighs hidden geometry.
3. **Distant trees.** [Trees.cs](../Game/Assets/Oploo/World/Trees.cs) uses three mesh levels and disables shadows on the distant trunk and leaf cards. Trial a [billboard](https://docs.unity3d.com/6000.0/Documentation/Manual/class-BillboardRenderer.html) for the smallest trees on Low. Compare GPU time, foliage overdraw, silhouettes and crossfades at dusk and in daylight.
4. **Dead code.** The Mono build has no explicit managed stripping level. The managed DLLs occupied about 39 MiB of a 1,204 MiB player excluding the backup directory. Only part of that can be removed. Try [managed code stripping](https://docs.unity3d.com/6000.0/Documentation/Manual/managed-code-stripping-configure.html) for download size. Compare packaged bytes and verify saved profiles, JSON snapshots, online sign-in, room discovery and migration.

## Windows distribution

- Test [release signing](../tools/installer/README.md#release-signing) with a trusted publisher certificate, timestamp service and Windows SDK signing tools. Verify a fresh install and an update on a separate Smart App Control machine.
- Future distribution work includes opt-in crash reports, translations and a Steam page.
