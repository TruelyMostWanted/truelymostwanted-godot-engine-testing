@tool
extends EditorScript
## The checks that need the editor: the size limits of the data files and the save of a large table in the Tables dock, issue #866. GDScript only, the tests of the game are Test.gd and Test.cs.
## Open this script in the script editor and run it with File > Run (Ctrl+Shift+X).

const FORMATS: Array[String] = ["binary", "csv", "ini", "json", "toml", "xml", "yaml"]
## Both stand in project.godot.
const OLD_SETTINGS: Array[String] = ["data_files/docks/max_file_size_mb", "filesystem/data_tables/document_limit_mb"]
const LARGE_COUNT := 100000
const LARGE_NOTE := "padding that grows the file"
const MAX_WAIT_MSEC := 60000

## Keeps this script alive while it waits for frames.
static var _running: EditorScript

var _passed: int = 0
var _failed: int = 0


func _run() -> void:
	_passed = 0
	_failed = 0
	_test_limits()
	_test_old_project_settings()
	_test_one_piece_formats()
	_running = self
	for format: String in ["csv", "json"]:
		await _test_large_table_save(format)
	_running = null
	print("== background-data-files (editor): %d passed, %d failed" % [_passed, _failed])


func _expect(condition: bool, message: String) -> void:
	if condition:
		_passed += 1
		print("  PASS  %s" % message)
	else:
		_failed += 1
		printerr("  FAIL  %s" % message)


func _limit_of(format: String) -> String:
	return "data_files/%s/max_file_size_mb" % format


func _read_limits() -> Dictionary:
	var settings := EditorInterface.get_editor_settings()
	var limits := {}
	for format: String in FORMATS:
		limits[format] = settings.get_setting(_limit_of(format))
	return limits


func _test_limits() -> void:
	var settings := EditorInterface.get_editor_settings()
	var names: Array[String] = []
	for property: Dictionary in settings.get_property_list():
		var name: String = property.name
		if name.begins_with("data_files/") and name.ends_with("/max_file_size_mb"):
			names.append(name)
	names.sort()
	var expected: Array[String] = []
	for format: String in FORMATS:
		expected.append(_limit_of(format))
	_expect(names == expected, "REQ-9: one size limit per format under Data Files (%s)" % str(names))

	for format: String in FORMATS:
		var limit := _limit_of(format)
		_expect(settings.property_get_revert(limit) == 4, "REQ-44: %s, the limit is 4 MiB by default" % format)
		var before := _read_limits()
		settings.set_setting(limit, before[format] + 1)
		var after := _read_limits()
		settings.set_setting(limit, before[format])
		var changed := before.duplicate()
		changed[format] += 1
		_expect(after == changed, "REQ-44: %s, the limit changes for this format only" % format)


func _test_old_project_settings() -> void:
	for setting: String in OLD_SETTINGS:
		var is_custom := ProjectSettings.has_setting(setting) and ProjectSettings.property_get_revert(setting) == null
		_expect(is_custom, "REQ-10: %s is in project.godot, the engine has no such setting" % setting)


func _test_one_piece_formats() -> void:
	for extension: String in ["ini", "xml", "yaml", "toml"]:
		_expect(not DataTableView.is_pageable("res://data." + extension), "REQ-45: %s is read in one piece, not page by page" % extension)
	for extension: String in ["csv", "json"]:
		_expect(DataTableView.is_pageable("res://data." + extension), "REQ-45: %s is read page by page" % extension)


func _wait_until(condition: Callable) -> bool:
	var tree := EditorInterface.get_base_control().get_tree()
	var end := Time.get_ticks_msec() + MAX_WAIT_MSEC
	while not condition.call():
		if Time.get_ticks_msec() > end:
			return false
		await tree.process_frame
	await tree.process_frame
	await tree.process_frame
	return true


func _find_dock_button(dock: Node, tooltip: String) -> Button:
	for button: Button in dock.find_children("*", "Button", true, false):
		if button.tooltip_text.begins_with(tooltip):
			return button
	return null


func _read_dock_label(dock: Node, end: String) -> String:
	for label: Label in dock.find_children("*", "Label", true, false):
		if label.visible and label.text.ends_with(end):
			return label.text
	return ""


## Ctrl+S, as a person saves: EditorInterface.save_all_scenes() writes no data file while no scene is open.
func _press_save() -> void:
	for is_pressed: bool in [true, false]:
		var event := InputEventKey.new()
		event.keycode = KEY_S
		event.physical_keycode = KEY_S
		event.ctrl_pressed = true
		event.pressed = is_pressed
		EditorInterface.get_base_control().get_tree().root.push_input(event)


## Changes one cell of a file above 4 MiB in the Tables dock and saves it: every other row keeps its text.
func _test_large_table_save(format: String) -> void:
	var is_json := format == "json"
	var path := "res://editor_large." + format
	var lines := PackedStringArray(["[" if is_json else "id,name,note"])
	for id: int in LARGE_COUNT:
		if is_json:
			lines.append("{\"id\":%d,  \"name\":\"Item %d\",\"note\":\"%s\"}%s" % [id, id, LARGE_NOTE, "," if id < LARGE_COUNT - 1 else ""])
		else:
			lines.append("0%d,\"Item %d\",%s" % [id, id, LARGE_NOTE])
	if is_json:
		lines.append("]")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("\n".join(lines) + "\n")
	file.close()
	_expect(FileAccess.get_size(path) > 4 * 1024 * 1024, "REQ-6: %s, the file is above 4 MiB" % format)

	EditorInterface.edit_resource(ResourceLoader.load(path))
	var docks := EditorInterface.get_base_control().find_children("*", "FileDataTablesDock", true, false)
	var dock: Node = docks[0] if not docks.is_empty() else null
	_expect(dock != null, "REQ-6: %s, the Tables dock is there" % format)
	if dock == null:
		return
	var is_counted := await _wait_until(func() -> bool: return _read_dock_label(dock, " rows") == "100,000 rows")
	_expect(is_counted, "REQ-6: %s, the dock counts all rows" % format)
	if is_counted:
		_find_dock_button(dock, "Edit Mode").pressed.emit()
		var grid: DataTableGrid = dock.find_children("*", "DataTableGrid", true, false)[0]
		await _wait_until(func() -> bool: return grid.editable)
		grid.cell_edited.emit(5, 1, "Changed, here")
		_expect(FileAccess.get_file_as_string(path) == "\n".join(lines) + "\n", "REQ-6: %s, nothing is written before the save" % format)
		grid.grab_focus()
		_press_save()
		var changed := lines.duplicate()
		changed[6] = changed[6].replace("\"Item 5\"", "\"Changed, here\"")
		var expected := "\n".join(changed) + "\n"
		var is_saved := await _wait_until(func() -> bool: return FileAccess.get_file_as_string(path) == expected)
		_expect(is_saved, "REQ-6: %s, the edit is saved, every other row is as before" % format)
		await _wait_until(func() -> bool: return _read_dock_label(dock, "not saved").is_empty() and _read_dock_label(dock, " rows") == "100,000 rows")
		_expect(str(grid.table.get_cell(5, 1)) == "Changed, here", "REQ-6: %s, the dock shows the saved row" % format)
		_expect(not FileAccess.file_exists(path + ".tmp"), "REQ-6: %s, no .tmp file is left" % format)
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
