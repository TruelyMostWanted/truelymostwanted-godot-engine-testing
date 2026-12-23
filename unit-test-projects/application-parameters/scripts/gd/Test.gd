extends FeatureTest
## Full API test of ApplicationParameterServer and ApplicationParameter. Same tests as scripts/cs/Test.cs.
## The check starts itself once more with its own parameters: the second game ("--child") writes what it finds
## to user://, this one compares. Then the line of to_command_line() starts a third one through the shell.
## It works with the runner (the scene is a word) and from the editor (--scene, with the Main Run Args of the project).
## The second game prints two warnings on purpose, for "word" and "empty".

const RESULT := "user://child_gd.txt"
## Every start has its own end: 900 frames at 30 FPS, and this one stops it after LIMIT_MSEC.
const LIMIT_MSEC := 45000
const USER_ARGUMENTS: Array[String] = [
	"--level=2", "--name", "Red Fox", "hero.png", "--lives", "2", "--word=abc", "--volume", "-0.5", "--on=true", "--off", "0",
	"--hardcore", "--twice=1", "--twice=2", "--spaced=  two  words  ", "--equals=a=b=c", "--quotes", "say \"hi\" and 'bye'",
	"--empty=", "--blank", "", "--folder=C:\\old\\", "--bare", "--token=12345", "--signs=a\"b&c|d<e>f^g", "--after=x&y", "--last=x", "save.dat", "--child",
]
const USER_NAMES: Array[String] = [
	"level", "name", "", "lives", "word", "volume", "on", "off", "hardcore", "twice", "twice", "spaced", "equals", "quotes",
	"empty", "blank", "folder", "bare", "token", "signs", "after", "last", "", "child",
]

var _early: int = 0


func _init() -> void:
	_early = ApplicationParameterServer.get_value("level", 0)


func _run_tests() -> void:
	if ApplicationParameterServer.has_parameter("child", ApplicationParameter.KIND_GAME):
		_write_findings()
		return
	_test_api()
	_test_own_start()
	_test_project_setting()
	if OS.has_feature("web") or OS.has_feature("android") or OS.has_feature("ios"):
		print("  SKIP  this system cannot start the game again: REQ-1 to 14, 20 and 24")
		return
	await _test_second_start()


func _test_api() -> void:
	var kinds: Array[int] = [ApplicationParameter.KIND_GAME, ApplicationParameter.KIND_ENGINE, ApplicationParameter.KIND_EDITOR, ApplicationParameter.KIND_ALL]
	expect_equal(kinds, [1, 2, 4, 7], "REQ-11: the values of ParameterKind")
	var empty := ApplicationParameter.new()
	expect_equal([empty.name, empty.value, empty.kind, empty.has_value()], ["", "", ApplicationParameter.KIND_GAME, false], "REQ-15: an own ApplicationParameter is empty")
	expect(Engine.has_singleton("ApplicationParameterServer"), "REQ-23: an extension finds the server by its name")


func _test_own_start() -> void:
	var listed := PackedStringArray()
	for word: String in ApplicationParameterServer.to_arguments(ApplicationParameter.KIND_ALL):
		listed.append(word.strip_edges())
	var handed: PackedStringArray = OS.get_cmdline_args() + OS.get_cmdline_user_args()
	for word: String in handed:
		expect(listed.has(word.strip_edges()), "REQ-25: a word of the system is in the list: %s" % word)


func _test_project_setting() -> void:
	expect_equal(ProjectSettings.get_setting("editor/run/main_run_args", ""), "--level 3 --name \"Old Fox\"", "REQ-21: the old Main Run Args are unchanged")
	# The editor opened this project before, at the latest for the import. An export has no such file.
	if FileAccess.file_exists("res://project.godot"):
		var text: String = FileAccess.get_file_as_string("res://project.godot")
		expect(text.contains("run/main_run_args=\"--level 3 --name \\\"Old Fox\\\"\""), "REQ-21: the editor left the text in project.godot as it was")
	if ApplicationParameterServer.has_parameter("editor-pid", ApplicationParameter.KIND_EDITOR):
		expect_equal([ApplicationParameterServer.get_value("level", 0), ApplicationParameterServer.get_value("name")], [3, "Old Fox"], "REQ-20, 21: the old Main Run Args arrive from the editor")


