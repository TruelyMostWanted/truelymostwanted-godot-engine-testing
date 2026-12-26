extends RefCounted
## Runs a scene once more with the other physics engine. The engine is chosen before a project starts, so that needs a second
## process. The project settings name ENGINE_FILE as their override.

const ENGINE_SETTING: String = "physics/3d/physics_engine"
const ENGINES: Array[String] = ["Jolt Physics", "GodotPhysics3D"]
const ENGINE_FILE: String = "user://other_physics_engine.cfg"
const ARGUMENT: String = "--other-engine"


## Whether this process can start the second one, and is not the second one itself.
static func can_run() -> bool:
	return OS.has_feature("pc") and not OS.get_cmdline_user_args().has(ARGUMENT)


static func get_current() -> String:
	return ProjectSettings.get_setting(ENGINE_SETTING)


static func get_other() -> String:
	return ENGINES[1 - ENGINES.find(get_current())]


## Prints what the second process printed. Returns its exit code, -1 if it did not use the other engine.
static func run(scene: String) -> int:
	var file := ConfigFile.new()
	file.set_value("physics", "3d/physics_engine", get_other())
	if file.save(ENGINE_FILE) != OK:
		return -1
	var output: Array = []
	var args: PackedStringArray = ["--headless", "--path", ProjectSettings.globalize_path("res://"), scene, "--", ARGUMENT]
	var code: int = OS.execute(OS.get_executable_path(), args, output, true)
	DirAccess.remove_absolute(ENGINE_FILE)
	var text: String = "".join(output)
	print(text)
	return code if text.contains("== physics engine: %s" % get_other()) else -1
