# Call of Oploo Zombies

## Commits and releases

- Manage Git for the user. After completing a coherent change, run the relevant checks, review the diff, commit the work and push the current branch to its upstream. No separate reminder or approval is needed unless the user asks to hold off.
- Keep unrelated edits out of the commit. Report the commit, push status and any checks that failed or could not run.
- After a substantial feature, overhaul or batch of fixes, summarize what players will notice and ask whether to publish a GitHub release. Skip the prompt for small changes and when the user has already approved or declined that release.
- Publish only with approval. Follow the [Windows release instructions](tools/installer/README.md) and verify the published installer and update manifest.

## Unity

Follow the [build and test guide](Game/README.md). Keep one Windows player in `Build/Windows` and refresh it in place. Preserve Unity asset GUIDs and their `.meta` files.

## Where files go

- `Game/` is the Unity project. `Survey/` holds the village data, the scripts that turn it into the scene, and the two map pages. Run those scripts from the repository root.
- `tools/` holds the asset generators. Everything for packaging and releasing is in `tools/installer/`.
- `docs/` holds guides, screenshots, open points and ideas. `Design/Proposals/` is the gallery of menu designs.
- Put builds, captures, logs and other scratch output in `Build/`, which Git ignores. Keep the repository root for the readme, the survival guide and agent instructions.
