extends Node
## Minimal example of Animated Images: the snippets of the wiki guide, in order, in one small game. Enter lets the
## explosion go off, Escape opens the pause menu. Without a window it plays itself and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Animated-Images

const RESOURCES := "res://animated-images/resources/"


func _ready() -> void:
	# Show it
	$CampFire.texture = load("res://animated-images/resources/fire.gif")
	$Sign/Fire.texture = $CampFire.texture

	# Control it
	var fire: AnimatedImageTexture = load("res://animated-images/resources/fire.gif")
	fire.speed_scale = 0.5
	fire.paused = true         # holds the frame
	fire.paused = false        # goes on
	fire.current_frame = 3
	fire.restart()

	# Keep it moving in the pause menu
	var circle: AnimatedImageTexture = load("res://animated-images/resources/loading.gif")
	circle.clock = &"always"
	$PauseMenu/Panel/Box/Circle.texture = circle

	# Many enemies
	$Enemy.sprite_frames = load("res://animated-images/resources/enemy_walk.gif")
	$Enemy.play("default")

	# Look into it
	var image: AnimatedImage = load("res://animated-images/resources/fire.gif").animated_image
	print(image.get_size(), " ", image.get_frame_count())
	var still: Image = image.get_frame_image(0)
	still.save_png("user://fire_still.png")

	# Example: the chat gets its pictures, here from the disk instead of a server. The one for Ben is still on its way.
	var wave := FileAccess.get_file_as_bytes(RESOURCES + "wave.gif")
	_receive($Chat/Ada, wave)
	if DisplayServer.get_name() != "headless":
		_receive($Chat/Cleo, wave.slice(0, 100)) # Broken, so it prints an error.
		return

	explode()
	await $Explosion.tree_exited
	print("The explosion is over.")
	get_tree().quit()


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed(&"ui_accept") and has_node(^"Explosion"):
		explode()
	elif event.is_action_pressed(&"ui_cancel"):
		get_tree().paused = not get_tree().paused
		$PauseMenu.visible = get_tree().paused


# Play it once
func explode() -> void:
	var explosion: AnimatedImageTexture = load("res://animated-images/resources/explosion.gif").duplicate()
	explosion.loop_mode = AnimatedImageTexture.LOOP_ONCE
	explosion.finished.connect($Explosion.queue_free)
	$Explosion.texture = explosion


## What the request of a message does when the picture has arrived.
func _receive(message: Node, body: PackedByteArray) -> void:
	message.get_node(^"Request").request_completed.emit(HTTPRequest.RESULT_SUCCESS, 200, PackedStringArray(), body)
