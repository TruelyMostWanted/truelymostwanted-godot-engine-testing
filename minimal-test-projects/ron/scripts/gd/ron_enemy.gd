class_name RonEnemy
extends RefCounted
## The struct Enemy of the Rust program. It has no variable for the field `id`: the file keeps it all the same.

enum State { UP, MOVE_LEFT }
enum Element { FIRE, ICE }

@export var name: String
@export var hp: int
@export var speed: float
@export var state: State # Up
@export var attack: Variant # Fire(5) or Ice(...): without a type a variable takes every form.
@export var armor: int # Some(3)
@export var pet: Variant # Some("Wolf") or None
@export var rank: Variant # 'A'
@export var position: Vector2i # (4, 2)
@export var weak_to: Array[Element] # [Ice, Fire]
@export var loot: Dictionary[int, String] # {10: "Coin"}
