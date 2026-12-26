# 9. Make your own pad
class_name LightPad
extends Pad

@export var light: PointLight2D

func _pressed() -> void:
	light.energy = get_press_velocity()
