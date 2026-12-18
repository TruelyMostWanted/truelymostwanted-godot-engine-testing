class_name ShopItem
extends Resource
## A user class whose objects hold the rows of a file: the #471 item fields. Same as scripts/cs/ShopItemCs.cs.

enum ItemType { WEAPON, ARMOR, POTION }
enum Rarity { COMMON, UNCOMMON, RARE, EPIC }

@export var id: int
@export var item_name: String
@export var description: String
@export var item_level: int = 1
@export var buy_price: int
@export var sell_price: int
@export var required_level: int
@export var item_type: ItemType
@export var rarity: Rarity
@export var max_stack_size: int = 1
@export var tradable: bool
@export var weight: float = 0.5
