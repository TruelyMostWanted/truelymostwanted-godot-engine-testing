extends Node
## Minimal example of Saved HTTP Responses: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Saved-HTTP-Responses


func _ready() -> void:
	# Replace with the first snippet of the guide.
	var version: Dictionary = Engine.get_version_info()
	print("Engine version: ", version.string)
	get_tree().quit()
