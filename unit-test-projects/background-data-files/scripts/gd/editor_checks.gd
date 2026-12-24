@tool
extends EditorScript
## The checks that need the editor: the size limits of the data files, issue #866. GDScript only, the tests of the game are Test.gd and Test.cs.
## Open this script in the script editor and run it with File > Run (Ctrl+Shift+X).

const FORMATS: Array[String] = ["binary", "csv", "ini", "json", "toml", "xml", "yaml"]
## Both stand in project.godot.
const OLD_SETTINGS: Array[String] = ["data_files/docks/max_file_size_mb", "filesystem/data_tables/document_limit_mb"]

var _passed: int = 0
var _failed: int = 0


func _run() -> void:
	_passed = 0
	_failed = 0
	_test_limits()
	_test_old_project_settings()
	_test_one_piece_formats()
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
