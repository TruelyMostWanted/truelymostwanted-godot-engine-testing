extends Node3D
## Minimal example of Audio Spectrum Texture: the snippets of the wiki guide, in order.
## A menu, a radio with bars and an electric line, and a lamp. Step 1 stands in the scene.
## A headless run draws no frames, so all pictures stay silent there.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Spectrum-Texture

var bass := AudioSpectrumTexture.new()

@onready var bars: ColorRect = $MainMenu/Bars
@onready var play: Button = $MainMenu/Buttons/Play
@onready var lamp: OmniLight3D = $Lamp


func _ready() -> void:
	# Step 2: The same in code
	var menu_texture := AudioSpectrumTexture.new()
	menu_texture.bus = &"Music"
	menu_texture.width = 32
	bars.material.set_shader_parameter("audio_texture", menu_texture)

	# The example presses Play by itself.
	$MainMenu/Buttons/Quit.pressed.connect(get_tree().quit)
	get_tree().create_timer(3.0).timeout.connect(play.pressed.emit)
	await play.pressed
	$MainMenu.hide()

	# Step 3: A radio that shows only its own sound. It is still off: no bars, although the music plays.
	await get_tree().create_timer(2.0).timeout
	var radio: AudioStreamPlayer3D = $Radio/Player
	radio.playback_type = AudioServer.PLAYBACK_TYPE_STREAM # On the web, samples give no data.
	radio.play()
	await get_tree().create_timer(3.0).timeout

	# The listener goes 200 m away. The display moves the same.
	$FarAway.make_current()
	await get_tree().create_timer(3.0).timeout
	$FarAway.clear_current()

	# Step 4: An electric line for a voice
	var audio_texture := AudioSpectrumTexture.new()
	audio_texture.set_player(radio)
	audio_texture.mode = AudioSpectrumTexture.MODE_WAVEFORM
	audio_texture.width = 256
	audio_texture.waveform_length = 0.02
	$Radio/Screen/Line.material.set_shader_parameter("audio_texture", audio_texture)
	$Radio/Screen/Bars.hide()
	$Radio/Screen/Line.show()
	print("The line shows the player: ", audio_texture.get_player().name)
	await get_tree().create_timer(3.0).timeout

	# Step 5: Tune the bars. They fall more slowly.
	menu_texture.fall_time = 0.8
	$MainMenu.show()
	await get_tree().create_timer(3.0).timeout
	$MainMenu.hide()

	# Step 6: A lamp that pulses with the bass
	bass.bus = &"Music"
	bass.width = 1
	bass.min_frequency = 40.0
	bass.max_frequency = 120.0
	await get_tree().create_timer(3.0).timeout
	print("Energy of the lamp: ", lamp.light_energy)
	get_tree().quit()


func _process(_delta: float) -> void:
	lamp.light_energy = 1.0 + 4.0 * bass.get_image().get_pixel(0, 0).r
