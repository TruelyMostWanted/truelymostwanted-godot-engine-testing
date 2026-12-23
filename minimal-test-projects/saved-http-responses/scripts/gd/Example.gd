extends Node
## Minimal example of Saved HTTP Responses: the leaderboard of the wiki guide in four states.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Saved-HTTP-Responses
## Nothing is sent over the network: every answer is handed in through the signal of the HTTPRequest node.

const LEADERBOARD := preload("res://saved-http-responses/scenes/leaderboard_gd.tscn")


func _ready() -> void:
	# True from the second run on. On the web also after a reload of the page.
	print("Saved board at start: ", ResourceLoader.exists("user://leaderboard.tres"))

	# Write an answer by hand: take a copy, so the sample file stays as it is.
	var board: HTTPResponse = load("res://saved-http-responses/resources/board.tres").duplicate()

	# Test an error.
	var server_down := HTTPResponse.new()
	server_down.result = HTTPRequest.RESULT_CANT_CONNECT
	server_down.status_code = 0

	var not_found := HTTPResponse.new()
	not_found.status_code = 404
	not_found.set_header("Content-Type", "application/json")
	not_found.text = '{"error": "no such board"}'

	_show_state("Offline at start", server_down)
	_show_state("Online", board)
	_show_state("Offline, saved", server_down)
	_show_state("Not found", not_found)
	get_tree().quit()


func _show_state(title: String, response: HTTPResponse) -> void:
	var leaderboard := LEADERBOARD.instantiate()
	add_child(leaderboard)
	leaderboard.get_node("HTTPRequest").response_received.emit(response)
	var rows: int = leaderboard.get_node("Players").get_child_count()
	print(title, ": ", rows, " rows, hint: ", leaderboard.get_node("Hint").text)
	leaderboard.free()
