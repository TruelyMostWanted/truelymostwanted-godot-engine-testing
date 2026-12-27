extends Node3D
## Changes the environment of the valley: by a key with WorldEnvironment.transition_to(), and by walking
## into the forest, where an EnvironmentTransitionArea3D does it. Without a key it shows a tour.
##
## The engine changes sky, fog, light from the sky, exposure and colors. Sun, lamps, rain and wind are no
## part of an Environment: this script moves them along with the same time and the same curve.

const CLEAR_DAY: Environment = preload("res://environment-transition-areas/resources/data/clear_day.tres")
const EVENING: Environment = preload("res://environment-transition-areas/resources/data/evening.tres")
const STORM_NIGHT: Environment = preload("res://environment-transition-areas/resources/data/storm_night.tres")
const FOGGY_FOREST: Environment = preload("res://environment-transition-areas/resources/data/foggy_forest.tres")

## What the key Space goes through.
const LOOKS: Array[Environment] = [CLEAR_DAY, EVENING, STORM_NIGHT, FOGGY_FOREST]
## What the keys 1, 2 and 3 choose.
const TRANSITIONS: Array[EnvironmentTransition] = [
	preload("res://environment-transition-areas/resources/data/in_5s.tres"),
	preload("res://environment-transition-areas/resources/data/in_10s.tres"),
	preload("res://environment-transition-areas/resources/data/in_15s.tres"),
]
## The metadata of a look that this script moves along, see the Inspector of the four files.
const COMPANIONS: Array[StringName] = [&"sun_degrees", &"sun_color", &"sun_energy", &"moon_energy", &"lamps", &"rain", &"wind"]

const IDLE_SECONDS := 8.0
const TOUR_SPEED := 2.2
const TOUR_LENGTH := 131.0
const START := Vector3(1.8, 1.5, 58.0)

var _choice := 0
var _look := CLEAR_DAY
var _transition: EnvironmentTransition
var _from := {}
var _now := {}
var _elapsed := 0.0
var _is_changing := false
var _cause := ""

var _idle := 0.0
var _is_touring := false
var _is_starting_tour := false
var _tour_time := 0.0
var _tour_step := 0

@onready var _world: WorldEnvironment = $WorldEnvironment
@onready var _forest: EnvironmentTransitionArea3D = $ForestArea
@onready var _walker := $Walker
@onready var _hud := $Hud
@onready var _road: Curve3D = $Land/Road.curve


func _ready() -> void:
	_world.transition_finished.connect(_on_transition_finished)
	get_window().content_scale_size = Vector2i(1280, 720)
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_CANVAS_ITEMS
	_choose(0)
	_show_at_once(CLEAR_DAY)
	if OS.has_feature("web"):
		await _show_all_once()
	if "--tour" in OS.get_cmdline_user_args():
		_start_tour()


## In the browser the game stands still while a shader is built, and that happens when it is first seen. So every look
## and the middle of every change are shown once behind black, before the walk starts: from above, in the forest where
## no lamp reaches, and from the walker.
func _show_all_once() -> void:
	_is_starting_tour = true # No keys and no tour yet.
	set_process(false)
	_hud.cover()
	_world.set_block_signals(true) # These changes are none of the walk.
	var near := get_viewport().get_camera_3d()
	var above := Camera3D.new()
	var forest := Camera3D.new()
	for camera: Camera3D in [above, forest]:
		camera.far = near.far
		add_child(camera)
	above.look_at_from_position(Vector3(0.0, 60.0, 130.0), Vector3(10.0, 0.0, -10.0))
	forest.look_at_from_position(_road.sample_baked(85.0) + Vector3.UP * 2.0, _road.sample_baked(94.0) + Vector3.UP * 2.0)
	var cameras: Array[Camera3D] = [above, forest, near]

	for look: Environment in [EVENING, STORM_NIGHT, FOGGY_FOREST, CLEAR_DAY]:
		_from = _now.duplicate()
		_look = look
		_world.transition_to(look, TRANSITIONS[0])
		for weight: float in [0.5, 1.0]:
			_move_companions(weight)
			await _show_from(cameras)
		_world.environment = look # Without the look before it, some shaders are others.
		await _show_from(cameras)

	above.queue_free()
	forest.queue_free()
	_world.set_block_signals(false)
	_show_at_once(CLEAR_DAY)
	set_process(true)
	_is_starting_tour = false
	_hud.fade(0.0)


func _show_from(cameras: Array[Camera3D]) -> void:
	for camera: Camera3D in cameras:
		camera.make_current()
		await get_tree().process_frame


func _process(delta: float) -> void:
	# During a change `environment` is the look that comes. A new one means: a change has started,
	# from this script or from the area.
	if _world.environment != _look:
		_follow_change()
	if _is_changing:
		_elapsed = minf(_elapsed + delta, _transition.duration)
		var weight: float = Tween.interpolate_value(0.0, 1.0, _elapsed, _transition.duration, _transition.curve, _transition.ease)
		_move_companions(weight)
		_hud.show_progress(_elapsed, _transition.duration)

	if _is_touring:
		_run_tour(delta)
	elif not _is_starting_tour:
		_idle += delta
		if _idle > IDLE_SECONDS:
			_start_tour()


