extends Node
## Minimal example of Text Files: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Text-Files


func _ready() -> void:
	var log: TextFile = TextFile.new()
	log.set_text("started\n")
	print("save: ", log.save("user://run.log"))
	# A .cfg loads as a TextFile; ConfigFile reads its values.
	var cfg := ConfigFile.new()
	print("parse: ", cfg.parse("volume=0.8\n[audio]\nmuted=false\n"))
	print("muted: ", cfg.get_value("audio", "muted"))
	DirAccess.remove_absolute("user://run.log")
	get_tree().quit()
