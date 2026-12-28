# native: StartCounter (GDExtension)

The start counter of the guide [User-Data-Folder](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/User-Data-Folder) in C++: it counts in `user://save.txt` how often the game was started and prints the folder.

## Build (Windows or Linux, editor of our engine)

By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine, so the bindings match the engine,
   - builds with SCons into `bin/`,
   - writes `user_folder.gdextension` (not committed: without the library the editor prints an error for it).

Needs Python, SCons and a C++ compiler (same as the engine build).

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.
