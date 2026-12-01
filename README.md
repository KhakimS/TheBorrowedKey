# The Borrowed Key (DungeonEscape)

A 2D dungeon-escape game made in Unity by a small team.

## Requirements
- **Unity 2022.3.62f1** (exact version - install it through Unity Hub)
- **Git** (Git for Windows includes Git LFS)

## First-time setup
1. Clone the repo.
2. Run the setup script once, from the repo root:
   - Windows: double-click `setup.bat`
   - Mac/Linux: `./setup.sh`
3. Open the folder in Unity Hub (Add -> select this folder) with 2022.3.62f1.
   The first open is slow because Unity rebuilds `Library/`.

If Unity can't find UnityYAMLMerge automatically, the setup script will tell you; scenes
will then merge as plain text, which still works but conflicts more often.

## Folder layout
- `Assets/Scenes` - scenes (one person edits a scene at a time!)
- `Assets/Prefabs` - reusable objects; put anything shared here instead of in the scene
- `Assets/Scripts` - C# code
- `Assets/Editor` - editor-only tools
- `Assets/Resources` - only things loaded by name at runtime (everything here ships in the build)
- `Assets/Art`, `Assets/Audio` - sprites and sounds actually used by the game

## Team rules
- Never commit `Library/`, `Temp/`, `Builds/` (they're git-ignored).
- Never delete or rename `.meta` files by hand; move assets inside the Unity editor.
- Don't push straight to `main`: make a branch, open a pull request.
- Before committing: save the scene (Ctrl+S) and pull first.
- Builds are shared via GitHub Releases / the team drive, not git.
- Raw third-party art packs live outside the repo; copy only what you use into `Assets/Art`.
