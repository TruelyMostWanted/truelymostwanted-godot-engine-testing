extends Area2D

const WIPE: PackedScene = preload("res://tween-transitions/ui/wipe.tscn")


func leave_house() -> TransitionScreenTweener:
	var tween := get_tree().create_tween()
	tween.tween_property($Wing, "skew", deg_to_rad(152.0), 0.4)
	var screen: PackedScene = null if AccessibilitySettingsServer.is_reducing_motion() else WIPE
	var step := tween.tween_transition_screen("res://tween-transitions/scenes/garden_gd.tscn", screen)
	tween.tween_callback(func() -> void:
		PlaceName.show_name("Garden" if step.get_error() == OK else "The door is stuck."))
	return step
