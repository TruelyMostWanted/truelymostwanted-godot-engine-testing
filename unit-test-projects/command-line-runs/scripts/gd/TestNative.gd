extends FeatureTest
## The list of global classes read in C++: ClassListReader from the GDExtension in native/ (build steps: native/README.md).
## Base of scripts/gd/Test.gd, which calls _run_native_tests(). Skipped while the library is not built.

const NATIVE_CLASS: StringName = &"ClassListReader"


# REQ-10, REQ-14
func _run_native_tests() -> void:
	if not ClassDB.class_exists(NATIVE_CLASS):
		print("  SKIP  C++: ClassListReader is not registered (run native/build.ps1, then import)")
		return
	var reader: RefCounted = ClassDB.instantiate(NATIVE_CLASS)
	var lines: PackedStringArray = reader.call(&"read_lines")
	expect(lines.has("Enemy is in res://units/enemy.gd"), "C++: the list holds the GDScript class Enemy")
	expect(lines.has("Tank is in res://units/Tank.cs"), "C++: the list holds the built C# class Tank")
