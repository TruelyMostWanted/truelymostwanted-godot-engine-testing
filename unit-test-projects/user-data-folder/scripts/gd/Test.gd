extends FeatureTest
## Starts the engine again with --user-dir and checks folder, output and exit code. Same tests as scripts/cs/Test.cs.
## Started with the user argument "count", it runs the C++ StartCounter of native/ instead.

## The game that is started: a small project with the start counter of the guide, written to a temporary folder.
## NAME is replaced, so that its normal folder belongs to this run alone.
const GAME_FILES: Dictionary = {
	"project.godot": """config_version=5

[application]

config/name="NAME"
config/description="from the project"
run/main_scene="res://game.tscn"
config/use_custom_user_dir=true
config/custom_user_dir_name="NAME"
config/project_settings_override="user://settings.cfg"
""",
	"game.tscn": """[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://game.gd" id="1"]

[node name="Game" type="Node"]
script = ExtResource("1")
""",
	"game.gd": """extends Node

func _ready() -> void:
	var count := 0
	if FileAccess.file_exists("user://save.txt"):
		count = int(FileAccess.get_file_as_string("user://save.txt"))
	count += 1
	var file := FileAccess.open("user://save.txt", FileAccess.WRITE)
	file.store_string(str(count))
	file.close()
	print("Start number %d in %s" % [count, OS.get_user_data_dir()])
	print("Description ", ProjectSettings.get_setting("application/config/description"))
	print("In the arguments: ", OS.get_cmdline_args().has("--user-dir"))
	var user_args := OS.get_cmdline_user_args()
	if not user_args.is_empty():
		var start_args := user_args.slice(1)
		if user_args[0] == "create_instance":
			OS.create_instance(start_args)
		else:
			OS.set_restart_on_exit(true, start_args)
	get_tree().quit()
""",
	"tool.gd": """extends SceneTree

func _init() -> void:
	print("Tool in ", OS.get_user_data_dir())
	quit()
""",
}

var _temp: String
var _project: String
var _name: String
var _code: int


func _run_tests() -> void:
	if OS.get_cmdline_user_args().has("count"):
		add_child(ClassDB.instantiate(&"StartCounter"))
		return
	if not OS.has_feature("pc"):
		print("  SKIP  (needs a desktop platform to start a second process)")
		return
	_create_game()
	_test_own_folder()
	_test_relative_path()
	_test_settings_override()
	_test_log_file()
	_test_quiet()
	_test_without_window()
	_test_errors()
	_test_no_write_access()
	_test_project_list()
	_test_help()
	await _test_start_again()
	_test_native()
	_test_normal_folder()
	await _clean_up()


func _create_game() -> void:
	_name = "user_data_folder_gd_%d" % OS.get_process_id()
	_temp = OS.get_temp_dir().path_join(_name)
	_project = _temp.path_join("game")
	DirAccess.make_dir_recursive_absolute(_project)
	for file_name: String in GAME_FILES:
		_write(_project.path_join(file_name), GAME_FILES[file_name].replace("NAME", _name))


# REQ-1, REQ-3, REQ-4, REQ-5, REQ-8, REQ-10
func _test_own_folder() -> void:
	var dir := _temp.path_join("a/b")
	var output := _start(["--user-dir", dir])
	expect_equal(_code, 0, "own folder: exit code")
	expect(output.contains("user:// folder: %s\n" % dir), "own folder: the output names it")
	expect(output.contains("Start number 1 in %s\n" % dir), "own folder: created with the folder above it, the script gets its path")
	expect_equal(FileAccess.get_file_as_string(dir.path_join("save.txt")), "1", "own folder: the save game is in it")
	expect(FileAccess.file_exists(dir.path_join("logs/godot.log")), "own folder: the log is in it")
	expect(output.contains("In the arguments: false\n"), "own folder: get_cmdline_args() does not contain the parameter")

	_write(dir.path_join("other.txt"), "stays")
	output = _start(["--user-dir", _temp.path_join("first"), "--user-dir", dir + "/"])
	expect(output.contains("Start number 2 in %s\n" % dir), "own folder: given twice the last one counts, the save game is still there")
	expect_equal(FileAccess.get_file_as_string(dir.path_join("other.txt")), "stays", "own folder: other files stay")
	expect(not DirAccess.dir_exists_absolute(_temp.path_join("first")), "own folder: the first of two is not created")