func _input(event: InputEvent) -> void:
	var is_key := event is InputEventKey or event is InputEventMouseButton
	if not is_key and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		return
	_idle = 0.0
	if not is_key or not event.is_pressed() or event.is_echo() or _is_starting_tour:
		return
	if _is_touring:
		_end_tour()
		return
	if event is InputEventKey:
		match (event as InputEventKey).physical_keycode:
			KEY_1, KEY_2, KEY_3:
				_choose((event as InputEventKey).physical_keycode - KEY_1)
			KEY_SPACE:
				_change_to(LOOKS[(LOOKS.find(_look) + 1) % LOOKS.size()], "Key Space: WorldEnvironment.transition_to()")
			KEY_T:
				_start_tour()


## The chosen seconds count for the key Space and for the forest.
func _choose(index: int) -> void:
	_choice = index
	_forest.enter_transition = TRANSITIONS[index]
	_forest.exit_transition = TRANSITIONS[index]
	_hud.show_choice(index)


func _change_to(look: Environment, cause: String) -> void:
	_cause = cause
	_world.transition_to(look, TRANSITIONS[_choice])


func _follow_change() -> void:
	if _cause.is_empty():
		_cause = "Forest area: On Enter" if _world.environment == _forest.enter_environment else "Forest area: On Exit"
	_hud.show_change(_look.get_meta("title"), _world.environment.get_meta("title"), _cause)
	_look = _world.environment
	_transition = TRANSITIONS[_choice]
	_from = _now.duplicate()
	_elapsed = 0.0
	_is_changing = true
	_cause = ""


func _on_transition_finished(environment: Environment) -> void:
	if not _is_changing or environment != _look:
		return
	_is_changing = false
	_move_companions(1.0)
	_hud.show_progress(_transition.duration, _transition.duration)


## A cut: setting the environment by hand ends a running change.
func _show_at_once(look: Environment) -> void:
	_is_changing = false
	_look = look
	_world.environment = look
	for key: StringName in COMPANIONS:
		_now[key] = look.get_meta(key)
	_from = _now.duplicate()
	_move_companions(1.0)
	_hud.show_look(look.get_meta("title"))


func _move_companions(weight: float) -> void:
	for key: StringName in COMPANIONS:
		_now[key] = lerp(_from[key], _look.get_meta(key), weight)
	# x: height over the horizon, y: angle to the left of north, where the road leads.
	var degrees: Vector2 = _now.sun_degrees
	$Sun.rotation_degrees = Vector3(-degrees.x, degrees.y + 180.0, 0.0)
	$Sun.light_color = _now.sun_color
	$Sun.light_energy = _now.sun_energy * smoothstep(-2.0, 5.0, degrees.x)
	$Moon.light_energy = _now.moon_energy
	$Moon.visible = _now.moon_energy > 0.001
	$Land.set_weather(_now.lamps, _now.rain, _now.wind)
	_walker.set_weather(_now.lamps, _now.rain)


func _start_tour() -> void:
	_is_starting_tour = true
	if _walker.global_position.distance_to(START) > 2.0 or _look != CLEAR_DAY or _is_changing:
		await _hud.fade(1.0)
		_walker.put_at(START)
		# The area hears of it two physics frames later: On Exit names the clear day too, so nothing starts.
		_show_at_once(CLEAR_DAY)
		_hud.fade(0.0)
	_is_starting_tour = false
	_is_touring = true
	_tour_time = 0.0
	_tour_step = 0
	_choose(0)
	_hud.show_tour(true)


func _run_tour(delta: float) -> void:
	_tour_time += delta
	var here: Vector3 = _walker.global_position
	here.y = 0.0
	var along := _road.get_closest_offset(here)
	var ahead := _road.sample_baked(along + 3.0) - here
	var view := _road.sample_baked(along + 9.0) - here
	# A glance to the left: at the setting sun, and over the lake at the end.
	var glance := 20.0 * exp(-pow((along - 21.0) / 9.0, 2.0)) + 26.0 * smoothstep(108.0, 124.0, along)
	_walker.lead(ahead.normalized() * TOUR_SPEED, atan2(-view.x, -view.z) + deg_to_rad(glance))

	match _tour_step:
		0 when _tour_time > 3.0:
			_change_to(EVENING, "Tour: WorldEnvironment.transition_to(), 5 seconds")
			_tour_step = 1
		1 when _tour_time > 12.0:
			_choose(1)
			_change_to(STORM_NIGHT, "Tour: WorldEnvironment.transition_to(), 10 seconds")
			_tour_step = 2
		2 when _tour_time > 23.0:
			_choose(2) # The forest does the rest, when the walker comes in.
			_tour_step = 3
		3 when _look == FOGGY_FOREST and not _is_changing:
			_choose(0) # For the way out.
			_tour_step = 4
	if along > TOUR_LENGTH:
		print("Tour ended after %.1f s" % _tour_time)
		_end_tour()


func _end_tour() -> void:
	_is_touring = false
	_idle = 0.0
	_walker.lead(Vector3.ZERO, 0.0)
	_hud.show_tour(false)
