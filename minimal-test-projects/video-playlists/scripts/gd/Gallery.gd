extends Control
## Example of Video Playlists: step 3 of the wiki guide. A gallery with the four buttons of a music player.
## The keys 1, 2 and 3 stand for a click on a title. Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Playlists

@onready var player: VideoStreamPlayer = $Player


# 3. Go forward, back, or to any film
func _on_next_pressed() -> void:
	player.play_next_track()


func _on_previous_pressed() -> void:
	player.play_previous_track()


func _on_restart_pressed() -> void:
	player.restart_track()


func _on_finish_pressed() -> void:
	player.finish_track()


func _on_title_selected(index: int) -> void:
	player.play_track(index)


# Not in the guide: the title at the top, and the keys.
func _on_track_changed(index: int, _stream: VideoStream) -> void:
	var films: VideoStreamPlaylist = $Player.stream # The first film starts before _ready().
	$Title.text = "%d / %d %s" % [index + 1, films.streams.size(), films.get_stream_name(index)]


func _unhandled_key_input(event: InputEvent) -> void:
	var index: int = event.keycode - KEY_1
	if event.is_pressed() and not event.is_echo() and index >= 0 and index < player.stream.streams.size():
		_on_title_selected(index)
