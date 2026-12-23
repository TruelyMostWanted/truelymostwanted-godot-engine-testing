extends Node3D
## Minimal example of Controlling All Audio Players: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Controlling-All-Audio-Players

const RES := "res://controlling-all-audio-players/resources/"


## 4. Keep the music between scenes: forest and cave have this script.
class MusicLevel extends Node:
	var music: AudioStream

	func _ready() -> void:
		var player := AudioStreamPlayerServer.get_or_add_global_player(&"Music")
		if player.stream != music:
			player.bus = &"Music"
			player.crossfade_to(music, 2.0)


func _ready() -> void:
	# 1. Stop all steps (goblin and orc).
	print("Steps stopped: ", AudioStreamPlayerServer.stop("Steps", 0.5))
	await get_tree().create_timer(1.0).timeout
	print("Still playing: ", AudioStreamPlayerServer.get_playing_players().size())

	# 2. Pause one radio.
	print("Radio paused: ", AudioStreamPlayerServer.pause("/root/Level/House/Radio"))
	print("Radio resumed: ", AudioStreamPlayerServer.resume("/root/Level/House/Radio"))
	print("House paused: ", AudioStreamPlayerServer.pause("/root/Level/House/*")) # radio and fridge
	print("All stopped: ", AudioStreamPlayerServer.stop("*")) # every player, also the music

	# 3. Change anything else.
	for player in AudioStreamPlayerServer.find_players("Radio*"):
		player.pitch_scale = 0.8
	print("Radio pitch: ", $House/Radio.pitch_scale)

	# 4. Keep the music between scenes. Only for this example: it stays in the tree when the scene changes.
	get_tree().current_scene = null
	for level_name: String in ["Forest", "Cave", "Forest"]:
		var level := MusicLevel.new()
		level.name = level_name
		level.music = load(RES + "music.wav")
		get_tree().change_scene_to_node(level)
		await get_tree().create_timer(2.5).timeout
		print(level_name, ", music plays: ", AudioStreamPlayerServer.get_or_add_global_player(&"Music").playing)

	# 5. Show captions.
	AudioStreamPlayerServer.playing_changed.connect(_on_playing_changed)
	AudioStreamPlayerServer.play("/root/Level/Goblin/Steps")
	print("Caption: ", $Captions.text)
	AudioStreamPlayerServer.stop("Steps")
	print("Caption after the steps: ", $Captions.text)

	# 6. Let a file decide.
	var commands: Array[AudioCommand] = []
	CSVDeserializer.deserialize_from_file_into(RES + "cutscene.csv", commands)
	var sounds := AudioCommands.new()
	sounds.commands = commands
	AudioStreamPlayerServer.play("Steps")
	AudioStreamPlayerServer.play("Radio")
	print("Whole file: ", error_string(AudioStreamPlayerServer.execute_commands(sounds)))
	print("Only the radio: ", error_string(AudioStreamPlayerServer.execute(sounds.find_command(&"radio_off"))))
	await get_tree().create_timer(2.0).timeout
	print("Steps at ", $Goblin/Steps.volume_db, " dB, radio plays: ", $House/Radio.playing)

	get_tree().quit()


func _on_playing_changed(player: Node, playing: bool) -> void:
	if player.name == &"Steps":
		$Captions.text = "[steps]" if playing else ""
