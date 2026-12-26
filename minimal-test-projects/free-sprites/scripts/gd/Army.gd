extends SpriteLayer
## The army of the wiki guide. Same as scripts/cs/Army.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Sprites

var soldiers := PackedInt32Array()
var positions := PackedVector2Array()


# 6. Let an army walk
func _ready() -> void:
	for i in 500:
		positions.append(Vector2((i % 25) * 20, (i / 25) * 24))
	soldiers = placed_sprites.add_sprites(positions, sprite_set.find_entry("soldier"))
	for soldier in soldiers:
		placed_sprites.set_sprite_animation(soldier, &"walk", -randf())


func poison(index: int) -> void:
	set_sprite_animation_speed(soldiers[index], 0.5)


func _process(delta: float) -> void:
	for i in positions.size():
		positions[i].x += 40.0 * delta * placed_sprites.get_sprite_animation_speed(soldiers[i])
	placed_sprites.set_sprite_positions(soldiers, positions)


# 7. Click on a soldier
func _enter_tree() -> void:
	animation_finished.connect(_on_animation_finished)


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed:
		var soldier := get_sprite_at(get_local_mouse_position())
		if soldier != -1:
			placed_sprites.set_sprite_modulate(soldier, Color.ORANGE)
			play_sprite(soldier, &"attack")


func _on_animation_finished(soldier: int) -> void:
	placed_sprites.set_sprite_modulate(soldier, Color.WHITE)
	play_sprite(soldier, &"walk")


# 9. Save the army
func save_army() -> Dictionary:
	return {"sprites": placed_sprites.sprite_data, "time": animation_time}


func load_army(data: Dictionary) -> void:
	placed_sprites.sprite_data = data["sprites"]
	animation_time = data["time"]
	soldiers = placed_sprites.get_sprite_ids()
	positions.clear()
	for soldier in soldiers:
		positions.append(placed_sprites.get_sprite_position(soldier))
