# native: the C++ code of the guide Charts (GDExtension)

The C++ blocks of the wiki guide [Charts](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Charts) as a small GDExtension: `MatchOver`, `WeaponMenu`, `IncomeMenu`, `HeroMenu`, `DamageOverlay`, `BossMark`, `BarNumbers` and `WaveEditor`, all in `src/match_over.h` and `src/match_over.cpp`. They reach the charts by name with `call()`, `get()`, `set()` and `connect()`, so they also build with a godot-cpp that does not know the charts.

`scripts/gd/TestNative.gd` calls each method and compares the series with those of the GDScript example (`minimal-test-projects/charts/scripts/gd/Example.gd`); `scripts/gd/Test.gd` runs it after its own tests. While the library is not built, it prints `SKIP` and checks nothing.

## Build (Windows, editor of our engine)

`tools/run-checks.ps1` runs `build.ps1` before the import of this project (not with `-NoBuild`). By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine, so the bindings match the engine,
   - builds with SCons into `bin/`,
   - writes `charts.gdextension` (not committed: without the DLL the editor prints an error for it).
3. Import the project once: `<engine exe> --headless --path .. --import`. A fresh copy loads an extension only after that.
4. Run the checks: `tools/run-checks.ps1 -Godot <engine exe> -Feature charts`, or open `scenes/test_gd.tscn`.

Needs Python, SCons and MSVC (same as the engine build). Other platforms: change `platform` and `arch` in `build.ps1` and add the library line to the `.gdextension`.

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.

## Different from the guide

- Paths: `res://resources/volume_curve.tres` and `user://charts_waves.tres`.
- Code that the guide shows without a function is a method here, of the class whose chart it changes.
- `_bind_methods()` binds the methods, so that the GDScript check can call them.
- `DamageOverlay::add_damage()` and `WaveEditor::undo_change()` stand for the fight and the undo button of the game.

## License

Own work, under the [license of this repository](../../../LICENSE).
