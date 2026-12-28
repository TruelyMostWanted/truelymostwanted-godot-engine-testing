# native: ShopItemNative (GDExtension)

Rows loaded into a native C++ class: `ShopItemNative` (the #471 Item fields, two enums, a limiting setter) registered by a small GDExtension. The guide example is `minimal-test-projects/load-rows-into-your-own-classes/scripts/gd/ExampleNative.gd`.

## Build (Windows, editor of our engine)

By hand:

1. Build the engine (`truely/build.ps1`), you need `bin/godot.windows.editor.x86_64.mono.console.exe`.
2. Run `./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe` in this folder. It
   - clones [godot-cpp](https://github.com/godotengine/godot-cpp) (`master`) into `godot-cpp/`,
   - dumps `api/extension_api.json` and `api/gdextension_interface.json` from OUR engine (`--dump-extension-api --dump-gdextension-interface-json`), so the bindings match the engine,
   - builds with SCons (`platform=windows target=template_debug gdextension_dir=api`) into `bin/`,
   - writes `user_class_rows.gdextension` (not committed: without the DLL the editor prints an error for it).

Needs Python, SCons and MSVC (same as the engine build). Only GDScript: the class is native, so there is no C# part. Other platforms: change `platform`/`arch` in `build.ps1` and add the library line to the `.gdextension`.

`godot-cpp/`, `api/`, `bin/` and `*.gdextension` are ignored by git.

## Why the array is typed at runtime

In your own project write `var items: Array[ShopItemNative] = []`.

Not covered: hot reload of the native class (a C++ class is fixed until the library is rebuilt and the editor restarted).
