extends "res://scripts/gd/TestNative.gd"
## Global classes in runs without the editor: one check per requirement of the engine issue #1472 with the proof "project".
## Each case writes a small project to user://, starts the engine a second time on it and compares exit code and text.
## Errors of the second runs are expected. They stay in the captured text, which is shown only when a check fails.

const ROOT: String = "user://command_line_runs"
## Name of the small projects. Their own user:// folder is removed at the end too.
const CASE_NAME: String = "command-line-runs-case"
const CACHE_FILE: String = ".godot/global_script_class_cache.cfg"
const VERBOSE_LINE: String = "Global classes: "
## The scripts of the wiki guide, in the other project of this repository.
const GUIDE: String = "../../minimal-test-projects/command-line-runs"
## The build of this project.
const BUILD: String = "res://.godot/mono/temp/bin/Debug"
const CSHARP_PROJECT: String = """config_version=5

[application]

config/name="command-line-runs-case"

[dotnet]

project/assembly_name="CommandLineRunsTests"
"""

const PROJECT: String = """config_version=5

[application]

config/name="command-line-runs-case"
run/main_scene="res://main.tscn"

[debug]

file_logging/enable_file_logging=false
file_logging/enable_file_logging.pc=false
"""
const ENEMY: String = """class_name Enemy
extends RefCounted

var health: int = 10
"""
const PRINT_ENEMY: String = """extends SceneTree

func _init() -> void:
	var enemy: Enemy = Enemy.new()
	print("Health: ", enemy.health)
	quit()
"""
const LIST_CLASSES: String = """extends SceneTree

func _init() -> void:
	for entry: Dictionary in ProjectSettings.get_global_class_list():
		print("CLASS ", entry["class"], " ", entry["language"], " ", entry["path"])
	quit()
"""
## Mounts a pack during the run, then lists the classes.
const MOUNT_AND_LIST: String = """extends SceneTree

func _init() -> void:
	print("Mounted: ", ProjectSettings.load_resource_pack("res://extra.pck"))
	for entry: Dictionary in ProjectSettings.get_global_class_list():
		print("CLASS ", entry["class"], " ", entry["language"], " ", entry["path"])
	quit()
"""
const MAIN_SCENE: String = """[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://main.gd" id="1"]

[node name="Main" type="Node"]
script = ExtResource("1")
"""
const MAIN_SCRIPT: String = """extends Node

func _ready() -> void:
	var enemy: Enemy = Enemy.new()
	print("Scene: ", enemy.health)
	get_tree().quit()
"""
const AUTOLOAD_SCRIPT: String = """extends Node

func _ready() -> void:
	var enemy: Enemy = Enemy.new()
	print("Autoload: ", enemy.health)
"""

var _case_count: int = 0


func _run_tests() -> void:
	_test_own_list()
	_run_native_tests()
	if not OS.has_feature("pc"):
		print("  SKIP  second runs (they need a desktop platform to start a second process)")
		return
	_remove_all()
	_test_fresh_copy()
	_test_added_class()
	_test_moved_class()
	_test_renamed_class()
	_test_deleted_class()
	_test_typo()
	_test_broken_class()
	_test_guide_steps()
	_test_every_kind_of_run()
	_test_folders()
	_test_list_of_classes()
	_test_nothing_is_written()
	_test_several_runs()
	_test_damaged_cache_file()
	_test_csharp()
	_test_pack()
	_test_pack_mounted_during_run()
	_test_without_project()
	_test_verbose_line()
	_remove_all()


# REQ-10, REQ-14: this scene is a run from the command line itself.
func _test_own_list() -> void:
	var paths: Dictionary = {}
	for entry: Dictionary in ProjectSettings.get_global_class_list():
		paths[str(entry["class"])] = entry["path"]
	expect_equal(paths.get("Enemy"), "res://units/enemy.gd", "REQ-10: the list holds the GDScript class Enemy")
	expect_equal(paths.get("Tank"), "res://units/Tank.cs", "REQ-14: the list holds the built C# class Tank")


func _test_fresh_copy() -> void:
	var project: String = _make_project()
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "REQ-1: a script in a fresh copy knows the class")
	_expect_run(_check(project), 0, [], ["ERROR"], "REQ-1: a check in a fresh copy knows the class")


