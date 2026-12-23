extends FeatureTest
## The warning for project files missing from an export (#948): packs the small game in game/, starts it as a second run
## and compares its output. Same tests as scripts/cs/Test.cs.

const PACK := "user://missing_export_files_game.pck"
const EXTRA_PACK := "user://missing_export_files_extra.pck"
const GAME_SCRIPT := "res://game/read_files.gd"
const PROJECT := "config_version=5\n[application]\nconfig/name=\"missing-export-files-game\"\n"

## The calls that were silent and what they give back, as before (REQ-8). 7 is ERR_FILE_NOT_FOUND.
const FILE_RESULTS: Dictionary[String, String] = {
	"open": "null, 7",
	"open_encrypted": "null, 7",
	"open_encrypted_with_pass": "null, 7",
	"open_compressed": "null, 7",
	"get_file_as_string": "0, 7",
	"get_file_as_bytes": "0, 7",
	"get_md5": "",
	"get_sha256": "",
	"load": "7",
	"load_encrypted": "7",
	"load_encrypted_pass": "7",
}
## 31 is ERR_INVALID_PARAMETER.
const OTHER_RESULTS: Dictionary[String, String] = {
	"spelling": "null, 7",
	"converted": "null, 7",
	"folder": "null, 31",
	"credits": "null, 7",
	"file_exists": "false",
	"dir_exists": "false",
	"user": "null, 7",
	"write": "null",
}

const FILE_TEXT := "'%s' is not in this exported project or a loaded pack. Add it to the filters for non-resource files in Project > Export > Resources, for example \"*.txt\"."
const SPELLING_TEXT := "'res://docs/Intro.txt' does not exist, but 'res://docs/intro.txt' does. Upper and lower case must match in an export."
const CONVERTED_TEXT := "'res://icon.png' was converted for the export, its original is not included. Use load(), or choose \"Keep File (exported as is)\" in the Import dock."
const FOLDER_TEXT := "The folder 'res://data' is not in this exported project or a loaded pack. Check the filters in Project > Export > Resources."
## One part of each text, to count every warning of the feature.
const TEXT_PARTS: Array[String] = ["in this exported project or a loaded pack.", "was converted for the export", "must match in an export."]


func _run_tests() -> void:
	if not OS.has_feature("pc"):
		print("  SKIP  needs a desktop platform to start a second process")
		return
	_write_pack(PACK, true)
	_write_pack(EXTRA_PACK, false)
	_test_packed_game()
	_test_no_reads()
	_test_run_from_project()
	DirAccess.remove_absolute(PACK)
	DirAccess.remove_absolute(EXTRA_PACK)


## Leaves out credits.txt and the folder data, and has only the converted copy of icon.png.
func _write_pack(path: String, with_game: bool) -> void:
	var packer := PCKPacker.new()
	expect_equal(packer.pck_start(path), OK, "%s is created" % path)
	if with_game:
		packer.add_file_from_buffer("project.godot", PROJECT.to_utf8_buffer())
		packer.add_file("game/read_files.gd", GAME_SCRIPT)
	packer.add_file("docs/intro.txt", "res://game/docs/intro.txt")
	packer.add_file_from_buffer("icon.png.import", "[remap]\n".to_utf8_buffer())
	expect_equal(packer.flush(), OK, "%s is written" % path)


func _run_game(option: String, source: String, mode: String) -> String:
	var args := PackedStringArray(["--headless", option, ProjectSettings.globalize_path(source), "-s", GAME_SCRIPT, "--", mode])
	var output: Array = []
	var code: int = OS.execute(OS.get_executable_path(), args, output, true)
	expect_equal(code, 0, "the second run (%s) ends without an error code" % mode.get_file())
	return output[0]


func _get_results(output: String) -> Dictionary:
	for line: String in output.split("\n"):
		if line.begins_with("RESULTS "):
			return JSON.parse_string(line.trim_prefix("RESULTS "))
	return {}


func _count_warnings(output: String) -> int:
	var count: int = 0
	for part: String in TEXT_PARTS:
		count += output.count(part)
	return count


func _test_results(results: Dictionary, run: String) -> void:
	for call_name: String in FILE_RESULTS:
		expect_equal(results.get(call_name), FILE_RESULTS[call_name], "REQ-8 %s: result of %s" % [run, call_name])
	for call_name: String in OTHER_RESULTS:
		expect_equal(results.get(call_name), OTHER_RESULTS[call_name], "REQ-8 %s: result of %s" % [run, call_name])


func _test_packed_game() -> void:
	var output: String = _run_game("--main-pack", PACK, "reads")
	var results: Dictionary = _get_results(output)
	_test_results(results, "packed game")
	expect_equal(results.get("intro"), "Welcome to the game.", "a file of the pack is read")

	for call_name: String in FILE_RESULTS:
		var text: String = FILE_TEXT % ("res://missing/%s.txt" % call_name)
		expect_equal(output.count(text), 1, "REQ-1, REQ-5: %s warns once" % call_name)
	expect_equal(output.count(FILE_TEXT % "res://credits.txt"), 1, "credits.txt read 100 times warns once")
	expect_equal(output.count(FOLDER_TEXT), 1, "REQ-6: a missing folder warns once")
	expect_equal(output.count(SPELLING_TEXT), 1, "another spelling warns once")
	expect_equal(output.count(CONVERTED_TEXT), 1, "a converted copy warns once")

	expect_equal(output.count("'res://quiet"), 0, "REQ-9: file_exists(), dir_exists_absolute() and writing stay quiet")
	expect_equal(output.count("'user://"), 0, "REQ-10: a missing user:// file stays quiet")
	expect_equal(_count_warnings(output), FILE_RESULTS.size() + 4, "no other path warns")


func _test_no_reads() -> void:
	var output: String = _run_game("--main-pack", PACK, "none")
	expect_equal(_count_warnings(output), 0, "REQ-12: the start of a game without reads stays quiet")

	output = _run_game("--main-pack", PACK, "load")
	expect(output.contains("LOADED false"), "the resource is missing")
	expect_equal(_count_warnings(output), 0, "REQ-12: load() reads through the engine and stays quiet")


func _test_run_from_project() -> void:
	var output: String = _run_game("--path", "res://", "reads")
	_test_results(_get_results(output), "project")
	expect_equal(_count_warnings(output), 0, "REQ-11: a run from the project folder stays quiet")

	output = _run_game("--path", "res://", ProjectSettings.globalize_path(EXTRA_PACK))
	expect(output.contains("PACK true"), "the extra pack is loaded")
	var results: Dictionary = _get_results(output)
	_test_results(results, "extra pack")
	expect_equal(results.get("intro"), "Welcome to the game.", "a file of the extra pack is read")
	expect_equal(_count_warnings(output), 0, "REQ-11: a run from the project folder with an extra pack stays quiet")
