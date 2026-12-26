extends Node3D
## Minimal example of Texture Paths: the valley of the wiki guide, step 4.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Texture-Paths


func _ready() -> void:
	# 4. Lay rails in 3D
	var rails := add_rails($Track)
	if DisplayServer.get_name() == "headless":
		await get_tree().create_timer(0.2).timeout
		print("The rails are as long as the valley: ", rails.get_aabb().size.z > 15.0)
		get_tree().quit()


func _process(delta: float) -> void:
	for wagon: PathFollow3D in $Track.find_children("*", "PathFollow3D", false):
		wagon.progress -= 2.0 * delta # The engine is at the front, on its way to the start of the path.


func add_rails(track: Path3D) -> TexturePath3D:
	var rails := TexturePath3D.new()
	rails.texture = preload("res://texture-paths/textures/rails.png")
	rails.tiling_mode = LineBase3D.TILING_MODE_TILE
	rails.width = 2.0
	rails.position.y = 0.03
	track.add_child(rails)
	return rails