func _test_added_class() -> void:
	var project: String = _make_project({"units/boss.gd": "class_name Boss\nextends Enemy\n", "tools/print_enemy.gd": PRINT_ENEMY.replace("Enemy", "Boss")})
	_write_cache(project, {"Enemy": "res://units/enemy.gd"})
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "REQ-2: a class added after the import is found")


func _test_moved_class() -> void:
	var project: String = _make_project({"characters/enemy.gd": ENEMY}, ["units/enemy.gd"])
	_write_cache(project, {"Enemy": "res://units/enemy.gd"})
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "REQ-3: a moved class is found at its new place")
	_expect_run(_check(project, "characters/enemy.gd"), 0, [], ["ERROR"], "REQ-3: the moved file itself has no error")


func _test_renamed_class() -> void:
	var project: String = _make_project({"units/enemy.gd": ENEMY.replace("Enemy", "Monster"), "tools/print_monster.gd": PRINT_ENEMY.replace("Enemy", "Monster")})
	_write_cache(project, {"Enemy": "res://units/enemy.gd"})
	_expect_run(_check(project), 1, ['Could not find type "Enemy" in the current scope.'], [], "REQ-4: the old name is an error")
	_expect_run(_script(project, "tools/print_monster.gd"), 0, ["Health: 10"], ["ERROR"], "REQ-4: the new name works")


func _test_deleted_class() -> void:
	var project: String = _make_project({}, ["units/enemy.gd"])
	_write_cache(project, {"Enemy": "res://units/enemy.gd"})
	_expect_run(_check(project), 1, ['Could not find type "Enemy" in the current scope.'], ["units/enemy.gd"], "REQ-5: the error names the deleted class, not its file")


func _test_typo() -> void:
	var project: String = _make_project({"tools/print_enemy.gd": PRINT_ENEMY.replace("Enemy", "Enemi")})
	var texts: Array[String] = [
		'Could not find type "Enemi" in the current scope.',
		'Identifier "Enemi" not declared in the current scope.',
		'Failed to load script "res://tools/print_enemy.gd" with error "Parse error".',
	]
	_expect_run(_check(project), 1, texts, [], "REQ-6: a typo gives the known text")


# Class page, "On invalid input": a script with errors in its code still counts.
func _test_broken_class() -> void:
	var project: String = _make_project({"units/enemy.gd": ENEMY + "\nfunc attack() -> void:\n\tvar damage: int = = 5\n", "tools/list_classes.gd": LIST_CLASSES})
	_expect_run(_script(project, "tools/list_classes.gd"), 0, ["CLASS Enemy GDScript res://units/enemy.gd"], ["ERROR"], "a class with errors in its code is in the list")
	_expect_run(_check(project, "units/enemy.gd"), 1, ["SCRIPT ERROR"], [], "the check of the class itself shows its errors")


# Steps 2 and 3 of the guide, with the scripts of the example project.
func _test_guide_steps() -> void:
	var guide: String = ProjectSettings.globalize_path("res://").path_join(GUIDE).simplify_path()
	var scripts: Dictionary[String, String] = {}
	for file: String in ["units/enemy.gd", "tools/print_enemy.gd"]:
		scripts[file] = FileAccess.get_file_as_string(guide.path_join(file))
		expect(not scripts[file].is_empty(), "guide: the example has %s" % file)
	var project: String = _make_project(scripts)
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "guide, step 2: print_enemy.gd runs")
	_expect_run(_check(project), 0, [], ["ERROR"], "guide, step 3: the check of print_enemy.gd passes")

	# The C# scripts are copied into this project, so that its build holds them.
	var files: Dictionary[String, String] = {"project.godot": CSHARP_PROJECT}
	for file: String in ["units/Enemy.cs", "tools/PrintEnemy.cs"]:
		files[file] = FileAccess.get_file_as_string("res://".path_join(file))
		expect(files[file] == FileAccess.get_file_as_string(guide.path_join(file)), "guide: %s is the same as in the example" % file)
	project = _make_project(files, ["units/enemy.gd", "tools/print_enemy.gd"])
	if expect(FileAccess.file_exists(BUILD.path_join("CommandLineRunsTests.dll")), "guide, step 2: this project is built"):
		_copy_folder(BUILD, project.path_join(".godot/mono/temp/bin/Debug"))
		_expect_run(_script(project, "tools/PrintEnemy.cs"), 0, ["Health: 10"], ["ERROR"], "guide, step 2: PrintEnemy.cs runs")


