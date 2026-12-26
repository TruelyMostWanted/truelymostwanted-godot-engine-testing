extends Node
## A game of its own, started by the tests: it quits while it records a clip. The tests then look at the file.

const PATH := "user://record-clips-test/quit.webm"


func _ready() -> void:
	if ClipRecorderServer.start_recording(null, null, PATH) != OK:
		get_tree().quit(1)
		return
	await get_tree().create_timer(1.5).timeout
	get_tree().quit(0 if ClipRecorderServer.is_recording() else 2)
