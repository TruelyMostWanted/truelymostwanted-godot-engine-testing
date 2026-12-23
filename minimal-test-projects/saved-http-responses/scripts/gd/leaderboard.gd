extends Control
## The leaderboard of the wiki guide: shows an answer of the server, saves it, and shows the saved one when no answer comes.

const SAVED_PATH = "user://leaderboard.tres"


func _ready() -> void:
	$HTTPRequest.response_received.connect(_on_response_received)
	# $HTTPRequest.request("https://example.com/api/leaderboard")


func show_board(response: HTTPResponse) -> void:
	for player in response.get_json()["players"]:
		var row := HBoxContainer.new()
		var name_label := Label.new()
		name_label.text = player["name"]
		name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(name_label)
		var score_label := Label.new()
		score_label.text = "%d" % player["score"]
		row.add_child(score_label)
		$Players.add_child(row)


func _on_response_received(response: HTTPResponse) -> void:
	if response.is_success():
		show_board(response)
		response.remove_header("Set-Cookie")
		var error := ResourceSaver.save(response, SAVED_PATH)
		if error != OK:
			push_warning("Leaderboard not saved: ", error_string(error))
	else:
		show_saved_board()


func show_saved_board() -> void:
	if not ResourceLoader.exists(SAVED_PATH):
		$Hint.text = "No connection. Play online once to see the board."
		return
	var saved := load(SAVED_PATH) as HTTPResponse
	if saved == null:
		$Hint.text = "The saved board is broken."
		return
	show_board(saved)
	$Hint.text = "No connection. Board from " + saved.get_header("Date", "an earlier day")
