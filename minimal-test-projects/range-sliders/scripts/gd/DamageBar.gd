# damage_bar.gd
# 10. Build your own control
class_name DamageBar
extends Interval

func _draw() -> void:
	var start := ratio_from_value(lower_value) * size.x
	var end := ratio_from_value(upper_value) * size.x
	draw_rect(Rect2(Vector2.ZERO, size), Color.DIM_GRAY)
	draw_rect(Rect2(start, 0, end - start, size.y), Color.ORANGE)
