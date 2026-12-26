extends Node
## PLAY-0, a playtest in the running game: of two slots, only the one whose icon is in memory shows it.

const SWORD := "user://icons/sword.png"
const SHIELD := "user://icons/shield.png"


func _ready() -> void:
	DirAccess.make_dir_recursive_absolute("user://icons")
	var saved := make_image(64, Color.BLUE).save_png(SWORD) == OK
	saved = make_image(64, Color.RED).save_png(SHIELD) == OK and saved
	var placeholder := ImageTexture.create_from_image(make_image(16, Color.WHITE))
	for slot in [$SwordSlot, $ShieldSlot]:
		slot.placeholder = placeholder
		slot.get_node("Icon").texture = placeholder
	var sword: Texture2D = load(SWORD) # Held until the end, so it stays in memory.
	await get_tree().process_frame

	var frame := Engine.get_process_frames()
	$SwordSlot.show_item(SWORD)
	$ShieldSlot.show_item(SHIELD)

	var sword_shown: bool = shows($SwordSlot/Icon, 64, Color.BLUE) and $SwordSlot/Icon.texture == sword
	var shield_waits: bool = shows($ShieldSlot/Icon, 16, Color.WHITE) and not ResourceLoader.has_cached(SHIELD)
	var same_frame := Engine.get_process_frames() == frame
	var passed: bool = saved and sword_shown and shield_waits and same_frame
	print("%s [PLAY-0] loaded_icon_shows_at_once (GDScript): sword shown %s, shield waits %s, same frame %s" % [
			"PASS" if passed else "FAIL", sword_shown, shield_waits, same_frame])
	get_tree().quit(0 if passed else 1)


func make_image(size: int, color: Color) -> Image:
	var image := Image.create_empty(size, size, false, Image.FORMAT_RGBA8)
	image.fill(color)
	return image


func shows(icon: TextureRect, size: int, color: Color) -> bool:
	return (icon.texture.get_size() == Vector2(size, size)
			and icon.texture.get_image().get_pixel(8, 8).is_equal_approx(color))