func _test_second_start() -> void:
	var sent := PackedStringArray(["--editor-pid", str(OS.get_process_id()), "--verbose", "--max-fps", "30", "--quit-after", "900", "--remote-fs-password", "s3cret"])
	var own: PackedStringArray = ApplicationParameterServer.to_arguments()
	var scene: int = 0
	for i: int in own.size():
		if own[i] == "--scene" or own[i].ends_with(".tscn"):
			scene = i
			break
	# An unknown switch in front of the scene: the scene of the engine is not its value (REQ-10).
	own.insert(scene, "--custom")
	sent.append_array(own)
	if not sent.has("--"):
		sent.append("--")
	sent.append_array(PackedStringArray(USER_ARGUMENTS))

	var found: Dictionary = await _start("", sent)
	if not expect(not found.is_empty(), "REQ-12: the second start writes what it finds"):
		return

	var names := PackedStringArray(["editor-pid", "verbose", "max-fps", "quit-after", "remote-fs-password"])
	var game_names := PackedStringArray()
	var own_parameters: Array[ApplicationParameter] = ApplicationParameterServer.get_parameters(ApplicationParameter.KIND_GAME | ApplicationParameter.KIND_ENGINE)
	var custom: int = maxi(own_parameters.find_custom(_is_scene), 0)
	for i: int in own_parameters.size():
		if i == custom:
			names.append("custom")
			game_names.append("custom")
		names.append(own_parameters[i].name)
		if own_parameters[i].kind == ApplicationParameter.KIND_GAME:
			game_names.append(own_parameters[i].name)
	names.append_array(PackedStringArray(USER_NAMES))
	game_names.append_array(PackedStringArray(USER_NAMES))
	var files: PackedStringArray = ApplicationParameterServer.get_values("", ApplicationParameter.KIND_GAME)
	files.append_array(PackedStringArray(["hero.png", "save.dat"]))

	expect_equal(found.get("names"), names, "REQ-1: every parameter, in its order")
	expect_equal(found.get("has"), [true, true, true, false, false], "REQ-2: asked with and without dashes, the case counts")
	expect_equal(found.get("read"), ["Red Fox", 5, "", true], "REQ-3: the value, else my default")
	expect_equal(found.get("forms"), [2, 2], "REQ-4: --level=2 and --lives 2 give the same")
	expect_equal(found.get("kept"), ["  two  words  ", "a=b=c", "say \"hi\" and 'bye'", "", "", "C:\\old\\", "d", true, false], "REQ-5: spaces, =, quotes and empty values stay")
	expect_equal(found.get("typed"), [-0.5, true, false, true, 7, 5, 5, true], "REQ-6: the type of the default, else the default")
	expect_equal(found.get("twice"), ["2", PackedStringArray(["1", "2"]), PackedStringArray()], "REQ-7: the last value counts, all can be read")
	expect_equal(found.get("short"), [true, true, "verbose"], "REQ-8: the short and the long name are the same")
	expect_equal(found.get("files"), files, "REQ-9: the words without a name, in order")
	expect_equal(found.get("engine"), ["none", false, ApplicationParameter.KIND_ENGINE, 30], "REQ-10: what the engine uses is no value of the game")
	expect_equal(found.get("game_names"), game_names, "REQ-11: the filter for the game")
	expect_equal(found.get("editor_names"), PackedStringArray(["editor-pid"]), "REQ-11: the filter for the editor")
	expect_equal(found.get("filtered"), [true, false, 1, PackedStringArray(), false, 0, true, 0, ""], "REQ-11: the filters of every method")
	expect_equal(found.get("arguments"), sent.slice(2), "REQ-12, 20: the started game gets exactly the same parameters")
	expect_equal(found.get("editor"), [true, false, true, false], "REQ-14: the editor connection is left out unless asked for")
	expect_equal(found.get("read_only"), true, "REQ-15: a script changes, adds and removes nothing")
	expect_equal(found.get("printed"), "<ApplicationParameter --token>", "REQ-16: print() shows no value")
	expect_equal(found.get("hidden"), [true, false, true, false], "REQ-16: values can be hidden, the password always is")
	expect_equal(found.get("early"), 2, "REQ-17: ready in _init() of the first script, without a window")
	expect_equal(found.get("by_name"), 2, "REQ-23: the call by name, as from C++")
	var user := PackedStringArray()
	for word: String in USER_ARGUMENTS:
		user.append(word.strip_edges())
	expect_equal(found.get("os_user"), user, "REQ-24: OS.get_cmdline_user_args() as before")
	expect_equal(found.get("os_engine"), [true, true, false], "REQ-24: OS.get_cmdline_args() as before")

	await _test_command_line(found)


