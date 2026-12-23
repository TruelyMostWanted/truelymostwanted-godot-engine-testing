extends Node
## What reading the class names costs: the four rows of the concept (engine issue #1473), REQ-15 and REQ-18.
## Run it alone: godot --headless --path . res://scenes/measure_gd.tscn -- --baseline=<editor build without the feature>
## Without --baseline, the rows that compare with it stay open. --checks=<count> shortens the row with 1000 checks.
## Every time is the median of three runs. Only the row with 1000 checks runs once: it is already the sum of 1000 runs.

const ROOT: String = "user://command_line_measure"
const CASE_NAME: String = "command-line-measure-case"
const RUNS: int = 3
const LINES: int = 100

var _baseline: String = ""
var _checks: int = 1000


func _ready() -> void:
	for argument: String in OS.get_cmdline_user_args():
		if argument.begins_with("--baseline="):
			_baseline = argument.trim_prefix("--baseline=")
		elif argument.begins_with("--checks="):
			_checks = maxi(1, argument.trim_prefix("--checks=").to_int())
	_remove_all()

	var empty: String = _make_project("empty", 0)
	var small: String = _make_project("small", 100)
	var middle: String = _make_project("middle", 1000)
	var large: String = _make_project("large", 5000)
	var quit_script: Array[String] = ["--headless", "--script", "tools/quit.gd"]

	print("| Check | Expected | Measured |")
	print("|---|---|---|")
	# The first run of a project fills the file cache of the system: it is not counted.
	var empty_time: float = _median(OS.get_executable_path(), empty, quit_script)
	print("| Empty run | about 0.4 s | %.3f s%s |" % [empty_time, _baseline_time(empty, quit_script)])
	print("| 5000 scripts of %d lines, time added | at most 1 s | %.3f s%s |" % [LINES, _median(OS.get_executable_path(), large, quit_script) - empty_time, _baseline_time(large, quit_script)])
	print("| 100 scripts of %d lines, time added | at most 0.05 s | %.3f s%s |" % [LINES, _median(OS.get_executable_path(), small, quit_script) - empty_time, _baseline_time(small, quit_script)])
	_print_checks(middle)

	# The first import fills .godot, so that the editor finds a normal project.
	_run(OS.get_executable_path(), large, ["--headless", "--import"])
	_print_same("5000 scripts: editor start", large, ["--headless", "--editor", "--quit"])
	_print_same("5000 scripts: import", large, ["--headless", "--import"])
	_print_same("5000 scripts: game started from the editor", large, ["--editor-pid", str(OS.get_process_id()), "--headless", "--script", "tools/quit.gd"])

	_remove_all()
	get_tree().quit()


func _print_checks(project: String) -> void:
	var arguments: Array[String] = ["--headless", "--check-only", "--script", "tools/quit.gd"]
	var time: float = _repeat(OS.get_executable_path(), project, arguments, _checks)
	var text: String = "%.1f minutes" % (time / 60.0)
	if not _baseline.is_empty():
		text += ", without the feature %.1f minutes" % (_repeat(_baseline, project, arguments, _checks) / 60.0)
	print("| %d checks in a row, 1000 scripts | at most %.1f minutes | %s |" % [_checks, _checks / 100.0, text])


## A row that must stay as fast as before.
func _print_same(title: String, project: String, arguments: Array[String]) -> void:
	var time: float = _median(OS.get_executable_path(), project, arguments)
	if _baseline.is_empty():
		print("| %s | same within the noise | %.3f s, baseline open: start with --baseline=<editor> |" % [title, time])
		return
	var before: float = _median(_baseline, project, arguments)
	print("| %s | %.3f s, same within the noise | %.3f s |" % [title, before, time])


func _baseline_time(project: String, arguments: Array[String]) -> String:
	return "" if _baseline.is_empty() else ", whole run without the feature %.3f s" % _median(_baseline, project, arguments)


## Seconds, the median of three runs after one that is not counted.
func _median(engine: String, project: String, arguments: Array[String]) -> float:
	_run(engine, project, arguments)
	var times: Array[float] = []
	for _i: int in RUNS:
		times.append(_run(engine, project, arguments))
	times.sort()
	@warning_ignore("integer_division")
	return times[RUNS / 2]


func _repeat(engine: String, project: String, arguments: Array[String], count: int) -> float:
	var time: float = 0.0
	for _i: int in count:
		time += _run(engine, project, arguments)
	return time


func _run(engine: String, project: String, arguments: Array[String]) -> float:
	var all: PackedStringArray = ["--path", project]
	all.append_array(PackedStringArray(arguments))
	var output: Array = []
	var start: int = Time.get_ticks_usec()
	var code: int = OS.execute(engine, all, output, true)
	var time: float = (Time.get_ticks_usec() - start) / 1000000.0
	if code != 0:
		printerr("Run failed with exit code %d: %s\n%s" % [code, " ".join(all), "".join(output)])
	return time


## A project with [param count] scripts of 100 lines, 100 in a folder. Every fifth one has a class name.
func _make_project(title: String, count: int) -> String:
	var project: String = ProjectSettings.globalize_path(ROOT.path_join(title))
	_write(project.path_join("project.godot"), 'config_version=5\n\n[application]\n\nconfig/name="%s"\n' % CASE_NAME)
	_write(project.path_join("tools/quit.gd"), "extends SceneTree\n\nfunc _init() -> void:\n\tquit()\n")
	var body: String = "extends Node\n"
	@warning_ignore("integer_division")
	for i: int in LINES / 4:
		body += "\nfunc add_%d(value: int) -> int:\n\tvar sum: int = value + %d\n\treturn sum\n" % [i, i]
	for i: int in count:
		var header: String = "class_name Measured%d\n" % i if i % 5 == 0 else ""
		@warning_ignore("integer_division")
		_write(project.path_join("scripts/%d/script_%d.gd" % [i / 100, i]), header + body)
	return project


func _write(path: String, text: String) -> void:
	DirAccess.make_dir_recursive_absolute(path.get_base_dir())
	var file: FileAccess = FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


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
