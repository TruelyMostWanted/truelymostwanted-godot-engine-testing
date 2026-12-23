extends Node
## Minimal example of Application Parameters: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Application-Parameters


func _ready() -> void:
	# 1. Read your own parameters
	var level: int = ApplicationParameterServer.get_value("level", 1)
	var player: String = ApplicationParameterServer.get_value("name", "Player")
	var hardcore: bool = ApplicationParameterServer.get_value("hardcore", false)
	print("%s starts in level %d, hardcore: %s" % [player, level, hardcore])

	# 2. Ask for a parameter of the engine
	if ApplicationParameterServer.has_parameter("headless"):
		start_server()

	# 3. Open files that were dropped on the game
	for path: String in ApplicationParameterServer.get_values("", ApplicationParameter.KIND_GAME):
		print("Open ", path)

	# 4. Write the start line into a bug report
	var kinds := ApplicationParameter.KIND_GAME | ApplicationParameter.KIND_ENGINE
	print(ApplicationParameterServer.to_command_line(kinds, ["name"]))

	# 5. Start the game again
	# Only on request ("-- --restart") and only once, otherwise the game would never end.
	if ApplicationParameterServer.has_parameter("restart") and not OS.has_environment("APPLICATION_PARAMETERS_RESTARTED"):
		OS.set_environment("APPLICATION_PARAMETERS_RESTARTED", "1")
		OS.set_restart_on_exit(true, ApplicationParameterServer.to_arguments())
	get_tree().quit()

	# 6. Set the parameters in the editor
	# Open Debug, "Customize Run Instances...", and write these rows:
	#   Main Run Args:                        --level=2
	#   Launch Arguments of the second row:   --name "Red Fox" --max-fps 30    (with "Enable Multiple Instances")
	# Click the second row: the lower part shows what this game will get. Then press Play.


func start_server() -> void:
	print("No window: start the server")
