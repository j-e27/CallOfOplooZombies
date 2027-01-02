# Film kit

Films the update video. It lives on this branch only and is never merged into main.

1. `pc/build.ps1 -Checkout <spare worktree> -Commit <main> -Kit <this folder>` builds the film version.
2. `pc/film.ps1 -Shots all -Out test -Step 20 -Scale 1` is a quick test. Without Step and Scale it films for real. It stops when somebody uses the PC.
3. `pc/restore.ps1` puts the settings back, always afterwards.
4. `pc/encode.ps1 -Out take1` makes one video per shot.
5. In `edit/`, with the videos and .tsv files in `enc/`: `caps.py`, `mix.py`, then `video.py 16 slow out.mp4`. `plan.py` holds the cut list.

`edit2/` is the cut of the whole-game video (same steps as `edit/`).

Encode with ONE Blender at a time and never while the game films. Several at once used up the memory and very likely crashed the PC three times.

Camo pictures: `pc/film.ps1 -Shots camos -Out camos1` saves 1920x1080 png files of guns with a camo in `camos1/camos` (list in `CamoStills`, TrailerNew.cs). It takes about a minute and needs no Blender.
