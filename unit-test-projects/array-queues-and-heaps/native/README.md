# native: BattleQueue (GDExtension)

The waiting line and the turn order of the guide array-queues-and-heaps in C++: `BattleQueue`, a `RefCounted` registered by a small GDExtension. It uses `enqueue()`, `dequeue()`, `enqueue_by_priority()` and `dequeue_by_priority()` of `Array` through [godot-cpp](https://github.com/godotengine/godot-cpp).

| Method | What it does |
|---|---|
| `add_to_gate(name)` | The name joins the end of the line. |
| `let_one_in() -> String` | Takes the first name out of the line, `""` if nobody waits. |
| `add_unit(unit, time)` | The unit gets its first turn at `time`. It needs `attack()` and `delay`. |
| `next_turn()` | The unit with the smallest time attacks and comes back after its `delay`. |

`scripts/gd/Test.gd` calls it from GDScript and skips these checks if the extension is not built.

## Build (Windows, editor of our engine)

`tools/run-checks.ps1` runs `build.ps1` before the import of this project (not with `-NoBuild`). By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine (`--dump-extension-api --dump-gdextension-interface-json`), so the bindings match the engine,
   - builds with SCons (`platform=windows target=template_debug gdextension_dir=api`) into `bin/`,
   - writes `array_queues_and_heaps.gdextension` (not committed: without the DLL the editor prints an error for it).
3. Run the checks: `tools/run-checks.ps1 -Godot <engine exe> -Feature array-queues-and-heaps`, or open `scenes/test_gd.tscn`.

Needs Python, SCons and MSVC (same as the engine build). Only GDScript: the class is native, so there is no C# part. Other platforms: change `platform`/`arch` in `build.ps1` and add the library line to the `.gdextension`.

The sources were compiled with godot-cpp commit `7d69bf2` (4.8-stable).

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.
