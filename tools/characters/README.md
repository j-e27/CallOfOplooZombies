# Infected and survivors

These scripts build the zombie bodies and their movement from freely licensed sources.

| Script | Makes |
| --- | --- |
| `build_people.py [0-11] [survivor0-3] [--draft \| --shape]` | `Game/Assets/Oploo/Resources/Hollow/infected*.bytes`, `survivor*.bytes` and their textures |
| `build_people.py farmer` | The man in dungarees that the farmer is made of, in `Build/Characters` |
| `build_farmer.py` | `Game/Assets/Oploo/Resources/Hollow/farmer.bytes` and its textures, out of that man |
| `build_sparrow.py` | `Game/Assets/Oploo/Resources/Sparrow` |
| `build_pig.py` | `Game/Assets/Oploo/Resources/Pig` |
| `build_motion.py` | `Game/Assets/Oploo/Resources/Hollow/motion.bytes` |

The hell mus and the pig need no other sources, and neither does the last step of the farmer. They do need `scipy` and `scikit-image`.
The others need Python 3.13 with `bpy`, `numpy` and `pillow` from PyPI, and the source repositories below,
checked out as `<owner>/<name>` under the folder named by `OPLOO_CHARACTER_SOURCES`.

## Sources and licences

| Source | Used for | Licence |
| --- | --- | --- |
| [microsoft/Microsoft-Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) | Bodies, faces, clothes, hair and photo textures of the infected and survivors | MIT, see below |
| [makehumancommunity/makehuman](https://github.com/makehumancommunity/makehuman) (assets only) | Body shapes, jaw weights | CC0 1.0 |
| [ffunch/vrm-avatar-maker](https://github.com/ffunch/vrm-avatar-maker) `web/assets` (MakeHuman community assets) | Base mesh, clothes, shoes, hair, teeth, eyes, skin photos, skeleton | CC0 1.0 |
| [CMU Graphics Lab Motion Capture Database](http://mocap.cs.cmu.edu), BVH from [una-dinosauria/cmu-mocap](https://github.com/una-dinosauria/cmu-mocap) | Walks, runs and falls | Free for all uses, including commercial products. The data itself may not be resold |

The data used in this project was obtained from mocap.cs.cmu.edu.
The database was created with funding from NSF EIA-0196217.

MakeHuman's own `zombieWalk1.bvh` is AGPL and is not used.

`build_people.py` only needs these folders of Rocketbox: `Export` and `Textures` of the avatars named in its `VARIANTS`,
`FARMER` and `SURVIVORS`. A sparse checkout saves several gigabytes. The notice of its licence must stay with the files and the game:
[Rocketbox-LICENSE.txt](../../Game/Assets/Oploo/Resources/Hollow/Rocketbox-LICENSE.txt).
