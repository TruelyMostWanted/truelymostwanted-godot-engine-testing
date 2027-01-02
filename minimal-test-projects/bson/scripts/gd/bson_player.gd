class_name BsonPlayer
extends RefCounted
## The player of a game that saves its own data. Same as scripts/cs/BsonPlayer.cs.

@export var name: String
@export var hp: int
@export var gold: int # above 32 bits
@export var speed: float # 3.0
@export var born: DateTime # before 1970
@export var last_visit: DateTime
@export var banned_until: DateTime # empty
@export var picture: PackedByteArray
