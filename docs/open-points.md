# Open points

Reviewed 29 December 2026 against the published releases and [changes on main since 0.1.24](https://github.com/j-e27/CallOfOplooZombies/compare/v0.1.24...main).

## Release status

| Version | Changes relevant to this list |
| --- | --- |
| [0.1.22](https://github.com/j-e27/CallOfOplooZombies/releases/tag/v0.1.22) | Added planned host transfers, team pings, rematch voting, changing weather and saved Custom graphics. |
| [0.1.23](https://github.com/j-e27/CallOfOplooZombies/releases/tag/v0.1.23) | Added recovery after unexpected host loss, including the giant encounter and Team Deathmatch loadouts. Improved LAN retries and Display controls. Distant tree cards are opt-in. |
| [0.1.24](https://github.com/j-e27/CallOfOplooZombies/releases/tag/v0.1.24) | Closed the gap behind the church loft wall. The launcher now removes old update installers at startup. |
| Unreleased on main | Updated late-join routes, bus pursuit, survival balance, team cues and the PvP killer view. Added a dark startup background and enabled Minimal managed stripping. |

## Multiplayer

The [latest Windows test run](../Game/Testing.md#managed-code-stripping) passed two online reconnects with both clients on one PC, three-player LAN host loss and planned LAN transfers during the giant fight and Team Deathmatch. Earlier [local packet loss checks](../Game/Testing.md#packet-loss-on-one-pc) passed at 5% loss during reconnects and 10% during forced host loss.

Use separate internet connections and the same build on every machine for the remaining Relay checks.

- [ ] Repeat [planned transfers and forced exits](../Game/Testing.md#host-transfer) in the giant fight and Team Deathmatch. Verify one successor, boss health, bots, doors, wave, scores and loadouts. Recovery can roll back a few seconds.
- [ ] Vary latency and introduce bursts of packet loss. Interrupt the backup host briefly and check that everyone returns to one match. Losing both hosts can still end the session.
- [ ] Have a fourth player join round 24. Check that enemies keep spawning and moving, the garden path stays clear and the joining player sees the same horde as the host.
- [ ] Compare weather, dismemberment and score records across machines. Check that teammates see the same ping location and hear the chime.
- [ ] Test [PvP health settings](../Game/Testing.md#pvp) through death, respawn and a rematch with humans and bots. Check that the death screen shows the correct killer and weapon.

## Graphics and performance

Use the [performance checks](../Game/Testing.md#performance-checks) with other players and heavy applications closed.

- [ ] **Recheck Very Low on integrated graphics.** The [December measurements](../Game/Testing.md#graphics-measurements-28-december-2026) show an 8% drop in 1% lows on the RX 6900 XT after increasing internal height from 480 to 720 pixels. Check frame pacing on a laptop.
- [ ] **Bounced lighting remains disabled.** On an RX 6900 XT running 0.1.16, windowed High and Ultra runs with driver 32.0.21043.12001 previously caused a graphics device reset (887a0007) within 30 seconds. Batch mode missed the fault. The capture test no longer repeats roughly 40 renders in one frame. The cause remains unconfirmed.
  - Only reproduce on an idle test machine where a display reset is safe. Run `-oplooTest -oplooBounce 3 -screen-fullscreen 0 -screen-width 1280 -screen-height 720`. Compare with `-oplooBounce 1` and a long fight using `-oplooHorde -oplooQuality 5 -oplooBounce 3`. Require repeated stable windowed runs and check the fallback on a GPU without ray tracing before enabling it.
- [ ] **Measure tree and roof changes.** Compare two alternating runs per build on the same machine. Use the full village route for comparisons. The December quick route and capped combat samples used different resolutions. Check levels 3 and 5, then try `-oplooWithout mirrors` and `-oplooWithout smooth` separately on Ultra. Inspect Grotestraat roof edges and nearby leaf shadows.
- [ ] **Inspect bodies on Low, Medium and High.** Look for ankle gaps, folded legs against walls and incorrect fall direction after bus impacts. Check that bullets pass through missing calves on crawlers and that grenade blood near the garden path lies flat.

### Rendering and build experiments

The [performance checks](../Game/Testing.md#performance-checks) use the Unity 6000.7 Windows player. All four experiments have measurements.

1. **Frustum culling.** Unity [already checks renderer bounds](https://docs.unity3d.com/6000.0/Documentation/Manual/OcclusionCulling.html). The [128 m Sill trial](../Game/Testing.md#sill-benchmark) cut submitted triangles by 6.7% on the full village route at Ultra and added about nine draw calls per frame. FPS changes varied in direction across the three pairs. Keep the original renderer. Revisit on a GPU-limited machine with separate CPU and GPU timings before splitting more batches.
2. **Occlusion culling.** The [GPU occlusion trial](../Game/Testing.md#gpu-occlusion-benchmark) reduced average FPS from 242.4 to 211.4 on the RX 6900 XT at 1440p Ultra. GPU Resident Drawer alone averaged 239.2 FPS. Leave both disabled. If retesting on other hardware, keep all BRG shader variants and verify geometry after opening doors and switching maps. The compact map moves buildings and the game creates geometry at runtime.
3. **Distant trees.** The [billboard trial](../Game/Testing.md#distant-tree-billboard-benchmark) raised average FPS by 3.0% and the 1% low by 12.7% on Low. Use `-oplooTreeCards` to preview it. Check transitions in motion, overdraw and GPU time on lower-end hardware before enabling by default. The current projection makes crowns denser and adds texture memory.
4. **Managed code stripping.** [Minimal stripping](../Game/Testing.md#managed-code-stripping) saves about 19.9 MB installed and 7.2 MB in the Windows installer. Keep Minimal enabled. Medium removed game and networking members and failed sparrow synchronization after two online reconnects. Investigate both findings before reconsidering Medium. The cause of the sync failure is unknown.

## Windows distribution

The 0.1.24 launcher verifies a signed update manifest. The installer still lacks a Windows publisher signature.

- [ ] Test [release signing](../tools/installer/README.md#release-signing) with a trusted publisher certificate, timestamp service and Windows SDK signing tools.
- [ ] Verify a fresh install and an update on a separate Smart App Control machine.

### Future work

- [ ] Add opt-in crash reporting.
- [ ] Add translations.
- [ ] Prepare a Steam page.
