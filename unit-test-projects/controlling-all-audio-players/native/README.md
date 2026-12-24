# native: SilentCutscene (GDExtension)

Step 1 of the guide controlling-all-audio-players in C++: `SilentCutscene`, a `Node` registered by a small GDExtension. Its method `start()` stops every player with the name "Steps" through `AudioStreamPlayerServer`, with half a second to fade out. It uses [godot-cpp](https://github.com/godotengine/godot-cpp).

`scripts/gd/Test.gd` calls it from GDScript and skips these checks if the extension is not built.

## Build (Windows, editor of our engine)

`tools/run-checks.ps1` runs `build.ps1` before the import of this project (not with `-NoBuild`). By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine, so the bindings know `AudioStreamPlayerServer`,
   - builds with SCons into `bin/`,
   - writes `controlling_all_audio_players.gdextension` (not committed: without the DLL the editor prints an error for it).
3. Run the checks: `tools/run-checks.ps1 -Godot <engine exe> -Feature controlling-all-audio-players`.

Needs Python, SCons and MSVC (same as the engine build). Only GDScript: the class is native, so there is no C# part.

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.
