extends Node
## Example of Unit-Tests: runs the tests of marked_tests.gd as a build server does. Some of them fail on purpose.
## In the editor: Debugger > Tests > Run All.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Unit-Tests


func _ready() -> void:
	var project: String = ProjectSettings.globalize_path("res://")
	var arguments: PackedStringArray = ["--headless", "--path", project, "--run-tests", "--test-filter", "marked_tests.gd"]
	var output: Array = []
	var code: int = OS.execute(OS.get_executable_path(), arguments, output)
	print("".join(output))
	print("Exit code: ", code)
	get_tree().quit()
