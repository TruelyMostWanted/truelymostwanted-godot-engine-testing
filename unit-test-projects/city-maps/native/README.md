# native: Game (GDExtension)

The C++ class `Game` of the guide [City Maps](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/City-Maps), steps 4 to 11. godot-cpp knows the map classes by name only, so it reaches them with `call()`, `get()`, `set()` and `connect()`. `scripts/gd/TestNative.gd` calls it; `scripts/gd/Test.gd` runs it after the GDScript tests.

## Build (Windows, editor of our engine)

`tools/run-checks.ps1` runs `build.ps1` before the import of this project (not with `-NoBuild`). By hand:

```powershell
./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe
```

It clones [godot-cpp](https://github.com/godotengine/godot-cpp), dumps the API of our engine, builds with SCons into `bin/` and writes `city_maps_native.gdextension`. Needs Python, SCons and MSVC.

While the library is not built, `TestNative.gd` prints `SKIP`. `godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.

## Differences to the guide

- The methods are bound, so that the check can call them.
- Paths are the ones of this project, the place is the town hall of the invented town.
- `ColorTokenServer` is used only if the engine has it.
