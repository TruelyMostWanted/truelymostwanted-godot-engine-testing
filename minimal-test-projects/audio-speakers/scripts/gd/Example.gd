extends Node3D
## Minimal example of Audio Speakers: the snippets of the wiki guide, in order. A club with two songs, a film with two boxes and a car radio.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Speakers


# 1. Give the music its own bus. Here with a script, before the speakers of the scene look for it.
func _enter_tree() -> void:
	for bus_name: String in ["DJ", "Cinema", "Radio", "Jukebox"]:
		AudioServer.add_bus()
		AudioServer.set_bus_name(AudioServer.bus_count - 1, bus_name)


func _ready() -> void:
	start_music()
	place_speakers()
	only_from_speakers()
	set_up_cinema()
	$Film.play()
	$Radio.play()
	set_inside(true)
	add_jukebox(Vector2(400, 300))

	print("Speakers of the club: ", $Speakers.get_child_count())
	print("Output of the bus DJ: ", AudioServer.get_bus_output_mode(AudioServer.get_bus_index(&"DJ")))
	print("Radio inside: ", $RadioInside.enabled, ", outside: ", $RadioOutside.enabled)
	# With a window the club stays open to listen to it.
	if DisplayServer.get_name() == "headless":
		get_tree().quit()


# 2. Play the songs on this bus
func start_music() -> void:
	$SongA.bus = &"DJ"
	$SongB.bus = &"DJ"
	$SongA.play()
	$SongB.play()


# 3. Place the speakers
func place_speakers() -> void:
	for place: Vector3 in [Vector3(-6, 3, -4), Vector3(6, 3, -4), Vector3(0, 3, 8)]:
		var speaker := AudioSpeaker3D.new()
		speaker.bus = &"DJ"
		speaker.max_distance = 40.0
		speaker.position = place
		# 4. Let a box point somewhere
		speaker.emission_angle_enabled = true
		$Speakers.add_child(speaker)


# 5. Choose how the bus is heard
func only_from_speakers() -> void:
	var dj: int = AudioServer.get_bus_index(&"DJ")
	AudioServer.set_bus_output_mode(dj, AudioServer.BUS_OUTPUT_MODE_SPEAKERS_ONLY)


# 6. Sound of a film from two boxes
func set_up_cinema() -> void:
	$Film.bus = &"Cinema"
	$BoxLeft.stereo_side = AudioServer.STEREO_SIDE_LEFT
	$BoxRight.stereo_side = AudioServer.STEREO_SIDE_RIGHT


# 7. A car radio
func set_inside(inside: bool) -> void:
	$RadioOutside.enabled = not inside
	$RadioInside.enabled = inside


# 8. Speakers in 2D
func add_jukebox(place: Vector2) -> void:
	var speaker := AudioSpeaker2D.new()
	speaker.bus = &"Jukebox"
	speaker.max_distance = 600.0
	speaker.position = place
	add_child(speaker)
