class_name PlaceName
extends CanvasLayer
## Shows the name of a place. The example adds it to the root, so it stays when the scene changes.

static var instance: PlaceName

var _label := Label.new()


static func show_name(place: String) -> void:
	instance._show(place)


func _init() -> void:
	name = "PlaceName"
	layer = 10
	_label.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	_label.offset_top = 24
	_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_label.add_theme_font_size_override(&"font_size", 36)
	add_child(_label)


func _enter_tree() -> void:
	instance = self


func _exit_tree() -> void:
	instance = null


func _show(place: String) -> void:
	print("Place: ", place)
	_label.text = place
	_label.show()
	var tween := create_tween()
	tween.tween_interval(2.0)
	tween.tween_callback(_label.hide)
	# Without a window there is nothing to play: the example ends here.
	if DisplayServer.get_name() == "headless":
		get_tree().create_timer(0.5).timeout.connect(get_tree().quit)