func _test_every_kind_of_run() -> void:
	var autoload: String = PROJECT + "\n[autoload]\n\nGame=\"*res://game.gd\"\n"
	var project: String = _make_project({"project.godot": autoload, "game.gd": AUTOLOAD_SCRIPT, "main.gd": MAIN_SCRIPT, "main.tscn": MAIN_SCENE})
	_expect_run(_start(project, ["--headless", "--quit-after", "100", "res://main.tscn"]), 0, ["Autoload: 10", "Scene: 10"], ["ERROR"], "REQ-7: a scene and an autoload know the class")
	_expect_run(_start(project, ["--headless", "--quit-after", "100"]), 0, ["Autoload: 10", "Scene: 10"], ["ERROR"], "REQ-7: the whole game knows the class")
	if OS.has_feature("windows") or OS.has_feature("macos") or OS.has_environment("DISPLAY") or OS.has_environment("WAYLAND_DISPLAY"):
		_expect_run(_start(project, ["--windowed", "--resolution", "64x64", "--quit-after", "100"]), 0, ["Autoload: 10", "Scene: 10"], ["SCRIPT ERROR"], "REQ-7: a game with a window knows the class")
	else:
		print("  SKIP  REQ-7: game with a window (no display)")


func _test_folders() -> void:
	var project: String = _make_project({"addons/enemies/enemy.gd": ENEMY}, ["units/enemy.gd"])
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "REQ-8: a class of an addon counts")
	project = _make_project({"units/.gdignore": ""})
	_expect_run(_check(project), 1, ['Could not find type "Enemy" in the current scope.'], [], "REQ-8: a folder with .gdignore is left out")
	project = _make_project({"units/project.godot": ""})
	_expect_run(_check(project), 1, ['Could not find type "Enemy" in the current scope.'], [], "REQ-8: a folder with a project of its own is left out")


func _test_list_of_classes() -> void:
	var project: String = _make_project({"tools/list_classes.gd": LIST_CLASSES})
	_write_cache(project, {"Old": "res://units/old.gd"})
	_expect_run(_script(project, "tools/list_classes.gd"), 0, ["CLASS Enemy GDScript res://units/enemy.gd"], ["CLASS Old", "ERROR"], "REQ-10: a script gets the fresh list")


func _test_nothing_is_written() -> void:
	var project: String = _make_project()
	var before: Dictionary = _hash_files(project)
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "REQ-11: run in a fresh copy")
	expect(not FileAccess.file_exists(project.path_join(CACHE_FILE)), "REQ-11: the run creates no cache file")
	expect_equal(_hash_files(project), before, "REQ-11: the run changes no file of the project")

	_write_cache(project, {"Old": "res://units/old.gd"})
	var cache: String = FileAccess.get_sha256(project.path_join(CACHE_FILE))
	_set_read_only(project, true)
	_expect_run(_script(project), 0, ["Health: 10"], ["ERROR"], "REQ-11: a run in a read-only folder works")
	_set_read_only(project, false)
	expect_equal(FileAccess.get_sha256(project.path_join(CACHE_FILE)), cache, "REQ-11: the run keeps the cache file as it is")


func _test_several_runs() -> void:
	var project: String = _make_project()
	_write_cache(project, {"Old": "res://units/old.gd"})
	var cache: String = FileAccess.get_sha256(project.path_join(CACHE_FILE))
	for result: Dictionary in _start_together(project, []):
		_expect_run(result, 0, ["Health: 10"], ["ERROR"], "REQ-12: one of several runs at once")
	expect_equal(FileAccess.get_sha256(project.path_join(CACHE_FILE)), cache, "REQ-12: no run changed the cache file")

	# The import is the editor: it writes the cache file while the runs read the names.
	var results: Array[Dictionary] = _start_together(project, ["--headless", "--import"])
	var editor: Dictionary = results.pop_back()
	expect_equal(editor["code"], 0, "REQ-12: the editor imports next to the runs")
	for result: Dictionary in results:
		_expect_run(result, 0, ["Health: 10"], ["SCRIPT ERROR"], "REQ-12: a run next to the editor")


