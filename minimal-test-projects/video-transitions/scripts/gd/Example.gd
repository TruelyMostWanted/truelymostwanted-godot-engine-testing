extends Node3D
## Minimal example of Video Transitions: the snippets of the wiki guide (steps 2, 3 and 6), in order.
## Two TVs share one texture. The key E changes the channel.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Transitions

# 2. Change the channel
@export var player: VideoStreamPlayer
@export var channels: Array[VideoStream]

var current := 0


func _ready() -> void:
	next_channel()
	await get_tree().create_timer(2.0).timeout

	# Another transition in the call
	var news: VideoStream = channels[2]
	current = 2
	player.transition_to(news, preload("res://video-transitions/resources/black.tres"))
	await get_tree().create_timer(2.0).timeout

	# 3. A list of its own for this TV
	player.transitions = preload("res://video-transitions/resources/tv_channels.tres")
	next_channel()
	await get_tree().create_timer(2.0).timeout

	# 6. Know when it is done
	player.transition_finished.connect(_on_transition_finished)
	next_channel()
	await get_tree().create_timer(2.0).timeout
	next_channel()
	await get_tree().create_timer(2.0).timeout
	print("Channel: ", $ChannelName.text)

	# In a window, the TV stays and waits for the key
	if DisplayServer.get_name() == "headless":
		get_tree().quit()


func next_channel() -> void:
	current = (current + 1) % channels.size()
	player.transition_to(channels[current])


func _on_transition_finished() -> void:
	$ChannelName.text = channels[current].resource_path.get_file()