# REQ-6
func _test_relative_path() -> void:
	var output := _start(["--user-dir", "run 1/"])
	expect(output.contains("user:// folder: %s\n" % _project.path_join("run 1")), "relative path: starts in the project folder")
	expect(FileAccess.file_exists(_project.path_join("run 1/save.txt")), "relative path: the save game is there")


# REQ-1: the engine itself reads from user:// while it loads the project.
func _test_settings_override() -> void:
	var dir := _temp.path_join("settings")
	DirAccess.make_dir_recursive_absolute(dir)
	_write(dir.path_join("settings.cfg"), "config_version=5\n\n[application]\n\nconfig/description=\"from the chosen folder\"\n")
	expect(_start(["--user-dir", dir]).contains("Description from the chosen folder\n"), "settings override: read from the chosen folder")


func _test_log_file() -> void:
	var dir := _temp.path_join("log_file")
	var log_file := _temp.path_join("own.log")
	_start(["--user-dir", dir, "--log-file", log_file])
	expect(FileAccess.file_exists(log_file), "--log-file: still decides where the log goes")
	expect(not DirAccess.dir_exists_absolute(dir.path_join("logs")), "--log-file: no log in the chosen folder")


func _test_quiet() -> void:
	var dir := _temp.path_join("quiet")
	expect(not _start(["--quiet", "--user-dir", dir]).contains("user:// folder:"), "--quiet: hides the line")
	expect(FileAccess.file_exists(dir.path_join("save.txt")), "--quiet: the folder is used")


# REQ-13
func _test_without_window() -> void:
	var dir := _temp.path_join("script")
	expect(_start(["--user-dir", dir, "--script", "res://tool.gd"]).contains("Tool in %s\n" % dir), "--script: uses the folder")
	dir = _temp.path_join("import")
	expect(_start(["--import", "--user-dir", dir]).contains("user:// folder: %s\n" % dir), "--import: uses the folder")
	expect_equal(_code, 0, "--import: exit code")


# REQ-7
func _test_errors() -> void:
	_expect_error(["--user-dir"], "Missing folder after --user-dir.")
	_expect_error(["--user-dir", "--verbose"], "Missing folder after --user-dir.")
	_expect_error(["--user-dir", ""], "Missing folder after --user-dir.")
	var file := _temp.path_join("notes.txt")
	_write(file, "notes")
	_expect_error(["--user-dir", file], "Can't use %s as the user:// folder: it is a file." % file)
	_expect_error(["--user-dir", file.path_join("sub")], "Can't use %s as the user:// folder: it cannot be created." % file.path_join("sub"))
	expect_equal(FileAccess.get_file_as_string(file), "notes", "error: the file is unchanged")
	_expect_error(["--user-dir", "user://test"], "Can't use user://test as the user:// folder: not a path of the system.")
	_expect_error(["--user-dir", "res://test"], "Can't use res://test as the user:// folder: not a path of the system.")
	expect(not DirAccess.dir_exists_absolute(_project.path_join("test")), "error: nothing is created")


# REQ-7
func _test_no_write_access() -> void:
	var dir := _temp.path_join("locked")
	DirAccess.make_dir_recursive_absolute(dir)
	var windows := OS.get_name() == "Windows"
	if windows:
		OS.execute("icacls", [dir.replace("/", "\\"), "/deny", "*S-1-1-0:(WD)"])
	else:
		OS.execute("chmod", ["555", dir])
	_expect_error(["--user-dir", dir], "Can't use %s as the user:// folder: no write access." % dir)
	if windows:
		OS.execute("icacls", [dir.replace("/", "\\"), "/remove:d", "*S-1-1-0"])
	else:
		OS.execute("chmod", ["755", dir])


