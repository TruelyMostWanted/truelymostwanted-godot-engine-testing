extends SceneTree
# #786: the running game of the MOCKUP: the wall stands, a bomb makes a hole, the level starts again and the wall is back.
# Runs with --script, without the editor. Never run yet.

const Level := preload("level.gd")
const DIR := "res://pt786game/"
const BOMB: Array[Vector2i] = [Vector2i(7, 2), Vector2i(7, 3)]
const SHARING: Array[String] = ["WallShadow", "Walls", "Minimap"]

var out := "user://"

func check(what: String, ok: bool, detail: Variant = "") -> void:
	print("PT %s %s %s" % ["PASS" if ok else "FAIL", what, detail])

func shot(picture: String) -> void:
	for i in 5:
		await process_frame
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/pt_786_game_%s.png" % [out, picture])

func start_level() -> Node:
	var level: Node = load(DIR + "level.tscn").instantiate()
	root.add_child(level)
	return level

# Walls on the two cells of the bomb, in all three layers together.
func standing(level: Node) -> int:
	var count := 0
	for layer_name in SHARING:
		for cell in BOMB:
			if (level.get_node(layer_name) as TileMapLayer).get_cell_source_id(cell) == 0:
				count += 1
	return count

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("out="):
			out = a.trim_prefix("out=")
	run.call_deferred()

func run() -> void:
	root.size = Vector2i(512, 352)
	Level.save(DIR, true)
	var level := start_level()
	check("786 game: the wall stands in all three layers", standing(level) == 6, standing(level))
	await shot("1_start")
	for cell in BOMB:
		(level.get_node("Walls") as TileMapLayer).erase_cell(cell)
	check("786 game: the hole is in all three layers", standing(level) == 0, standing(level))
	await shot("2_bomb")

	level.queue_free()
	await process_frame
	level = start_level()
	check("786 game: after a restart the wall is back", standing(level) == 6, standing(level))
	await shot("3_restart")
	level.queue_free()
	await process_frame
	for file in DirAccess.get_files_at(DIR):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(DIR + file))
	DirAccess.remove_absolute(ProjectSettings.globalize_path(DIR))
	print("PT scenario end")
	quit()
