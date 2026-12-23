extends CharacterBody2D
## Walks with the arrow keys or the gamepad. The direction comes from input events only, so the transition screen
## can lock it.

const SPEED := 260.0
const UPSTAIRS_X := 1400.0

@export var camera: Camera2D
@export var top := 230.0

var _direction := Vector2.ZERO


func stop() -> void:
	_direction = Vector2.ZERO


func _ready() -> void:
	set_notify_local_transform(camera != null)


func _notification(what: int) -> void:
	# The camera shows the room of the player. It moves at once, so reset_smoothing() of the stairs counts.
	if what == NOTIFICATION_LOCAL_TRANSFORM_CHANGED:
		camera.position.x = _room_left() + 576.0


func _unhandled_input(event: InputEvent) -> void:
	for action in [&"ui_left", &"ui_right", &"ui_up", &"ui_down"]:
		if event.is_action(action):
			_direction = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")


func _physics_process(_delta: float) -> void:
	velocity = _direction * SPEED
	move_and_slide()
	var left := _room_left()
	position = position.clamp(Vector2(left + 30, top), Vector2(left + 1122, 630))


func _room_left() -> float:
	return UPSTAIRS_X if position.x > 1300.0 else 0.0
