# Village design and playtest plan

> Historical document. For the current project, see [development](../../Game/README.md) and [player instructions](../../Survival-guide.md).

## Phase 3 • House at dusk

First-person solo survival uses House and its east garden. Zombies enter from Grotestraat and the garden gate. Round three adds a garden spawn and round four adds a living room spawn. Waves grow from four to 60 walkers and continue until defeat. The starting sidearm has 12 charges. Hits earn points. Upgrades will be available at locations in the map in a later phase. Each hit taken costs 20 health. Five-second breaks restore up to 30.

Next, playtest timing and visibility at both entrances and measure frame times at 1440p with the HUD and walkers active. The shop, unlocks and co-op below are design goals. The simulation runs locally at 60 ticks per second.

## Phase 2 • Street detail prototype

Setup verified on 2026-12-15. Unity 6.7 LTS (6000.7.0f1) is installed with Windows x64 Mono player support. Use this editor for the first prototype. Windows IL2CPP support was not detected. The Game project contains the first single-player walk in Assets/Scenes/Oploo.unity. The House ground floor and east garden are playable. Multiplayer and other interiors are pending.

The windmill case, trim, gallery and side motif follow the [historical restoration notes](https://www.molens.nl/ontdek-molens/alle-molens/de-korenbloem-te-oploo). The church tower, pointed arches, lantern and spire draw on the [Sint Matthias listing](https://www.monumenten.nl/monument/519226). Both are artistic reconstructions. The [watermill](https://molenvrienden.nl/watermolen-oploo/) has a static wheel and a timber-lined channel. Zone 5 ends at the community hall and includes the forecourt and bells. The playable north edge is 200 m north of the Unity origin. The wider survey remains available for context.

Windows • Unity / C# • first-person survival and third-person exploration • solo or private co-op for up to eight

The village should be recognizable in daylight before we dress it for the outbreak. Preserve the road bends, sightlines, roof pitches, field edges, water and open spaces. Several months after evacuation, windblown leaves collect against gates, weeds come through paving and the last working streetlights switch on at sunset. Keep the brick colours and familiar silhouettes readable after dark. Start with traditional decaying zombies. Use placeholder survivors until friends choose to provide photos and agree to their likenesses being used.

## House • team spawn and shop

Use the orange footprint on the survey map (NL.IMBAG.Pand.1702100000003480). Keep the exterior recognizable and invent the interior. A warm orange porch lamp and a hand-painted sign help players find their way back after sunset.

All players start together in the living room before round one. A chalkboard shows the next round countdown. Players can return through either of two doors at any time. Between rounds the kitchen counter opens for supplies and team upgrades. When the bell rings the shop closes, menus dismiss automatically and zombies can follow players inside.

Test six spawn positions without overlaps, third-person camera clearance through both doors, and a return trip from the windmill before the break ends.

## First walk

Leave House and follow Grotestraat to Sint Matthias. Walk toward De Korenbloem, then find the watermill by the water. Return to House at dusk. Test recognition with street labels and objective markers hidden. Ask two locals independently to name the landmarks and point out the first thing that looks wrong. Make a list of corrections with a location and reference photo for each. Repeat after adding damage. Never bake fictional debris or damage into the survey geometry.

## Scope and evidence

The playable area is 240 m east–west by 400 m north–south around Sint Matthias, De Korenbloem and the watermill. Keep the 600 m survey and 2.4 km overview for scenery and reference. Preserve complete buildings at the boundary. Wider village expansion is optional.

The pilot covers RD New 188615,402000 to 188855,402400. Keep the original Unity origin at 188735,402200. One metre per unit. X east, Z north, Y elevation relative to one shared NAP baseline chosen after checking terrain. Decode each CityJSON page with its own scale and translation before rebasing. Swap vertical and north axes and check triangle winding. Never snap individual roof vertices to terrain.

| Evidence | Decision and checks |
|---|---|
| [PDOK 2026 RGB aerial](https://service.pdok.nl/hwh/luchtfotorgb/wms/v1_0?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=2026_orthoHR&STYLES=&CRS=EPSG:28992&BBOX=188450,401900,189050,402500&WIDTH=1200&HEIGHT=1200&FORMAT=image/jpeg) and [overview](https://service.pdok.nl/hwh/luchtfotorgb/wms/v1_0?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=2026_orthoHR&STYLES=&CRS=EPSG:28992&BBOX=187550,401000,189950,403400&WIDTH=2400&HEIGHT=2400&FORMAT=image/jpeg) | Saved north-up at 0.5 and 1 m per output pixel. Request finer crops for markings and garden edges. Check shadows and roof displacement before moving a footprint. |
| [3DBAG](https://api.3dbag.nl/collections/pand/items?bbox=188450,401900,189050,402500&limit=50) | Use ground outlines and LoD 2.2 roofs. Check against current BAG for demolition and new construction. [© 3DBAG by tudelft3d and 3DGI](https://docs.3dbag.nl/en/copyright/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Overlay projects outlines to image coordinates. Carry credit into game. |
| [PDOK BGT](https://www.pdok.nl/introductie/-/article/basisregistratie-grootschalige-topografie-bgt-) | Imported current road surfaces, verges, footpaths, waterways and bridge sections. Check pavement edges at all named landmarks. |
| [AHN](https://www.pdok.nl/ogc-webservices/-/article/actueel-hoogtebestand-nederland-ahn) | Use bare terrain for ground and surface heights for tree canopy checks. Inspect water gaps and bridge decks by hand. |
| [Sentinel-2 catalogue](https://earth-search.aws.element84.com/v1/search?collections=sentinel-2-l2a&bbox=5.86,51.60,5.89,51.62&datetime=2025-06-01T00:00:00Z/2025-08-31T23:59:59Z&limit=10) | Summer scenes identified including S2C_31UFT_20250829_0_L2A. Screen cloud masks before using field colours or canopy extent. Imagery not inspected. Too coarse for individual homes. |
| [Local photo history](https://parochiemmvdk.net/wp-content/uploads/2022/12/komplo_nummer_jubileum_2022_lr.pdf#page=22) | Check tower profile, brickwork and mill details against recent ground photos. Use as reference only. Keep private interiors fictional. |

Address points from [PDOK](https://api.pdok.nl/bzk/locatieserver/search/v3_1/free?q=Oploo&fq=type:woonplaats) guide inspection only. Confirm the building visually. [Church](https://www.monumenten.nl/monument/519226) at Grotestraat 14, [windmill](https://www.molendatabase.nl/molens/ten-bruggencate-nr-01951) at Vloetweg 2 and [watermill](https://www.molens.nl/ontdek-molens/alle-molens/watermolen-te-oploo) at Watermolenstraat 2. Model the spire, sails and waterwheel by hand where generated shapes fail.

## Phase 4 implementation notes

The co-op build supports private matches with a host and one to seven guests. The project already uses GameObjects and a custom 60 Hz survival simulation. Netcode for GameObjects 2.14.0 carries input and state messages. Multiplayer Services 2.6.0 creates private online sessions using Unity Relay. The linked Unity Cloud project is named Game. The direct LAN mode needs no cloud credentials.

The host owns the roster, round changes, zombies, damage, revive progress and purchase decisions. Clients move locally and report their positions with input at up to 30 Hz plus button presses. The host checks movement distance and sends state at up to 20 Hz. Budget for eight people and 24 active walkers with a budget of 36 KB/s per guest for snapshots including poses and equipment, before transport overhead. Treat this as trusted co-op. The movement checks do not protect competitive play.

Protocol 43 reserves disconnected guests for 120 seconds on the host. A returning connection presents its original in-memory ticket. A name or room code alone cannot claim a slot after launch. A host without guests can continue until the last reservation expires. Host migration and matchmaking remain open. Local co-op records use per-match counters to avoid double credit after a rejoin.

Spawn selection rotates through living teammates. Arrival spacing scales by 1 / (1 + 0.22 per extra player). From rounds 5 through 15 the additional enemy budget for each player above four gradually drops to half weight. At round 20 the eight-player total is 384 with a simultaneous cap of 24. Check the pacing with human squads spread across the village before treating these numbers as final.

The survivor models use shaped garment meshes, a fabric shader and blended poses. The host simulates grenades and decoys for each player, broadcasts blasts, and sends fairground damage and exit boards. Colour-coded teammates carry their current weapon and attachment. Tab shows the scoreboard and transport RTT. Downed survivors have 30 seconds to crawl and shoot before spectating until the next round. A successful rescue restores their loadout.

## Production order and exit tests

0. Survey and design — review map overlay, mark gaps and check pilot boundary, minimum PC and frame target.
1. Foundation — create Unity project after planning. Verify two players can walk in sync and use the third-person camera in narrow spaces.
2. First walk — build the central streets in daylight. Check ten distributed corners against BGT, investigate offsets above 1 m and record exceptions. Pass local recognition test.
3. Survival — one zombie type and a first-person arcade sidearm. Reach round six, lose and restart without reloading the application.
4. Co-op — test a private match with revives, late disconnects and synchronized rounds from two to eight players.
5. Progression — test a meaningful choice between opening another street or upgrading equipment. Keep the last zombie reachable.
6. Village centre — finish the named landmarks, check the perimeter and test with players spread apart. Repeat recognition at sunset and night.
7. Optional content — add church bell events and secrets after repeated playtests.
8. Release — benchmark the busiest round, test a clean Windows install, verify asset rights and include source credits.

## Six-zone playtest

Use Oploo-map.html to compare the proposed zones against the survey. Regenerate with python survey.py. Prices are starting values for playtesting. Map numbers identify locations and do not prescribe purchase order.

| Zone | Points | Proposed interior and purpose |
|---|---:|---|
| 1 House | Free | Spawn, shop and freely accessible east garden |
| 2 Grotestraat | 750 | Outdoor connection to the north and south |
| 3 De Korenbloem | 1,000 | Windmill power switch |
| 4 Sint Matthias | 1,500 | Church hall, graveyard, bell tower and fictional crypt |
| 5 De Oude Heerlijkheid | 1,250 | Community hall, bell structure and forecourt |
| 6 Watermolen | 2,000 | Small bridge, Tôntje d’n Dwerg statue and watermill upgrade station |

Start at House, open Grotestraat and let the team choose its next branch. After both endpoints open, test a fictional tunnel between the church and watermill. Compare return times to the shop with and without the shortcut. The drawn route is schematic. Test that all zones connect at street level before placing barriers. Keep unshaded land as background scenery.

## 1440p performance target

Aim for 100+ rendered FPS at native 2560 × 1440 on Juul’s Radeon RX 6900 XT, Ryzen 7 3700X and 32 GB RAM. This allows 10 ms per frame. Windows reported 60 Hz during setup. Measure uncapped with VSync off for the benchmark and record the actual display refresh separately.

The December 16, 2026 solo daylight baseline used a clean extraction of the Windows ZIP. The controller walked from House through the garden, along Grotestraat, past the community hall and to the church. Each run rendered to a 2560 × 1440 target at scale 1 after a five-second warmup. The map and HUD were hidden. The offscreen test excludes presentation and measures total frame throughput. The normal player caps rendering at 144 FPS.

| 90-second run | Frames verified | Average FPS | 1% low FPS | 99th percentile frame time |
|---|---:|---:|---:|---:|
| 1 | 77,096 | 856.6 | 453.3 | 1.91 ms |
| 2 | 77,041 | 856.0 | 448.8 | 1.92 ms |
| 3 | 76,637 | 851.5 | 449.9 | 1.94 ms |

Repeat with normal presentation at the mills during the busiest eight-player round at dusk. Record separate CPU and GPU times alongside the frame statistics. Target at least 100 FPS average on each run. Profile AI updates, shadow distance and foliage first. Preserve landmark silhouettes when reducing mesh detail.

## Oploo recognition checklist

Build and review each facade in daylight before adding damage. Compare pavement-level views from both directions against recent photographs. Match eave heights, roof ridges, window spacing, brick courses, paving edges and the distances between buildings. Keep interiors fictional. Use the actual 3DBAG shells as a starting point and log differences between imagery dates. Keep source photos as references only.

- House — the attached garden immediately east is playable from the start. Check continuous access from the back door and camera clearance along the garden edge.
- [De Oude Heerlijkheid](https://companyinfo.nl/organisatieprofiel/verhuur-en-exploitatie-van-onroerend-goed-niet-van-woonruimte/stichting-gemeenschapshuis-de-oude-heerlijkheid-oploo-oploo-17132879-171328790000) — match the long community hall roof and entrance at Grotestraat 12. Compare [archive photographs](https://www.oozo.nl/historische-fotos/sint-anthonis/oploo/oploo) with present-day views before detailing the facade.
- [Sint Matthias](https://www.monumenten.nl/monument/519226) — preserve the three-stage brick tower, pointed windows, buttresses and transepts. Include the graveyard to the east with fictional inscriptions.
- [De Korenbloem](https://www.molendatabase.nl/molens/ten-bruggencate-nr-01951) — model the enclosed post mill and sails, checking the silhouette from Grotestraat.
- [Watermolen](https://www.molens.nl/ontdek-molens/alle-molens/watermolen-te-oploo) — keep the small bridge and [bronze Tôntje d’n Dwerg](https://woneninoploo.nl/) visible on approach. The bridge, statue, garden and graveyard markers follow local feedback and need field confirmation.

Run an unlabelled walkthrough with Oploo residents. Record each missed landmark, correct the model and repeat after dark. Street-level recognition remains unverified until this test.

## Street reference pass

Use the supplied street views as visual references only. The rooflights, projecting bay, white transoms, garden hedge and detached garage define House from the street. Preserve the west entry and southeast garden gate when refining the facade. The house interior is original.

Review the painted windmill sign and green trim from the circular path. Check the clock faces, paired nave windows and stair turret from both sides of Sint Matthias. Check the central dormer, glazed bays and freestanding bell structure at De Oude Heerlijkheid. The placement of architectural details is estimated from the photographs.