## REQ-13: the line, typed into the shell of the system, gives the same parameters (without the editor connection).
func _test_command_line(found: Dictionary) -> void:
	var is_windows: bool = OS.get_name() == "Windows"
	var program: String = OS.get_executable_path()
	program = "\"%s\"" % program if is_windows else "'%s'" % program.replace("'", "'\\''")
	# The password is hidden in the line, a person types it back.
	var line: String = String(found.get("line")).replace("--remote-fs-password ***", "--remote-fs-password x")
	var path: String = "user://start_gd.bat" if is_windows else "user://start_gd.sh"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(("@echo off\r\n%s %s\r\n" if is_windows else "%s %s\n") % [program, line])
	file.close()
	var global: String = ProjectSettings.globalize_path(path)
	var again: Dictionary
	if is_windows:
		again = await _start("cmd.exe", PackedStringArray(["/c", global.replace("/", "\\")]))
	else:
		again = await _start("/bin/sh", PackedStringArray([global]))
	DirAccess.remove_absolute(path)

	var expected: Array = found.get("parameters").slice(1).duplicate(true)
	for entry: Array in expected:
		if entry[0] == "remote-fs-password":
			entry[1] = "x"
	expect_equal(again.get("parameters"), expected, "REQ-13: the line of text does the same")


## Starts a second game, with OS.create_instance() if there is no program, and returns what it wrote.
func _start(program: String, arguments: PackedStringArray) -> Dictionary:
	DirAccess.remove_absolute(RESULT)
	var pid: int = OS.create_instance(arguments) if program.is_empty() else OS.create_process(program, arguments)
	if not expect(pid > 0, "the second game starts"):
		return {}
	var end: int = Time.get_ticks_msec() + LIMIT_MSEC
	while OS.is_process_running(pid) and Time.get_ticks_msec() < end:
		await get_tree().create_timer(0.1).timeout
	if OS.is_process_running(pid):
		OS.kill(pid)
		expect(false, "the second game ends in time")
	if not FileAccess.file_exists(RESULT):
		return {}
	var found: Dictionary = str_to_var(FileAccess.get_file_as_string(RESULT))
	DirAccess.remove_absolute(RESULT)
	return found


