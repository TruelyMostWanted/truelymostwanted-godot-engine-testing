extends FeatureTest
## Test of Skill Trees Quests And Recipes: one check per requirement of #960, with the scripts of the wiki guide. Same tests as scripts/cs/Test.cs.

const EDITED_PATH := "user://skills_edited.json"


## Writes down the errors, so that a test can expect exactly the ones it causes.
class ErrorLog extends Logger:
	var _lines: Array[String] = []

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_lines.append(code if rationale.is_empty() else rationale)

	## The errors since the last call.
	func take() -> Array[String]:
		var taken := _lines
		_lines = []
		return taken


var _errors := ErrorLog.new()


func _run_tests() -> void:
	OS.add_logger(_errors)
	_test_missing()
	_test_open()
	_test_quest_list()
	_test_recipe()
	_test_circle()
	_test_wrong_id()
	_test_fields()
	_test_files()
	expect_equal(_errors.take(), [], "no other error in the console")
	OS.remove_logger(_errors)


func _test_missing() -> void:
	var skills := load_needs("res://resources/skills.json")
	expect_equal(Needs.get_missing(skills, "fortress"), ["strike", "charge", "block", "fortress"], "REQ-2: everything for Fortress, in an order that works")
	expect_equal(Needs.get_missing(skills, "fortress", ["strike"]), ["charge", "block", "fortress"], "REQ-2: without the learned Strike")
	expect_equal(Needs.get_missing(skills, "strike", ["strike"]), [], "REQ-2: nothing is missing for a learned skill")


func _test_open() -> void:
	var skills := load_needs("res://resources/skills.json")
	expect_equal(Needs.get_open(skills, []), ["strike", "block"], "REQ-3: a new player can learn Strike and Block")
	expect_equal(Needs.get_open(skills, ["strike"]), ["block", "charge"], "REQ-3: Strike opens Charge")
	expect_equal(Needs.get_open(skills, ["strike", "block", "charge", "fortress"]), [], "REQ-3: nothing is left to learn")


func _test_quest_list() -> void:
	var quests := load_needs("res://resources/quests.json")
	expect_equal(Needs.get_open(quests, ["find_sword"]), ["win_tournament"], "REQ-4: one of two quests does not open the coronation")
	expect_equal(Needs.get_open(quests, ["find_sword", "win_tournament"]), ["coronation"], "REQ-4: both quests open the coronation")


func _test_recipe() -> void:
	var list: Array[Recipe] = []
	JSONDeserializer.deserialize_from_file_into("res://resources/recipes.json", list)
	var recipes := {}
	for recipe in list:
		recipes[recipe.id] = recipe.materials
	expect_equal(Needs.find_mistake(recipes), "", "REQ-6: the recipes have no mistake")
	expect_equal(Recipe.get_amounts(recipes, "sword"), { "sword": 1, "iron": 2, "wood": 1, "ore": 6 }, "REQ-6: one sword, down to the ore")
	expect_equal(Recipe.get_amounts(recipes, "sword", 2), { "sword": 2, "iron": 4, "wood": 2, "ore": 12 }, "REQ-6: two swords take twice as much")
	expect_equal(Needs.get_missing(recipes, "sword"), ["ore", "iron", "wood", "sword"], "REQ-6: the order of the work")


func _test_circle() -> void:
	expect_equal(load_needs("res://resources/skills_circle.json"), {}, "REQ-9: a file with a circle counts as empty")
	expect_equal(_errors.take(), ["res://resources/skills_circle.json: Circle: strike -> charge -> strike"], "REQ-9: one error names every entry of the circle")
	expect_equal(Needs.find_mistake({ "a": ["b"], "b": ["c"], "c": ["b"] }), "Circle: b -> c -> b", "REQ-9: an entry in front of the circle is not named")
	var goal_first := {}
	for i in range(999, 0, -1):
		goal_first[str(i)] = [str(i - 1)]
	goal_first["0"] = []
	expect_equal(Needs.find_mistake(goal_first), "999 is more than 300 steps deep.", "REQ-9: 1,000 needs in a row, the goal first")
	var goal_last := { "0": [] }
	for i in range(1, 1000):
		goal_last[str(i)] = [str(i - 1)]
	expect_equal(Needs.find_mistake(goal_last), "300 is more than 300 steps deep.", "REQ-9: 1,000 needs in a row, the goal last")
	for i in range(300, 1000):
		goal_last.erase(str(i))
	expect_equal(Needs.find_mistake(goal_last), "", "REQ-9: 300 needs in a row are allowed")
	expect_equal(Needs.get_missing(goal_last, "299").size(), 300, "REQ-9: and get_missing() finds all of them")


func _test_wrong_id() -> void:
	expect_equal(load_needs("res://resources/skills_wrong_id.json"), {}, "REQ-10: a file with a wrong id counts as empty")
	expect_equal(_errors.take(), ["res://resources/skills_wrong_id.json: fortress needs chrage, which does not exist."], "REQ-10: one error names the id and who needs it")


func _test_fields() -> void:
	expect_equal(_get_fields(Unlockable), { "id": "String", "title": "String", "needs": "PackedStringArray" }, "REQ-11: an Unlockable needs others by id")
	expect_equal(_get_fields(Recipe), { "id": "String", "materials": "Dictionary" }, "REQ-11: a Recipe names its materials by id")
	expect_equal(Recipe.new().materials.get_typed_key_builtin(), TYPE_STRING, "REQ-11: the materials are ids")


func _test_files() -> void:
	var text := FileAccess.get_file_as_string("res://resources/skills.json")
	var edited := text.replace("[\"strike\"]", "[\"strike\", \"block\"]")
	var file := FileAccess.open(EDITED_PATH, FileAccess.WRITE)
	file.store_string(edited)
	file.close()
	expect_equal(load_needs(EDITED_PATH)["charge"], PackedStringArray(["strike", "block"]), "REQ-12: a changed file changes the skill tree, without code")
	DirAccess.remove_absolute(EDITED_PATH)


func _get_fields(script: GDScript) -> Dictionary:
	var fields := {}
	for property in script.get_script_property_list():
		if property.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
			fields[property.name] = type_string(property.type)
	return fields


# From the guide, "The shared script".
func load_needs(path: String) -> Dictionary:
	var entries: Array[Unlockable] = []
	JSONDeserializer.deserialize_from_file_into(path, entries)
	var needs := {}
	for entry in entries:
		needs[entry.id] = entry.needs
	var mistake := Needs.find_mistake(needs)
	if mistake:
		push_error(path, ": ", mistake)
		return {}
	return needs