func _test_damaged_cache_file() -> void:
	var project: String = _make_project({CACHE_FILE: 'list=[{"base": &"RefCounted", "cla'})
	var cache: String = FileAccess.get_sha256(project.path_join(CACHE_FILE))
	_expect_run(_script(project), 0, ["ConfigFile parse error at res://.godot/global_script_class_cache.cfg", "Health: 10"], ["SCRIPT ERROR"], "REQ-13: a damaged cache file does not stop the run, its error is shown")
	expect_equal(FileAccess.get_sha256(project.path_join(CACHE_FILE)), cache, "REQ-13: the run does not repair the file")


func _test_csharp() -> void:
	var tank: String = FileAccess.get_file_as_string("res://units/Tank.cs")

	# The build of this project, without a cache file.
	var project: String = _make_project({"project.godot": CSHARP_PROJECT, "units/Tank.cs": tank, "tools/list_classes.gd": LIST_CLASSES})
	if expect(FileAccess.file_exists(BUILD.path_join("CommandLineRunsTests.dll")), "REQ-14: this project is built"):
		_copy_folder(BUILD, project.path_join(".godot/mono/temp/bin/Debug"))
		_expect_run(_script(project, "tools/list_classes.gd"), 0, ["CLASS Tank C# res://units/Tank.cs"], [], "REQ-14: after a C# build its classes are found")

	# Not built: the names of the last import stay, as long as the files exist.
	project = _make_project({"project.godot": CSHARP_PROJECT, "units/Tank.cs": tank, "tools/list_classes.gd": LIST_CLASSES})
	_write_cache(project, {"Tank": "res://units/Tank.cs", "Truck": "res://units/Truck.cs"})
	_expect_run(_script(project, "tools/list_classes.gd"), 0, ["CLASS Tank C# res://units/Tank.cs", "CLASS Enemy GDScript"], ["CLASS Truck"], "REQ-14: without a build the names of the last import stay")


func _test_pack() -> void:
	var project: String = _make_project()
	_write_cache(project, {"Enemy": "res://units/enemy.gd"})
	var pack: String = project.path_join("game.pck")
	var packer: PCKPacker = PCKPacker.new()
	packer.pck_start(pack)
	for file: String in ["project.godot", "units/enemy.gd", "tools/print_enemy.gd", CACHE_FILE]:
		packer.add_file("res://" + file, project.path_join(file))
	expect_equal(packer.flush(), OK, "REQ-16: the pack is written")
	var result: Dictionary = _execute(["--headless", "--verbose", "--main-pack", pack, "--script", "res://tools/print_enemy.gd"])
	_expect_run(result, 0, ["Health: 10"], [VERBOSE_LINE], "REQ-16: a pack uses its own list and searches nothing")


# REQ-3, REQ-4, REQ-10: the cache file of the last import does not come back when a pack is mounted.
func _test_pack_mounted_during_run() -> void:
	var project: String = _make_project({"characters/enemy.gd": ENEMY, "tools/mount.gd": MOUNT_AND_LIST, "extra.txt": "Extra"}, ["units/enemy.gd"])
	_write_cache(project, {"Enemy": "res://units/enemy.gd", "Old": "res://units/old.gd"})
	var packer: PCKPacker = PCKPacker.new()
	packer.pck_start(project.path_join("extra.pck"))
	packer.add_file("res://extra.txt", project.path_join("extra.txt"))
	expect_equal(packer.flush(), OK, "REQ-10: the pack without a cache file is written")
	_expect_run(_script(project, "tools/mount.gd"), 0, ["Mounted: true", "CLASS Enemy GDScript res://characters/enemy.gd"], ["CLASS Old", "res://units/enemy.gd", "SCRIPT ERROR"], "REQ-10: the list stays fresh after a pack was mounted")

	# A pack that brings a cache file adds its classes, as before.
	var source: String = _make_project({"dlc/boss.gd": "class_name Boss\nextends RefCounted\n"})
	_write_cache(source, {"Boss": "res://dlc/boss.gd"})
	packer = PCKPacker.new()
	packer.pck_start(project.path_join("extra.pck"))
	for file: String in ["dlc/boss.gd", CACHE_FILE]:
		packer.add_file("res://" + file, source.path_join(file))
	expect_equal(packer.flush(), OK, "REQ-16: the pack with a cache file is written")
	_expect_run(_script(project, "tools/mount.gd"), 0, ["Mounted: true", "CLASS Boss GDScript res://dlc/boss.gd", "CLASS Enemy GDScript res://characters/enemy.gd"], ["CLASS Old", "SCRIPT ERROR"], "REQ-16: the classes of a mounted pack are added")