## The second game: only finds and writes, the first one compares.
func _write_findings() -> void:
	var server := ApplicationParameterServer
	var game := ApplicationParameter.KIND_GAME
	var engine := ApplicationParameter.KIND_ENGINE
	var line: String = server.to_command_line()
	var hidden: String = server.to_command_line(game | engine, ["name"])
	var user_arguments: PackedStringArray = OS.get_cmdline_user_args()
	var engine_arguments: PackedStringArray = OS.get_cmdline_args()
	var found: Dictionary = {
		"early": _early,
		"names": _names(server.get_parameters()),
		"game_names": _names(server.get_parameters(game)),
		"editor_names": _names(server.get_parameters(ApplicationParameter.KIND_EDITOR)),
		"parameters": _entries(),
		"has": [server.has_parameter("level"), server.has_parameter("--level"), server.has_parameter("-level"), server.has_parameter("Level"), server.has_parameter("missing")],
		"read": [server.get_value("name", "Player"), server.get_value("missing", 5), server.get_value("missing"), server.get_parameter("missing") == null],
		"forms": [server.get_value("level", 1), server.get_value("lives", 1)],
		"kept": [
			server.get_value("spaced"), server.get_value("equals"), server.get_value("quotes"), server.get_value("empty", "d"),
			server.get_value("blank", "d"), server.get_value("folder"), server.get_value("bare", "d"),
			server.get_parameter("empty").has_value(), server.get_parameter("bare").has_value(),
		],
		# "word" and "empty" warn on purpose.
		"typed": [
			server.get_value("volume", 0.0), server.get_value("on", false), server.get_value("off", true), server.get_value("hardcore", false),
			server.get_value("word", 7), server.get_value("empty", 5), server.get_value("bare", 5), server.get_value("bare", false),
		],
		"twice": [server.get_value("twice"), server.get_values("twice"), server.get_values("bare")],
		"short": [server.has_parameter("v"), server.has_parameter("verbose"), server.get_parameter("v").name],
		"files": server.get_values("", game),
		"engine": [server.get_value("custom", "none"), server.has_parameter("max-fps", game), server.get_parameter("max-fps").kind, server.get_value("max-fps", 0)],
		"filtered": [
			server.get_parameter("level", game) != null, server.has_parameter("level", engine), server.get_value("level", 1, engine),
			server.get_values("twice", engine), server.has_parameter("level", 0), server.get_parameters(0).size(),
			server.get_parameters(engine).all(func(parameter: ApplicationParameter) -> bool: return parameter.kind == engine),
			server.to_arguments(0).size(), server.to_command_line(0),
		],
		"arguments": server.to_arguments(),
		"line": line,
		"editor": [
			server.to_arguments(ApplicationParameter.KIND_ALL).has("--editor-pid"), server.to_arguments().has("--editor-pid"),
			server.to_command_line(ApplicationParameter.KIND_ALL).contains("--editor-pid"), line.contains("--editor-pid"),
		],
		"printed": str(server.get_parameter("token")),
		"hidden": [hidden.contains("***"), hidden.contains("Red Fox"), line.contains("--remote-fs-password ***"), line.contains("s3cret")],
		"read_only": _is_read_only(),
		"by_name": Engine.get_singleton("ApplicationParameterServer").call("get_value", "level", 1),
		"os_user": user_arguments,
		"os_engine": [engine_arguments.has("--custom"), Array(engine_arguments).any(func(word: String) -> bool: return word.ends_with(".tscn")), engine_arguments.has("--level=2")],
	}
	var file := FileAccess.open(RESULT, FileAccess.WRITE)
	file.store_string(var_to_str(found))
	file.close()


func _is_scene(parameter: ApplicationParameter) -> bool:
	return parameter.kind == ApplicationParameter.KIND_ENGINE and (parameter.name == "scene" or (parameter.name.is_empty() and parameter.value.ends_with(".tscn")))


func _names(parameters: Array[ApplicationParameter]) -> PackedStringArray:
	var names := PackedStringArray()
	for parameter: ApplicationParameter in parameters:
		names.append(parameter.name)
	return names


func _entries() -> Array:
	var entries: Array = []
	for parameter: ApplicationParameter in ApplicationParameterServer.get_parameters():
		entries.append([parameter.name, parameter.value, parameter.kind, parameter.has_value()])
	return entries


func _is_read_only() -> bool:
	var before: Array = _entries()
	var parameter: ApplicationParameter = ApplicationParameterServer.get_parameter("level")
	parameter.set("name", "other")
	parameter.set("value", "9")
	parameter.set("kind", ApplicationParameter.KIND_ALL)
	ApplicationParameterServer.get_parameters().clear()
	return _entries() == before
