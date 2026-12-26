extends FeatureTest
## Unit tests of the engine issue #1130: starts the engine a second time with --run-tests and compares exit code and text.
## The failures of these runs are wanted. Their text is shown only when a check fails.
## The exports (REQ-20, REQ-21) are checked only with installed export templates. Not checked here: the web export.

const SCRIPT: String = "res://scripts/gd/marked_tests.gd"
const ROOT: String = "user://unit_tests"
## Name of the small projects. Their own user:// folder is removed at the end too.
const CASE_NAME: String = "unit-tests-case"

## The names in the run. A test without a name shows its function.
const PASSES: Array[String] = [
	"True is a pass",
	"OK is a pass",
	"_passes_without_name",
	"A static test needs no object",
	"A message alone is no failure",
	"Wait for frames",
	"Wait for a signal",
	"Wait for a timer",
	"The next test starts after the time limit",
	"The object is in the tree and ready",
	"A new object, first test",
	"A new object, second test",
]
## Name, text, and the code in the line that the run has to show.
const FAILS: Array[Array] = [
	["False is a failure", "Returned false.", "func _fails_false("],
	["An Error is a failure", "Returned ERR_FILE_CANT_OPEN.", "func _fails_error("],
	["A broken rule is a failure", "Assertion failed: The bag has 21 items, not 20.", "assert(size == 20"],
	["An error in a called function is a failure", "Assertion failed: Slot 99 is too high.", "assert(slot < 20"],
	["An error after waiting is a failure", "Assertion failed: The door is still closed.", "assert(_uses == 1"],
	["Waiting too long is a failure", "Waited longer than 1.5 seconds.", "func _fails_waits_too_long("],
]

const PROJECT: String = """config_version=5

[application]

config/name="unit-tests-case"
run/main_scene="res://main.tscn"

[autoload]

Game="*res://game.gd"

[debug]

file_logging/enable_file_logging=false
file_logging/enable_file_logging.pc=false
"""
const PRESET: String = """[preset.0]

name="Game"
platform="%s"
runnable=true
export_filter="all_resources"
include_filter=""
exclude_filter=""

[preset.0.options]

"""
const TWO_TESTS: String = """extends RefCounted

@test
func _good() -> bool:
	return true

@test
func _bad() -> bool:
	return false
"""
const MAIN_SCENE: String = """[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://main.gd" id="1"]

[node name="Main" type="Node"]
script = ExtResource("1")
"""
const MAIN_SCRIPT: String = """extends Node

func _ready() -> void:
	print("Main scene started")
"""
const GAME: String = """extends Node

var score: int = 7
"""
const AUTOLOAD_TEST: String = """extends Node

@test("The autoload is there")
func _autoload() -> bool:
	return get_node("/root/Game").score == 7
"""
const BROKEN_TEST: String = """extends RefCounted

@test("Never shown")
func _broken() -> bool:
	return unknown_name
"""
const VALUE_TEST: String = """extends RefCounted

func _init(_value: int) -> void:
	pass

@test("Needs an object")
func _object() -> bool:
	return true

@test("Needs no object")
static func _static() -> bool:
	return true
"""

var _codes: RegEx = RegEx.create_from_string("\\x1b\\[[0-9;]*m")
var _times: RegEx = RegEx.create_from_string("(?m) \\((\\d+ ms|\\d+\\.\\d+ s)\\)$")


func _run_tests() -> void:
	if not OS.has_feature("pc"):
		print("  SKIP  second runs (they need a desktop platform to start a second process)")
		return
	_remove_all()
	_test_results()
	_test_filters()
	_test_whole_project()
	_test_wrong_start()
	_test_autoload_and_main_scene()
	_test_nothing_left_out()
	_test_no_tests()
	_test_exports()
	_remove_all()


# REQ-1 to REQ-7
func _test_results() -> void:
	var run: Dictionary = _start(["--run-tests", "--test-filter", "marked_tests.gd"])
	var summary: String = "\n%d failed, %d passed in " % [FAILS.size(), PASSES.size()]
	_expect_run(run, 1, ["\n%s\n" % SCRIPT, summary], ["MarkedTests.cs"], "REQ-1: the run finds all tests of the script")
	for title: String in PASSES:
		_expect_run(run, 1, ["\n  PASS  %s\n" % title], [], "passes: %s" % title)
	for fail: Array in FAILS:
		var block: String = "\n  FAIL  %s\n        %s\n        at: %s:%d\n" % [fail[0], fail[1], SCRIPT, _line_of(fail[2])]
		_expect_run(run, 1, [block], [], "fails with text and line: %s" % fail[0])
	var message: String = "\n  PASS  A message alone is no failure\n        Slot 99 does not exist.\n        at: %s:%d\n" % [SCRIPT, _line_of('push_error("Slot')]
	_expect_run(run, 1, [message], [], "REQ-4: push_error() is shown below the test")


