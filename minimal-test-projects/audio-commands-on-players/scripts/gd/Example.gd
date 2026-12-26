extends AudioStreamPlayer3D
## Minimal example of Audio Commands On Players: the snippets of the wiki guide, in order. This script is the jukebox, Car.gd is steps 4 and 6.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Commands-On-Players
## Step 1 is the scene: the node Jukebox plays resources/radio.tres on the bus "Radio". With a window the example stays open.

# Step 2: run a command on the player.
@export var commands: AudioCommands

func _on_next_pressed() -> void:
	var error := execute(commands.find_command(&"next"))
	if error != OK:
		push_warning("next failed: %s" % error_string(error))

# Step 3: move the playlist.
func _on_coin_inserted() -> void:
	var start := AudioCommands.new()
	start.add_command(commands.find_command(&"loud"))
	start.add_command(commands.find_command(&"next"))
	execute_commands(start)

# Step 5: reach all radios at once.
func _on_all_radios_pressed() -> void:
	var next := commands.find_command(&"next")
	next.channel = &"Radio*"
	AudioStreamPlayerServer.execute(next)

# The buses of the settings menu with their first volume, "Radio" of step 1 among them. They stand before the players, speakers and sliders look for them.
func _enter_tree() -> void:
	var volumes := { &"Master": 0.8, &"Music": 0.6, &"Radio": db_to_linear(-3.0), &"Effects": 0.9 }
	for bus_name: StringName in volumes:
		if AudioServer.get_bus_index(bus_name) == -1:
			AudioServer.add_bus()
			AudioServer.set_bus_name(AudioServer.bus_count - 1, bus_name)
		AudioServer.set_bus_volume_linear(AudioServer.get_bus_index(bus_name), volumes[bus_name])

func _ready() -> void:
	%Next.pressed.connect(_on_next_pressed)
	%Coin.pressed.connect(_on_coin_inserted)
	%AllRadios.pressed.connect(_on_all_radios_pressed)
	track_changed.connect(func(index: int, _stream: AudioStream) -> void: %Song.text = (stream as AudioStreamPlaylist).get_stream_name(index))

	# Without a window: one press on each button, a ride in the car, another station, then quit.
	if DisplayServer.get_name() == "headless":
		_on_next_pressed()
		await track_changed
		print("The jukebox starts: ", %Song.text)
		_on_next_pressed()
		await track_changed
		print("After Next: ", %Song.text)
		_on_coin_inserted()
		await get_tree().create_timer(0.7).timeout
		print("After the coin: %s at %d dB" % [%Song.text, volume_db])
		_on_all_radios_pressed()
		$"../Car".enter_car()
		await get_tree().create_timer(1.0).timeout
		print("In the car: outside %d dB, inside %d dB" % [$"../Car/Outside".volume_db, $"../Car/Inside".volume_db])
		$"../Car"._on_rock_pressed()
		await get_tree().create_timer(2.5).timeout
		print("The station of the car: ", $"../Car/Radio".stream.resource_path.get_file())
		get_tree().quit()
