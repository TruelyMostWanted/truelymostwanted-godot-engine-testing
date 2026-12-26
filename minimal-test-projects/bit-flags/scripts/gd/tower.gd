class_name Tower
extends Node2D
## Step 3 of the guide: the tower keeps the number and checks an enemy.

@export_flags("Walkers", "Flyers", "Swimmers", "Bosses") var targets := 5


func can_attack(kind: int) -> bool:
	return targets & (1 << (kind - 1)) != 0
