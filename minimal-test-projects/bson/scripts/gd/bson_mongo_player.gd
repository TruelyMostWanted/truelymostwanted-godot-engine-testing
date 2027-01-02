class_name BsonMongoPlayer
extends RefCounted
## A record of MongoDB. Each variable is called exactly as the field in the file, so that saving keeps the names.
## Same as scripts/cs/BsonMongoPlayer.cs.

@export var _id: Dictionary # ObjectId
@export var playerName: String
@export var gold: int
@export var xp: int
@export var speed: float
@export var price: Dictionary # decimal128
@export var changed: Dictionary # timestamp
@export var lastVisit: DateTime
@export var picture: PackedByteArray
