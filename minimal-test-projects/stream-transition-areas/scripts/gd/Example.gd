extends Node3D
## The walk of the guide: a forest, a city beside it and a tavern in the city. The areas change the music with no script,
## this script only moves the walker and shows what plays. Without a window it checks the walk once and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Stream-Transition-Areas
## Keys: A and D walk, B crosses the city border five times in a row, P pauses.

const SPEED := 6.0
const BORDER := -4.0

## Where the walker goes by himself, in meters along the road.
@export var stops: PackedFloat32Array = PackedFloat32Array([2, 11, 2, -20])
## What the check without a window has to hear.
@export var songs: PackedStringArray = PackedStringArray(["forest", "calm", "river", "calm", "forest"])

var _route: PackedFloat32Array
var _heard: PackedStringArray
var _is_steered := false
var _is_checking := DisplayServer.get_name() == "headless"

@onready var _walker: CharacterBody3D = $Level/Walker
@onready var _music: AudioStreamPlayer = $Level/Music
@onready var _rain: AudioStreamPlayer = $Level/Rain
@onready var _crowd: AudioStreamPlayer = $Level/Crowd


func _ready() -> void:
	_route = stops.duplicate()
	_music.stream_changed.connect(_on_music_changed)


func _physics_process(_delta: float) -> void:
	if get_tree().paused:
		return
	var direction := Input.get_axis("ui_left", "ui_right")
	direction += float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A))
	if direction != 0.0:
		_is_steered = true
		_route.clear()
	elif not _route.is_empty():
		var way := _route[0] - _walker.position.x
		direction = signf(way)
		if absf(way) < 0.2:
			_route.remove_at(0)
			if _route.is_empty():
				_on_walk_ended()
	_walker.velocity = Vector3(clampf(direction, -1.0, 1.0) * SPEED, 0, 0)
	_walker.move_and_slide()


func _process(_delta: float) -> void:
	$Info.text = "%s\nMusic: %s\nRain: %s\nCrowd: %.0f dB\n\nA, D: walk   B: cross the border five times   P: pause" % [
			"Paused" if get_tree().paused else "%.0f m" % _walker.position.x, _describe(_music), _describe(_rain), _crowd.volume_db]


func _unhandled_key_input(event: InputEvent) -> void:
	var key := event as InputEventKey
	if not key.pressed or key.echo:
		return
	if key.physical_keycode == KEY_P:
		get_tree().paused = not get_tree().paused
	elif key.physical_keycode == KEY_B:
		_is_steered = true
		_route.clear()
		for i in 5:
			_route.append_array([BORDER + 1.5, BORDER - 1.5])


func _describe(player: AudioStreamPlayer) -> String:
	if not player.is_playing():
		return "silent"
	return "%s, %.0f %%" % [player.stream.resource_path.get_file(), player.get_fade_gain() * 100.0]


func _on_music_changed(stream: AudioStream) -> void:
	var song := stream.resource_path.get_file().get_basename()
	_heard.append(song)
	print("%.0f m: %s" % [_walker.position.x, song])
	if _is_checking and song == "calm" and _heard.count(song) == 1:
		await get_tree().create_timer(1.1).timeout
		print("City music 1 s after the gate: %.0f %%" % (_music.get_fade_gain() * 100.0))
		if _music.get_fade_gain() < 1.0:
			_fail("The city music is not at full volume.")


func _on_walk_ended() -> void:
	if _is_checking:
		if _heard != songs:
			_fail("Heard %s, not %s." % [_heard, songs])
			return
		get_tree().quit()
	elif not _is_steered:
		await get_tree().create_timer(8.0).timeout # Hear the rain come back.
		if not _is_steered:
			_route = stops.duplicate()


func _fail(message: String) -> void:
	push_error(message)
	get_tree().quit(1)
	set_physics_process(false)
