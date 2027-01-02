# Infected and survivors

These scripts build the zombie bodies and their movement from freely licensed sources.

| Script | Makes |
| --- | --- |
| `build_zombies.py [0-5] [survivor]` | `Game/Assets/Oploo/Resources/Hollow/infected*.bytes`, `survivor.bytes` and their textures |
| `build_farmer.py` | `Game/Assets/Oploo/Resources/Hollow/farmer.bytes` and its textures, out of `infected1` |
| `build_sparrow.py` | `Game/Assets/Oploo/Resources/Sparrow` |
| `build_pig.py` | `Game/Assets/Oploo/Resources/Pig` |
| `build_motion.py` | `Game/Assets/Oploo/Resources/Hollow/motion.bytes` |

The farmer, the hell mus and the pig need no other sources, but do need `scipy` and `scikit-image`.
`build_motion.py` needs `scipy` too.
The others need Python 3.13 with `bpy`, `numpy` and `pillow` from PyPI, and the three source repositories below,
checked out as `<owner>/<name>` under the folder named by `OPLOO_CHARACTER_SOURCES`.
`build_motion.py` also reads `AnimationLibrary_Godot_Standard.glb` and `UAL2_Standard.glb` from the subfolder `quaternius`.

## Sources and licences

| Source | Used for | Licence |
| --- | --- | --- |
| [makehumancommunity/makehuman](https://github.com/makehumancommunity/makehuman) (assets only) | Body shapes, jaw weights | CC0 1.0 |
| [ffunch/vrm-avatar-maker](https://github.com/ffunch/vrm-avatar-maker) `web/assets` (MakeHuman community assets) | Base mesh, clothes, shoes, hair, teeth, eyes, skin photos, skeleton | CC0 1.0 |
| [CMU Graphics Lab Motion Capture Database](http://mocap.cs.cmu.edu), BVH from [una-dinosauria/cmu-mocap](https://github.com/una-dinosauria/cmu-mocap) | Walks, runs, falls and standing | Free for all uses, including commercial products. The data itself may not be resold |
| Universal Animation Library [1](https://opengameart.org/content/universal-animation-library) and [2](https://opengameart.org/content/universal-animation-library-2) Standard, by Quaternius | Attacks, hits, one fall, one standing pose, reloading | CC0 1.0 |

The data used in this project was obtained from mocap.cs.cmu.edu.
The database was created with funding from NSF EIA-0196217.

MakeHuman's own `zombieWalk1.bvh` is AGPL and is not used.