# REQ-18, REQ-19
func _test_filters() -> void:
	var passes: Dictionary = _start(["--run-tests", "--test-filter", "marked_tests.gd::_passes"])
	_expect_run(passes, 0, ["\n%d passed in " % PASSES.size()], ["  FAIL  "], "REQ-19: exit code 0 if all chosen tests pass")
	var fails: Dictionary = _start(["--run-tests", "--test-filter", "marked_tests.gd::_fails"])
	_expect_run(fails, 1, ["\n%d failed in " % FAILS.size()], ["  PASS  "], "REQ-19: exit code 1 if all chosen tests fail")
	var by_name: Dictionary = _start(["--run-tests", "--test-filter", "TRUE IS A"])
	_expect_run(by_name, 0, ["res://scripts/cs/MarkedTests.cs\n  PASS  True is a pass\n", "%s\n  PASS  True is a pass\n" % SCRIPT, "\n2 passed in "], [], "REQ-18: a part of the name finds the test in both languages")
	var two: Dictionary = _start(["--run-tests", "--test-filter", "::_passes_ok", "--test-filter", "::_passes_static"])
	_expect_run(two, 0, ["  PASS  OK is a pass\n", "  PASS  A static test needs no object\n", "\n2 passed in "], [], "REQ-18: one match of several filters is enough")
	var nothing: Dictionary = _start(["--run-tests", "--test-filter", "plaier.gd"])
	_expect_run(nothing, 1, ['No test matches "plaier.gd".'], ["  PASS  "], "REQ-19: a filter without a match is a failure")


# REQ-18: without a filter, the tests of all scripts run. marked_tests.gd and MarkedTests.cs hold the same number of them,
# MarkedTests.More.cs holds one more failure.
func _test_whole_project() -> void:
	var run: Dictionary = _start(["--run-tests"])
	var summary: String = "\n%d failed, %d passed in " % [2 * FAILS.size() + 1, 2 * PASSES.size() + 1000]
	_expect_run(run, 1, ["\nres://scripts/cs/MarkedTests.cs\n", "\n%s\n" % SCRIPT, "\nres://scripts/gd/thousand_tests.gd\n", summary], [], "REQ-18: without a filter all tests run")


# Class page ProjectSettings, "On invalid input"
func _test_wrong_start() -> void:
	_expect_run(_start(["--test-filter", "marked_tests.gd"]), 1, ["--test-filter needs --run-tests."], ["  PASS  "], "a filter without --run-tests is an error")
	_expect_run(_start(["--run-tests", "--test-filter"]), 1, ["Missing text after --test-filter."], ["  PASS  "], "a filter without a text is an error")
	_expect_run(_start(["--run-tests", "res://scenes/test_gd.tscn"]), 1, ["--run-tests cannot be used together with"], ["  PASS  "], "--run-tests with a scene is an error")


# REQ-8, REQ-20
func _test_autoload_and_main_scene() -> void:
	var project: String = _make_project("autoload", {"autoload_test.gd": AUTOLOAD_TEST})
	_expect_run(_start(["--run-tests"], project), 0, ["\n  PASS  The autoload is there\n", "\n1 passed in "], ["Main scene started"], "REQ-8: a test uses an autoload, the main scene does not start")
	_expect_run(_start(["--quit-after", "10"], project), 0, ["Main scene started"], ["The autoload is there"], "REQ-20: the normal game runs no tests")


# REQ-10
func _test_nothing_left_out() -> void:
	var project: String = _make_project("left_out", {"broken.gd": BROKEN_TEST, "value.gd": VALUE_TEST})
	var texts: Array[String] = [
		"\nres://broken.gd\n  FAIL  The script has errors, its tests cannot run.\n        at: res://broken.gd:5\n",
		"\n  FAIL  Needs an object\n        Cannot create an object of this script: _init() needs values. Make the test static.\n        at: res://value.gd:7\n",
		"\n  PASS  Needs no object\n",
		"\n2 failed, 1 passed in ",
	]
	_expect_run(_start(["--run-tests"], project), 1, texts, [], "REQ-10: a broken script and a test without an object count as failed")