# REQ-18
func _test_project_list() -> void:
	var dir := _temp.path_join("project_list")
	_expect_error(["--project-manager", "--user-dir", dir], "--user-dir needs a project. Add --path <folder>.")
	var empty := _temp.path_join("empty")
	DirAccess.make_dir_recursive_absolute(empty)
	# The last --path counts: a folder without a project opens the project list.
	_expect_error(["--path", empty, "--user-dir", dir], "--user-dir needs a project. Add --path <folder>.")
	expect(not DirAccess.dir_exists_absolute(dir), "project list: the folder is not created")


func _test_help() -> void:
	var output := _start(["--help"])
	expect(output.contains("--user-dir "), "--help: names the parameter")
	expect(output.contains("Use this folder for user:// instead of the one of the project settings."), "--help: explains it")


# REQ-14
func _test_start_again() -> void:
	var game_args := ["--headless", "--path", _project]
	for method: String in ["set_restart_on_exit", "create_instance"]:
		var dir := _temp.path_join(method)
		_start(["--user-dir", dir, "--", method] + game_args)
		expect(await _wait_for_save(dir, "2"), "%s(): the second start uses the same folder" % method)
	var first := _temp.path_join("player_1")
	var second := _temp.path_join("player_2")
	_start(["--user-dir", first, "--", "create_instance"] + game_args + ["--user-dir", second])
	expect(await _wait_for_save(second, "1"), "create_instance(): another folder in the arguments wins")
	expect_equal(FileAccess.get_file_as_string(first.path_join("save.txt")), "1", "create_instance(): the first folder is left alone")


# REQ-16
func _test_native() -> void:
	if not expect(ClassDB.class_exists(&"StartCounter"), "C++: StartCounter is registered (run native/build.ps1 first)"):
		return
	var dir := _temp.path_join("native")
	for count: int in [1, 2]:
		var output := _start(["--path", ProjectSettings.globalize_path("res://"), "--user-dir", dir, "res://scenes/test_gd.tscn", "--", "count"])
		expect(output.contains("Start number %d in %s\n" % [count, dir]), "C++: start number %d" % count)


# REQ-2, REQ-9. Must be the last one: it is the only start without the parameter.
func _test_normal_folder() -> void:
	var normal := OS.get_data_dir().path_join(_name)
	var unnamed := OS.get_user_data_dir().get_base_dir().path_join(_name)
	expect(not DirAccess.dir_exists_absolute(normal), "normal folder: not created by any start with the parameter")
	expect(not DirAccess.dir_exists_absolute(unnamed), "normal folder: nothing under the name of the project either")
	var output := _start([])
	expect_equal(_code, 0, "without the parameter: exit code")
	expect(not output.contains("user:// folder:"), "without the parameter: no line in the output")
	expect(output.contains("Description from the project\n"), "without the parameter: the settings of the project")
	expect_equal(FileAccess.get_file_as_string(normal.path_join("save.txt")), "1", "without the parameter: the project settings decide")


func _clean_up() -> void:
	# A game that was started last may still close its log.
	await get_tree().create_timer(2.0).timeout
	_remove(_temp)
	_remove(OS.get_data_dir().path_join(_name))
	expect(not DirAccess.dir_exists_absolute(_temp), "clean up: the temporary folder is gone")


func _start(args: Array) -> String:
	var output: Array = []
	_code = OS.execute(OS.get_executable_path(), PackedStringArray(["--headless", "--path", _project] + args), output, true)
	return str(output[0]).replace("\r", "")


func _expect_error(args: Array, message: String) -> void:
	var output := _start(args)
	expect(output.contains("Error: %s\n" % message), "error: %s" % message)
	expect(_code == 1 and not output.contains("Start number"), "error: exit code 1, the game does not start (got %d)" % _code)


func _wait_for_save(dir: String, expected: String) -> bool:
	var path := dir.path_join("save.txt")
	for i: int in 200:
		if FileAccess.file_exists(path) and FileAccess.get_file_as_string(path) == expected:
			return true
		await get_tree().create_timer(0.1).timeout
	return false


func _write(path: String, text: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)


func _remove(path: String) -> void:
	var dir := DirAccess.open(path)
	dir.include_hidden = true
	for file_name: String in dir.get_files():
		dir.remove(file_name)
	for dir_name: String in dir.get_directories():
		_remove(path.path_join(dir_name))
	DirAccess.remove_absolute(path)
