# native: ClassListReader (GDExtension)

Step 5 of the guide [Command-Line-Runs](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Command-Line-Runs) in C++: `ClassListReader.read_lines()` returns one line per global class. `scripts/gd/TestNative.gd` calls it, `scripts/gd/Test.gd` runs that check first.

## Build (Windows or Linux, editor of our engine)

`tools/run-checks.ps1` runs `build.ps1` before the import of this project (not with `-NoBuild`). By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine, so the bindings match the engine,
   - builds with SCons into `bin/`,
   - writes `class_list_reader.gdextension` (not committed: without the library the editor prints an error for it).
3. Run the checks: `tools/run-checks.ps1 -Godot <engine exe> -Feature command-line-runs`.

Needs Python, SCons and a C++ compiler (same as the engine build). Without the library the check is skipped.

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.
