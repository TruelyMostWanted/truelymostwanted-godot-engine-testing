extends CharacterBody3D
## The traveller, seen from behind. The keys lead him, or the tour does with lead().

const WALK_SPEED := 3.4
const RUN_SPEED := 7.0

var _is_led := false
var _led_velocity := Vector3.ZERO
var _led_view := 0.0
var _yaw := 0.0
var _pitch := -0.13
var _step := 0.0

@onready var _body: Node3D = $Body
@onready var _rig: Node3D = $Rig


func _ready() -> void:
	$Rig/Arm.add_excluded_object(get_rid())
	put_at(global_position)


## Walks with this velocity and looks there, in radians. Zero gives him back to the keys.
func lead(led_velocity: Vector3, view: float) -> void:
	_is_led = led_velocity != Vector3.ZERO
	_led_velocity = led_velocity
	_led_view = view


func put_at(place: Vector3) -> void:
	global_position = place
	velocity = Vector3.ZERO
	_yaw = 0.0
	_pitch = -0.13
	_body.rotation.y = 0.0
	_rig.global_position = place + Vector3.UP * 1.9
	_rig.rotation.y = 0.0


func set_weather(lamps: float, rain: float) -> void:
	$Body/Lantern/Light.light_energy = lamps * 1.5
	$Rain.emitting = rain > 0.05
	$Rain.amount_ratio = maxf(rain, 0.05)


func _physics_process(delta: float) -> void:
	var wish := _led_velocity if _is_led else _get_wish_of_keys()
	if _is_led:
		_yaw = lerp_angle(_yaw, _led_view, 1.0 - exp(-1.6 * delta))
		_pitch = lerpf(_pitch, -0.13, 1.0 - exp(-2.0 * delta))
	velocity.x = move_toward(velocity.x, wish.x, 18.0 * delta)
	velocity.z = move_toward(velocity.z, wish.z, 18.0 * delta)
	velocity.y = -1.0 if is_on_floor() else velocity.y - 9.8 * delta
	move_and_slide()

	var speed := Vector2(velocity.x, velocity.z).length()
	if speed > 0.3:
		_body.rotation.y = lerp_angle(_body.rotation.y, atan2(-velocity.x, -velocity.z), 1.0 - exp(-7.0 * delta))
	_swing_legs(speed, delta)
	_rig.global_position = _rig.global_position.lerp(global_position + Vector3.UP * 1.9, 1.0 - exp(-10.0 * delta))
	_rig.rotation.y = _yaw
	$Rig/Arm.rotation.x = _pitch


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.is_pressed():
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif event.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED and not _is_led:
		_yaw -= (event as InputEventMouseMotion).relative.x * 0.003
		_pitch = clampf(_pitch - (event as InputEventMouseMotion).relative.y * 0.003, -1.0, 0.35)


func _get_wish_of_keys() -> Vector3:
	var side := float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A))
	var back := float(Input.is_physical_key_pressed(KEY_S)) - float(Input.is_physical_key_pressed(KEY_W))
	var speed := RUN_SPEED if Input.is_physical_key_pressed(KEY_SHIFT) else WALK_SPEED
	return Vector3(side, 0.0, back).normalized().rotated(Vector3.UP, _yaw) * speed


func _swing_legs(speed: float, delta: float) -> void:
	_step += speed * delta * 2.6
	var swing := sin(_step) * minf(speed * 0.22, 0.75)
	$Body/LegLeft.rotation.x = swing
	$Body/LegRight.rotation.x = -swing
	$Body/ArmLeft.rotation.x = -swing * 0.8
	_body.position.y = absf(cos(_step)) * minf(speed * 0.012, 0.05)
