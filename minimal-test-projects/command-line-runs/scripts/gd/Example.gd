extends Node
## Minimal example of Command Line Runs: step 5 of the wiki guide. The scripts of step 1 are in units/ and tools/.
## Steps 2 and 3, in this project: godot --headless [--check-only] --script command-line-runs/tools/print_enemy.gd
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Command-Line-Runs


func _ready() -> void:
	# 5. List all classes
	for entry: Dictionary in ProjectSettings.get_global_class_list():
		print(entry["class"], " is in ", entry["path"])
	get_tree().quit()
