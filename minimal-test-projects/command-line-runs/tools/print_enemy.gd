# tools/print_enemy.gd
extends SceneTree

func _init() -> void:
	var enemy: Enemy = Enemy.new()
	print("Health: ", enemy.health)
	quit()
