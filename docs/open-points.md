# Open points

What still needs work or a check, written down on 26 December 2026 for version 0.1.16. Remove a point once it is done and checked in the game.

## To fix

- **High and Ultra crash with the new light.** In a window the game loses the graphics card within half a minute (`d3d12: Device removed reason (887a0007)`): 5 of 5 runs on Ultra and 1 of 1 on High, on an RX 6900 XT with driver 32.0.21043.12001. Medium and version 0.1.15 did not crash. Tests in `-batchmode` miss it. To repeat it, start the player with `-oplooTest -screen-fullscreen 0 -screen-width 1280 -screen-height 720`, and add `-oplooWithout` to find the effect behind it.
- **Ultra got slower.** On the test PC (RX 6900 XT, 2560 × 1440) a crowd went from 193 to 118 fps and combat from 133 to 91 fps, one run each. The slowest 1% of frames in a wave went from 10.2 to 15.0 ms. Bounced light is the suspected cause, but this is not measured yet. Very low hardly changed. Measure with `-oplooCombatPerf` and `-oplooQuality`, with no other heavy programs open.
- **Medium got slower too**, from 403 to 314 fps in the quick benchmark. The new trees and roofs are the suspected cause.
- **Roofs:** small gaps at some corners, and one strip of roof that hangs past a wall on Grotestraat. A fix is ready on the branch `claude/project-thread-qsah9r` (commit 115bfed). It builds, but nobody has looked at it in the game yet.
- **Dead zombies** sometimes fold their legs too far, mostly against a wall or after a headshot. Some ankles show a dark gap.
- **Zombies hit by the bus** still use the old fixed fall.
- **The combat check fails on its own limit.** The survival test with `-oplooCombatPerf` ends in `passed=False`, because it wants 8 zombies at once and reaches 6 (`NightWatchPlayer.cs`). Without that option it passes.

## To check

- **Graphics cards without ray tracing** on High and Ultra. They should fall back to the old even light, but this was never tried on such a card.
- **Dead zombies on Low, Medium and High.** Only Very low and Ultra were tested.
- **Online play over two internet connections**, including the new bodies and lost limbs. So far two copies ran on one PC.
- **A crawling zombie** may still be hit on the lower legs it has lost. This was seen in the code and not tried.
- **Blood after a grenade:** one mark behind the garden path looked upright. Look at it up close.

## Ideas for later

From a review of version 0.1.15 against big commercial games:

- **Goal and story:** a main quest, an intro and an ending, and survivors who speak.
- **Controller:** it works in the menus, but walking, aiming and shooting need a mouse and keyboard. There is no vibration.
- **A reason to come back:** levels, unlocks, challenges and achievements.
- **Online play:** let the match go on when the host leaves, and add voice chat.
- **Release:** a signed installer without the Windows warning, crash reports, more languages than English, and a Steam page.
