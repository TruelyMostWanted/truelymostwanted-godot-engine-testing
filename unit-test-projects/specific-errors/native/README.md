# native: CraftingErrors (GDExtension)

The crafting function of the guide specific-errors in C++: `CraftingErrors`, a `RefCounted` registered by a small GDExtension. It returns new values of `Error` through [godot-cpp](https://github.com/godotengine/godot-cpp).

| Method | What it does |
|---|---|
| `setup(recipe_unlocked, wood, item_count)` | Sets what the player has. |
| `craft_item() -> Error` | `ERR_LOCKED`, `ERR_NOT_ENOUGH`, `ERR_FULL` or `OK`, as in the guide. |
| `general_error(error) -> int` | The general error from the low 8 bits. |

`scripts/gd/Test.gd` calls it from GDScript and skips these checks if the extension is not built.

## Build (Windows, editor of our engine)

`tools/run-checks.ps1` runs `build.ps1` before the import of this project (not with `-NoBuild`). By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine (`--dump-extension-api --dump-gdextension-interface-json`), so `Error` has the new values,
   - builds with SCons (`platform=windows target=template_debug gdextension_dir=api`) into `bin/`,
   - writes `specific_errors.gdextension` (not committed: without the DLL the editor prints an error for it).
3. Run the checks: `tools/run-checks.ps1 -Godot <engine exe> -Feature specific-errors`, or open `scenes/test_gd.tscn`.

Needs Python, SCons and MSVC (same as the engine build). Only GDScript: the class is native, so there is no C# part. Other platforms: change `platform`/`arch` in `build.ps1` and add the library line to the `.gdextension`.

The sources were compiled with godot-cpp commit `7d69bf2` (4.8-stable).

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.
