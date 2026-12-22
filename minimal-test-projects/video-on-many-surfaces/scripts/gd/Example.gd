extends Node3D
## Minimal example of Video On Many Surfaces: the snippets of the wiki guide (steps 4 to 8), in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-On-Many-Surfaces

@onready var player: VideoStreamPlayer = $Player
var screen := DrawableTexture2D.new()


func _ready() -> void:
	# 4. The same with a script
	player.stream = load("res://video-on-many-surfaces/resources/music.webm")
	player.target_texture = screen
	var material := StandardMaterial3D.new()
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.albedo_texture = screen
	for tv: MeshInstance3D in [$TV1, $TV2, $TV3]:
		tv.material_override = material
	$Billboard.texture = screen
	$Menu/NowPlaying.texture = screen
	player.play()
	$Menu/NextSong.pressed.connect(_show_next_film)
	await get_tree().create_timer(2.0).timeout

	# 5. Show the next film
	_show_next_film()
	await get_tree().create_timer(2.0).timeout

	# 6. Use a screen with its own shape
	screen.setup(1024, 1024, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, Color.TRANSPARENT)
	await get_tree().create_timer(2.0).timeout

	# 7. Change the channel
	$News.target_texture = screen
	$News.play()
	player.paused = true
	await get_tree().create_timer(2.0).timeout

	# Back to the music, so that it can come to its end
	$News.stop()
	player.paused = false

	# 8. Far screens, and the end of the film
	screen.set_use_mipmaps(true)
	player.loop = false
	player.finished.connect(func() -> void: $TV1.hide())

	# The film is 3 s long
	await get_tree().create_timer(4.0).timeout
	print("TV1 visible after the end: ", $TV1.visible)
	get_tree().quit()


func _show_next_film() -> void:
	player.stream = load("res://video-on-many-surfaces/resources/next.webm")
	player.play()
