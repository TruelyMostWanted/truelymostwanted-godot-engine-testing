extends Area2D

@export var player: Node2D
@export var upstairs: Marker2D
@export var camera: Camera2D


func climb() -> void:
	var tween := create_tween()
	tween.tween_transition_screen().set_covered_callback(move_player)


func move_player() -> void:
	player.global_position = upstairs.global_position
	player.reset_physics_interpolation()
	camera.reset_smoothing()
