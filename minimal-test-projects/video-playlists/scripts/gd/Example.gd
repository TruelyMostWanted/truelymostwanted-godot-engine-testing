extends Control
## Example of Video Playlists: steps 1 and 2 of the wiki guide. Three films play as an intro, any key goes to the next one.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Playlists

## Turn it on to play the list that the script makes, instead of the file intro.tres.
@export var is_list_from_script: bool = false

@onready var player: VideoStreamPlayer = $Player


# 1. Put the films in a list
func play_extras() -> void:
	var extras := VideoStreamPlaylist.new()
	extras.add_stream(load("res://video-playlists/resources/studio.webm"))
	extras.add_stream(load("res://video-playlists/resources/story.ogv"))
	extras.loop = false # Play them once.
	$Player.stream = extras
	$Player.play()


# 2. Skip a film with a key
func _ready() -> void:
	player.finished.connect(_open_menu)
	player.track_changed.connect(_on_track_changed)
	if is_list_from_script:
		play_extras()


func _unhandled_key_input(event: InputEvent) -> void:
	if event.is_pressed() and not event.is_echo():
		player.play_next_track()


func _on_track_changed(index: int, _stream: VideoStream) -> void:
	$SkipHint.visible = index > 0


func _open_menu() -> void:
	get_tree().change_scene_to_file("res://video-playlists/scenes/menu.tscn")
