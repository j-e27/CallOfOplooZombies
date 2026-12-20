# Call of Oploo Zombies • shooting mechanics audit

> Historical document. For the current project, see [development](../../Game/README.md) and [player instructions](../../Survival-guide.md).

The audit predates the combat update. The timing table and audit_cadence.py --legacy describe the former firing loop. See [Gunplay.cs](../../Game/Assets/Oploo/Gameplay/Gunplay.cs) and the [current tests](../../Game/README.md#run-the-checks).

Scope covers the single-player survival code, the latest saved Windows test logs and a separate timing model. This review leaves gameplay unchanged. Links point to the corresponding files in the current tree. The findings describe the earlier build.

## What determines a hit

[Player input](../../Game/Assets/Oploo/Player/NightWatchPlayer.cs) supplies pitch and yaw to the 60 Hz simulation. [NightWatch](../../Game/Assets/Oploo/Gameplay/NightWatch.cs) casts from eye height, samples a separate deterministic spread direction per pellet, checks opaque world colliders on layer 0 and selects the nearest eligible zombie in front of that obstruction. A hit is immediate. The visible tracer has no travel-time effect. Individual pellets can hit different targets. A single pellet cannot pass through a zombie.

[Live damage](../../Game/Assets/Oploo/Gameplay/NightWatch.cs) interpolates from close to far damage, then stays at far damage until the weapon's maximum range. Long barrel multiplies both distances and the cutoff by 1.25. Head multipliers are per pellet. Double Tap doubles non-explosive damage and requests a 25% shorter interval. [Weapon data](../../Game/Assets/Oploo/Gameplay/Gear.cs) is authoritative here. The survival guide's general 8–28 m statement only describes some weapons. The separate Blast helper also uses global distances and is used in splash calculations and several checks.

## Base weapons

Spread is the maximum angular deviation from aim while stationary. ADS means aiming down sights. Damage is per pellet. Shots exactly at the range cap are excluded by the current comparison.

| Weapon | Held fire | Damage near → far | Head | Falloff (m) | Cap (m) | Hip → ADS (degrees) |
|---|---|---|---|---|---|---|
| M1911 | No | 75 → 40 | ×2 | 8–25 | 25 | 2.2 → 0.33 |
| MP5 | Yes | 90 → 40 | ×4 | 8–25 | 25 | 3 → 0.45 |
| Remington 870 | No | 4 × (310 → 15) | ×1 | 3–14 | 15 | 7 → 1.4 |
| AK-74 | No | 150 → 80 | ×5 | 8–28 | 40 | 2.4 → 0.288 |
| RPD | Yes | 150 → 70 | ×4 | 8–28 | 35 | 4 → 0.6 |
| M9 | No | 110 → 60 | ×3 | 8–25 | 25 | 2 → 0.3 |
| .44 Magnum | No | 450 → 120 | ×4 | 8–25 | 25 | 2.8 → 0.336 |
| MP40 | Yes | 85 → 50 | ×3 | 8–25 | 25 | 3.2 → 0.48 |
| AN-94 | No | 120 → 75 | ×5 | 8–28 | 40 | 2.2 → 0.264 |
| M16A1 | No | 170 → 100 | ×5 | 8–28 | 40 | 2.6 → 0.312 |
| AA-12 | No | 4 × (150 → 20) | ×1 | 3–14 | 15 | 8 → 1.76 |
| DSR-50 | No | 800 → 200 | ×8 | 20–60 | 65 | 5 → 0.05 |

[Spread modifiers](../../Game/Assets/Oploo/Gameplay/NightWatch.cs) include a 40% movement penalty, a 22% grip reduction, a 35% Deadshot hip reduction and a 45% reflex ADS reduction. Full ADS takes 150 ms or 95 ms with Quickdraw. Movement while aiming varies by weapon. Sprint stamina, wall collision, stagger, melee, limited reserves, manual and automatic reload, weapon swapping, perk modifiers, upgrades and destructible fair props already exist.

## Recommended work in order

1. **Fix input and cadence.** A held trigger is sampled once per rendered frame and cleared on the first simulation tick. Cooldown is clamped to zero, losing partial ticks. Retain held input across catch-up ticks, buffer single presses separately, and carry over unused time without banking shots during idle time. Verify the same shot count within one shot at 30, 45, 60 and 144 FPS over ten seconds with unlimited ammunition. Use actual Unity instrumentation to confirm the model below.
2. **Implement weapon fire modes.** Repeat is one flag on the base weapon. AA-12 AUTO SHOTGUN, the upgraded M16 FULL-AUTO and AN-94 HYPERBURST currently fire one shot per press. Define semi, auto and burst modes per upgrade. Test tap, hold, release, last rounds, reload interruption and swapping mid-burst.
3. **Unify shot direction and feedback.** [Camera kick](../../Game/Assets/Oploo/Player/NightWatchPlayer.cs) and [crosshair expansion](../../Game/Assets/Oploo/Player/NightWatchPlayer.cs) are visual. The next pellet still uses unmodified player aim with the same spread at a given movement and ADS state. Add recoverable muzzle climb and small horizontal variation to the simulation. Keep visual kick from applying twice. Drive the reticle from the actual cone. Test a stationary wall burst, a pause and a compensated burst.
4. **Use real impact points.** [Effects](../../Game/Assets/Oploo/Presentation/WatchView.Fx.cs) cast another center ray up to 55 m and cap tracer and explosion placement around 25 m. A 15 m shotgun and a 65 m sniper can therefore give misleading feedback. Send the actual pellet endpoints and normals to effects. Test near cover, misses and a 50 m sniper hit.
5. **Correct explosive splash.** [Splash](../../Game/Assets/Oploo/Gameplay/NightWatch.cs) runs on a direct zombie hit at the zombie origin. A floor or wall impact can show an explosion without dealing nearby damage. There is no cover check or player blast damage in that routine. Use the actual impact point, check line of sight and define the desired self-damage rule. Test open ground, a solid wall and point-blank shots.
6. **Improve zombie hit detection.** The current upright proxy uses a radius of roughly 34 cm, a vertical band and a head threshold above 1.4 m. It can disagree with the animated head, especially during leaning, climbing and staggering. Use animated head, torso and limb volumes. Add reduced-damage penetration through aligned zombies and selected thin materials if desired. Verify thick cover still blocks hits and a single pellet cannot pay twice for the same target.
7. **Add handling tradeoffs.** Sprint changes movement and presentation but does not gate the trigger. Swaps cancel reload immediately and have no dedicated firing delay. Eleven guns share a 1.35 s reload, with the RPD at 4.8 s. Add sprint-to-fire and raise times, tactical versus empty reloads, shell-by-shell loading for the 870, and distinct revolver handling. Add aim flinch, scoped zoom and hold-breath if desired.
8. **Expand player options.** [Bindings](../../Game/Assets/Oploo/Player/OplooBindings.cs) have no dedicated crouch, prone, jump, vault, grenade or tactical equipment actions. Start with crouch and throwable crowd control. Test route bypasses and zombie reach before adding vaulting. Bullet travel and gravity are lower priority for this compact hitscan map.

## Timing reproduction and limits

Run `python tools/audit_cadence.py --legacy` from the repository root. The [model](../../tools/audit_cadence.py) uses the current catalogue intervals and single-precision timer arithmetic. It models one uninterrupted minute of held fire at constant frame rates, ignoring reloads and ammunition limits. These are predicted shot counts, not recorded in-game frame traces.

| Weapon | Nominal shots/min | 30 FPS | 45 FPS | 60 FPS | 144 FPS |
|---|---:|---:|---:|---:|---:|
| MP5 | 600 | 450 | 451 | 515 | 515 |
| Upgraded MP5 | 800 | 600 | 675 | 720 | 720 |
| RPD | 462 | 450 | 450 | 450 | 450 |
| Upgraded RPD | 600 | 450 | 451 | 515 | 515 |
| MP40 | 632 | 600 | 600 | 600 | 600 |
| Upgraded MP40 | 750 | 600 | 675 | 720 | 720 |

The original survival test reported successful roster, spread data, ADS movement, damage examples and reload checks. [Existing checks](../../Game/Assets/Oploo/Gameplay/Gear.cs) validate parameter ranges and deterministic sampling, but do not establish that the camera, damage ray and visual impact agree or that sustained fire is independent of frame rate. No new Unity playthrough was performed for this audit.
