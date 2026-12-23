extends Control
## Minimal example of Paint On Textures: a menu to paint a shield and a coloring book, the snippets of the wiki guide in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Paint-On-Textures

var shield: Sprite2D
var brush := PaintBrush.new()
var undo_redo := UndoRedo.new()

@onready var editor: PaintEditor = %Editor
@onready var canvas: PaintCanvas = %Canvas


func _ready() -> void:
	# 1. Paint a texture in the editor: no code

	# 8. Work with layers
	var picture := PaintPicture.create(Vector2i(512, 512), Color.STEEL_BLUE)
	picture.get_layer(0).resource_name = "Shield"
	var scratches := picture.add_layer()
	scratches.resource_name = "Scratches"
	scratches.opacity = 0.75
	print("Layers: ", picture.get_layer_count())

	# 2. Show it anywhere
	var shield_texture := DrawableTexture2D.new()
	shield_texture.picture = picture
	$Shield.texture = shield_texture
	print("Size of the texture: ", shield_texture.get_size())

	# 3. Let the player paint
	%Menu.get_node("Box/Buttons/Cancel").pressed.connect(_on_cancel_pressed)
	%Menu.get_node("Box/Buttons/Save").pressed.connect(_on_save_pressed)
	open($Shield)
	print("The player paints on a copy: ", editor.picture != picture)
	_on_save_pressed()
	print("Saved: ", FileAccess.file_exists("user://shield.res"))

	# 4. Build your own layout
	var dragon: Texture2D = load("res://paint-on-textures/resources/dragon.png")
	canvas.picture = PaintPicture.create_from_image(dragon.get_image())
	canvas.tool = PaintCanvas.TOOL_FILL
	canvas.fill_tolerance = 0.2
	$ColoringBook/Side/Red.pressed.connect(_on_red_pressed)
	_on_red_pressed()

	# 5. Add undo to your own layout
	canvas.step_finished.connect(_on_canvas_step_finished)
	%Layers.step_finished.connect(_on_canvas_step_finished)
	$ColoringBook/Side/Undo.pressed.connect(_on_undo_pressed)
	await get_tree().process_frame  # The containers place the canvas.
	await get_tree().process_frame
	_click(canvas.get_global_rect().get_center())  # As the player, on the belly of the dragon.
	print("Step: ", undo_redo.get_current_action_name())
	print("Belly: ", canvas.picture.get_image().get_pixel(128, 150))
	_on_undo_pressed()
	print("Belly after undo: ", canvas.picture.get_image().get_pixel(128, 150))

	# 6. Paint by script
	brush.size = 6
	brush.hardness = 0.5
	scratch(Vector2(100, 100), Vector2(300, 200))
	print("Scratch: ", ($Shield.texture as DrawableTexture2D).picture.get_layer(1).image.get_pixel(200, 150).a > 0.5)

	# 7. Use your own brush shape
	var grass := PaintBrush.new()
	grass.tip = load("res://paint-on-textures/resources/grass.png")
	grass.size = 48
	grass.spacing = 0.8
	editor.get_paint_canvas().brush = grass
	print("Own brush shape: ", editor.get_paint_canvas().brush.tip.get_size())

	# 9. Save and load the drawing
	ResourceSaver.save(editor.picture, "user://shield.res")
	editor.picture.get_image().save_png("user://shield.png")
	if ResourceLoader.exists("user://shield.res"):
		var texture := DrawableTexture2D.new()
		texture.picture = load("user://shield.res")
		$Shield.texture = texture
	print("Loaded layers: ", ($Shield.texture as DrawableTexture2D).picture.get_layer_count())

	# 10. Make it fit for touch
	%Toolbar.add_theme_constant_override("button_size", 44)
	%Layers.add_theme_constant_override("button_size", 44)
	%Layers.add_theme_constant_override("row_height", 48)

	DirAccess.remove_absolute("user://shield.res")
	DirAccess.remove_absolute("user://shield.png")
	get_tree().quit()


# 3. Let the player paint
func open(selected: Sprite2D) -> void:
	shield = selected
	var texture: DrawableTexture2D = shield.texture
	editor.picture = texture.picture.duplicate(true)
	%Menu.show()
	editor.get_paint_canvas().grab_focus()


func _on_cancel_pressed() -> void:
	%Menu.hide()


func _on_save_pressed() -> void:
	var texture := DrawableTexture2D.new()
	texture.picture = editor.picture
	shield.texture = texture
	ResourceSaver.save(editor.picture, "user://shield.res")
	%Menu.hide()


# 4. Build your own layout
func _on_red_pressed() -> void:
	canvas.color = Color.RED


# 5. Add undo to your own layout
func _on_canvas_step_finished(step: PaintStep) -> void:
	undo_redo.create_action(step.get_action_name())
	undo_redo.add_do_method(step.apply)
	undo_redo.add_undo_method(step.revert)
	undo_redo.commit_action(false)


func _on_undo_pressed() -> void:
	undo_redo.undo()


func _exit_tree() -> void:
	undo_redo.free()


# 6. Paint by script
func scratch(from: Vector2, to: Vector2) -> void:
	var picture: PaintPicture = ($Shield.texture as DrawableTexture2D).picture
	var layer := picture.get_layer(picture.get_layer_count() - 1)
	layer.draw_stroke([from, to], Color(0.1, 0.1, 0.1, 0.8), brush)


func _click(at: Vector2) -> void:
	for pressed: bool in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = pressed
		event.position = at
		event.global_position = at
		get_viewport().push_input(event, true)
