@tool
extends "res://addons/playtest/section.gd"
# #2729: after a restart of the editor the section is folded and shows names, as pt_2729 left it.

func pt_2729_restart() -> void:
	var level := await open_scene(LEVEL)
	await select(level.get_node("Ground"))
	check("REQ-6: still folded after a restart", section().folded)
	section().expand()
	await wait(0.7)
	check("REQ-6: still names after a restart", button_named("Show tiles as names").button_pressed)
	check("REQ-6: the first tile is a name", list().get_root().get_child(0).get_child(0).get_text(0) == "(0, 0)")
	await shot("1_names")