func _test_no_tests() -> void:
	var project: String = _make_project("no_tests", {})
	_expect_run(_start(["--run-tests"], project), 1, ["No tests in this project."], [], "REQ-19: a project without tests is a failure")


# REQ-20, REQ-21. The exit code is enough: a Windows export has no console, so its text may be missing.
func _test_exports() -> void:
	var platform: String = {"Windows": "Windows Desktop", "Linux": "Linux"}.get(OS.get_name(), "")
	if platform.is_empty():
		print("  SKIP  REQ-20, REQ-21: exports (only on Windows and Linux)")
		return
	var project: String = _make_project("export", {"two_tests.gd": TWO_TESTS, "export_presets.cfg": PRESET % platform})
	for type: String in ["debug", "release"]:
		var game: String = project.path_join("build_%s" % type).path_join("game.exe" if platform == "Windows Desktop" else "game.x86_64")
		DirAccess.make_dir_recursive_absolute(game.get_base_dir())
		var export_run: Dictionary = _start(["--export-%s" % type, "Game", game], project)
		if not FileAccess.file_exists(game) and str(export_run["text"]).contains("export_templates"):
			print("  SKIP  REQ-20, REQ-21: %s export (its export template is not installed)" % type)
			continue
		if not expect(FileAccess.file_exists(game), "the %s export is written" % type):
			print(str(export_run["text"]).left(4000))
			continue
		var good: int = OS.execute(game, ["--headless", "--run-tests", "--test-filter", "_good", "--quit-after", "100"])
		var all: int = OS.execute(game, ["--headless", "--run-tests", "--quit-after", "100"])
		if type == "debug":
			expect(good == 0 and all == 1, "REQ-21: a debug export runs the tests (exit codes %d and %d, wanted 0 and 1)" % [good, all])
		else:
			expect(good == 0 and all == 0, "REQ-20: a release export runs no tests (exit codes %d and %d, wanted 0 and 0)" % [good, all])


# --- Second runs ---

## Exit code and text of a second run of this engine, without colors and without the time of each test.
func _start(arguments: Array[String], project: String = "res://") -> Dictionary:
	var all: PackedStringArray = ["--headless", "--path", ProjectSettings.globalize_path(project)]
	all.append_array(PackedStringArray(arguments))
	var output: Array = []
	var code: int = OS.execute(OS.get_executable_path(), all, output, true)
	var text: String = "".join(output).replace("\r\n", "\n")
	return {"code": code, "text": _times.sub(_codes.sub(text, "", true), "", true)}


func _expect_run(run: Dictionary, code: int, texts: Array[String], unwanted: Array[String], message: String) -> void:
	var problems: Array[String] = []
	if run["code"] != code:
		problems.append("exit code %d instead of %d" % [run["code"], code])
	for part: String in texts:
		if not str(run["text"]).contains(part):
			problems.append("missing: %s" % part.strip_edges())
	for part: String in unwanted:
		if str(run["text"]).contains(part):
			problems.append("not expected: %s" % part.strip_edges())
	if not expect(problems.is_empty(), message if problems.is_empty() else "%s (%s)" % [message, "; ".join(problems)]):
		for line: String in str(run["text"]).left(4000).split("\n"):
			print("      | ", line)


## The number of the first line of marked_tests.gd with this code, 0 without one.
func _line_of(code: String) -> int:
	var lines: PackedStringArray = FileAccess.get_file_as_string(SCRIPT).split("\n")
	for i: int in lines.size():
		if lines[i].contains(code):
			return i + 1
	return 0


# --- Small projects ---

func _make_project(title: String, files: Dictionary[String, String]) -> String:
	var project: String = ProjectSettings.globalize_path(ROOT.path_join(title))
	var all: Dictionary[String, String] = {"project.godot": PROJECT, "main.tscn": MAIN_SCENE, "main.gd": MAIN_SCRIPT, "game.gd": GAME}
	all.merge(files)
	DirAccess.make_dir_recursive_absolute(project)
	for file_name: String in all:
		var file: FileAccess = FileAccess.open(project.path_join(file_name), FileAccess.WRITE)
		file.store_string(all[file_name])
		file.close()
	return project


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
