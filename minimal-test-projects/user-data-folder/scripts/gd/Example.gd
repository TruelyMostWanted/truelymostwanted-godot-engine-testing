extends Node
## Minimal example of User Data Folder: the snippets of the wiki guide, in order. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/User-Data-Folder


func _ready() -> void:
	# Write a save game
	var count := 0
	if FileAccess.file_exists("user://save.txt"):
		count = int(FileAccess.get_file_as_string("user://save.txt"))
	count += 1
	var file := FileAccess.open("user://save.txt", FileAccess.WRITE)
	file.store_string(str(count))
	print("Start number %d in %s" % [count, OS.get_user_data_dir()])
	get_tree().quit()