func _test_without_project() -> void:
	var folder: String = _make_project({}, ["project.godot"])
	var result: Dictionary = _start(folder, ["--headless", "--verbose", "--quit-after", "2", "--script", "res://tools/print_enemy.gd"])
	# The start line of this engine: "Truely 0.4.0 (Godot 4.8.0-stable) ...".
	var version: Dictionary = Engine.get_version_info()
	expect(str(result["text"]).contains("(Godot %d.%d" % [version["major"], version["minor"]]), "REQ-17: the engine starts in a folder without a project")
	expect(not str(result["text"]).contains(VERBOSE_LINE), "REQ-17: no folder is searched without a project")


func _test_verbose_line() -> void:
	var project: String = _make_project()
	var result: Dictionary = _start(project, ["--verbose", "--headless", "--script", "tools/print_enemy.gd"])
	var line: RegEx = RegEx.create_from_string("Global classes: 1 in 2 scripts, read in \\d+ ms\\.")
	if not expect(line.search(result["text"]) != null, "REQ-19: --verbose says how many classes were found and how long it took"):
		_show(result)
	# Not built: the C# class of the last import counts too. Three scripts: enemy.gd, print_enemy.gd and Tank.cs.
	var csharp: String = _make_project({"project.godot": CSHARP_PROJECT, "units/Tank.cs": FileAccess.get_file_as_string("res://units/Tank.cs")})
	_write_cache(csharp, {"Tank": "res://units/Tank.cs"})
	_expect_run(_start(csharp, ["--verbose", "--headless", "--script", "tools/print_enemy.gd"]), 0, ["Global classes: 2 in 3 scripts, read in "], [], "REQ-19: --verbose counts the kept C# classes too")
	_expect_run(_script(project), 0, ["Health: 10"], [VERBOSE_LINE], "REQ-19: normally nothing is printed")


# --- Second runs ---

func _script(project: String, file: String = "tools/print_enemy.gd") -> Dictionary:
	return _start(project, ["--headless", "--script", file])


func _check(project: String, file: String = "tools/print_enemy.gd") -> Dictionary:
	return _start(project, ["--headless", "--check-only", "--script", file])


func _start(project: String, arguments: Array[String]) -> Dictionary:
	var all: Array[String] = ["--path", project]
	all.append_array(arguments)
	return _execute(all)


## Exit code and text (standard output and errors) of a second run of this engine.
func _execute(arguments: Array[String]) -> Dictionary:
	var output: Array = []
	var code: int = OS.execute(OS.get_executable_path(), PackedStringArray(arguments), output, true)
	return {"code": code, "text": "".join(output).replace("\r\n", "\n")}


## Three script runs at the same time, and one more with these arguments, if there are any. Its result is the last one.
func _start_together(project: String, more: Array[String]) -> Array[Dictionary]:
	var threads: Array[Thread] = []
	for _i: int in 3:
		var thread: Thread = Thread.new()
		thread.start(_script.bind(project))
		threads.append(thread)
	if not more.is_empty():
		var thread: Thread = Thread.new()
		thread.start(_start.bind(project, more))
		threads.append(thread)
	var results: Array[Dictionary] = []
	for thread: Thread in threads:
		results.append(thread.wait_to_finish())
	return results


