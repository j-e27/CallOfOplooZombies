# Call of Oploo Zombies — Claude project instructions

- Project root: `D:\Projects\Unity\CallOfOplooZombies`
- Unity project: `Game/` (Unity 6000.7.0f1); gameplay C#: `Game/Assets/Oploo/`; scene: `Game/Assets/Scenes/Oploo.unity`.

## Commits and releases

Follow the [shared workflow](AGENTS.md). Commit and push completed work automatically. After substantial changes, ask whether to release unless the user has already decided.

## Blender MCP

- The project-local `.mcp.json` configures the `blender` MCP server (Blender Lab MCP). It connects to Blender on `127.0.0.1:9876`.
- Use the Blender MCP tools for 3D models, materials, scenes, and Blender asset work. Call `get_objects_summary` before editing, and do not send requests directly to port 9876.
- Blender is installed at `D:\Programs\Blender Foundation\blender-5.3.1-windows-x64\blender.exe`. The bridge requires Blender to be running with online access; launch it with `blender --online-mode` or start the MCP bridge from Blender's add-on preferences.
- Only one Blender process should be open at a time.

## Unity workflow

- Keep changes scoped and feature-focused. Read only the directly relevant files, preserve Unity `.meta` files and GUIDs, and check the Unity Console or build log after script edits.
- For gameplay, balance, builds, and the scripted survival test, use the project's existing build/test workflow and report which checks actually ran.
