# Open points

## Multiplayer checks after 0.1.19

- **Online host transfer.** The [three-player test](../Game/Testing.md#host-transfer) passed on LAN with three local players and a bot. Repeat over separate internet connections. Check the return to the lobby, the new host, the bot and the next match. Normal host departure ends the live match. A crash can still close the room.
- **PvP health.** [The two-player test](../Game/Testing.md#pvp) covers 150 HP in Team Deathmatch and 100 HP in the other modes. Check 200 HP with bots and human players, including respawns.

## Earlier findings from 0.1.16

These observations and timings date from 26 December 2026. Reproduce them on the current build before treating them as current results. See [performance checks](../Game/Testing.md#performance-checks) for the test options.

### To fix

- **Bounced light crashes, so it is off in 0.1.16.** It was made for High and Ultra. In a window the game loses the graphics card within half a minute (`d3d12: Device removed reason (887a0007)`), in every run with it on an RX 6900 XT with driver 32.0.21043.12001, also with no other game open. Without it every run passed. The reflections are not the cause. Three short fights with it on did not crash, so it may need the many pictures that the test takes. Tests in `-batchmode` miss it. To repeat it, start the player with `-oplooTest -oplooBounce 3 -screen-fullscreen 0 -screen-width 1280 -screen-height 720`. Turn it back on in `GraphicsLevel.cs` only after that passes several times.
  - Known so far: High and Ultra both crash. Leaving out the mirrors, the reflection probes or the fill does not help. Memory is not full (2.1 of 16.3 GB). A window of 960 × 540 crashes too.
  - A guess, not confirmed: each test picture renders the view about 40 extra times in one frame so that the light can settle, and that may be too much for the driver.
  - Next, always in a window: try `-force-gfx-jobs off`; try `-oplooBounce 1`; try `-force-d3d12-debug`, which names the last work of the graphics card but needs the Graphics Tools of Windows; and play longer fights with `-oplooHorde -oplooQuality 5 -oplooBounce 3`. If only the pictures crash, render them one per frame in the test. None of this has been run yet. The crash can make the screen flicker, so do it when nobody uses the PC.
- **Ultra is slower in fights.** On the test PC (RX 6900 XT, 2560 × 1440) combat runs at 108 fps, against 133 before the new light and nature. The slowest 1% of frames in a wave take 11.3 ms, against 10.2, and the longest frame took 82 ms. A crowd is nearly back, at 187 fps against 193. All of these are single runs, and the processor was already busy before the Ultra run. With bounced light it was 118 fps in a crowd and 91 in combat. Measure with `-oplooCombatPerf` and `-oplooQuality`, with no other heavy programs open.
- **Medium got slower too**, from 403 to 314 fps in the quick benchmark. The new trees and roofs are the suspected cause.
  - A first step for Medium and Ultra is on the branch `claude/project-thread-qsah9r` (commit 4dcd48d): trees up close throw their shadow from the larger leaf cards, and gutters, roof boards and roof metal throw none. It passes a compile check only. It has not been built, run, looked at or measured.
  - Next: build that branch and compare it with the 0.1.16 player, twice each and in turns: `-oplooSurvivalTest -oplooCombatPerf -oplooQuality 5`, and `-oplooBenchmark -oplooQuick` on levels 3 and 5. Then add `-oplooWithout mirrors` and `-oplooWithout smooth` on Ultra to see what those cost. Check in the pictures that the tree shadows still look right.
- **Roofs:** small gaps at some corners, and one strip of roof that hangs past a wall on Grotestraat. A fix is ready on the branch `claude/project-thread-qsah9r` (`Roofs.cs`, commit 4dcd48d, which already holds main up to 03bc18c). An earlier build of it had no errors, but nobody has looked at it in the game yet.
  - Next: build the branch, run the smoke test and the [windowed check](../Game/Testing.md#performance-checks), and look at `CrossWest.png`, `GrotestraatNorth.png` and `GrotestraatFar.png`. Merge it into main if they look right. This does not depend on the bounced light.
- **Dead zombies** sometimes fold their legs too far, mostly against a wall or after a headshot. Some ankles show a dark gap.
- **Zombies hit by the bus** still use the old fixed fall.
- **The combat check fails on its own limit.** The survival test with `-oplooCombatPerf` ends in `passed=False`, because it wants 8 zombies at once and reaches 6 (`NightWatchPlayer.cs`). Without that option it passes.

### To check

- **Graphics cards without ray tracing**, once bounced light is back. They should fall back to the even light, but this was never tried on such a card.
- **Dead zombies on Low, Medium and High.** Only Very low and Ultra were tested.
- **Online play over two internet connections**, including the new bodies and lost limbs. So far two copies ran on one PC.
- **A crawling zombie** may still be hit on the lower legs it has lost. This was seen in the code and not tried.
- **Blood after a grenade:** one mark behind the garden path looked upright. Look at it up close.

## Ideas for later

From a review of version 0.1.15 against big commercial games:

- **Goal and story:** a main quest, an intro and an ending, and survivors who speak.
- **A reason to come back:** levels, unlocks, challenges and achievements.
- **Online play.** Preserve the active match when transferring hosts. Version 0.1.19 transfers the lobby only.
- **Release:** a signed installer without the Windows warning, crash reports, more languages than English, and a Steam page.