func _expect_run(result: Dictionary, code: int, texts: Array[String], unwanted: Array[String], message: String) -> void:
	var text: String = result["text"]
	var problems: Array[String] = []
	if result["code"] != code:
		problems.append("exit code %d instead of %d" % [result["code"], code])
	for part: String in texts:
		if not text.contains(part):
			problems.append("missing: %s" % part)
	for part: String in unwanted:
		if text.contains(part):
			problems.append("not expected: %s" % part)
	if not expect(problems.is_empty(), message if problems.is_empty() else "%s (%s)" % [message, "; ".join(problems)]):
		_show(result)


func _show(result: Dictionary) -> void:
	for line: String in str(result["text"]).split("\n"):
		print("      | ", line)


# --- Small projects ---

## Writes a project with the class Enemy and a script that uses it. [param files] adds or replaces files, [param without] leaves some out.
func _make_project(files: Dictionary[String, String] = {}, without: Array[String] = []) -> String:
	_case_count += 1
	var project: String = ProjectSettings.globalize_path(ROOT.path_join("case_%d" % _case_count))
	var all: Dictionary[String, String] = {"project.godot": PROJECT, "units/enemy.gd": ENEMY, "tools/print_enemy.gd": PRINT_ENEMY}
	all.merge(files, true)
	for file: String in all:
		if not without.has(file):
			_write(project.path_join(file), all[file])
	return project


func _write(path: String, text: String) -> void:
	DirAccess.make_dir_recursive_absolute(path.get_base_dir())
	var file: FileAccess = FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


## The cache file as the last import would have left it: class name to path.
func _write_cache(project: String, classes: Dictionary[String, String]) -> void:
	var list: Array = []
	for name_of_class: String in classes:
		var path: String = classes[name_of_class]
		list.append({
			"base": &"RefCounted",
			"class": StringName(name_of_class),
			"icon": "",
			"is_abstract": false,
			"is_tool": false,
			"language": &"C#" if path.get_extension() == "cs" else &"GDScript",
			"path": path,
		})
	var file: ConfigFile = ConfigFile.new()
	file.set_value("", "list", list)
	DirAccess.make_dir_recursive_absolute(project.path_join(".godot"))
	file.save(project.path_join(CACHE_FILE))


## Every file outside .godot with its hash.
func _hash_files(folder: String) -> Dictionary:
	var hashes: Dictionary = {}
	for file: String in _list_files(folder):
		if not file.contains("/.godot/"):
			hashes[file] = FileAccess.get_sha256(file)
	return hashes


func _list_files(folder: String) -> PackedStringArray:
	var files: PackedStringArray = []
	var dir: DirAccess = DirAccess.open(folder)
	if dir == null:
		return files
	dir.include_hidden = true
	for file: String in dir.get_files():
		files.append(folder.path_join(file))
	for sub_folder: String in dir.get_directories():
		files.append_array(_list_files(folder.path_join(sub_folder)))
	return files


func _copy_folder(from: String, to: String) -> void:
	for file: String in _list_files(from):
		var target: String = to.path_join(file.trim_prefix(from + "/"))
		DirAccess.make_dir_recursive_absolute(target.get_base_dir())
		DirAccess.copy_absolute(file, target)


## Windows has a flag per file, Linux and macOS have permissions, there the folders are closed too.
func _set_read_only(folder: String, read_only: bool) -> void:
	if OS.has_feature("windows"):
		for file: String in _list_files(folder):
			FileAccess.set_read_only_attribute(file, read_only)
		return
	OS.execute("chmod", ["-R", "a-w" if read_only else "u+w", folder])


func _remove_all() -> void:
	_remove_folder(ProjectSettings.globalize_path(ROOT))
	_remove_folder(OS.get_user_data_dir().get_base_dir().path_join(CASE_NAME))


func _remove_folder(folder: String) -> void:
	var dir: DirAccess = DirAccess.open(folder)
	if dir == null:
		return
	dir.include_hidden = true
	for file: String in dir.get_files():
		dir.remove(file)
	for sub_folder: String in dir.get_directories():
		_remove_folder(folder.path_join(sub_folder))
	DirAccess.remove_absolute(folder)
