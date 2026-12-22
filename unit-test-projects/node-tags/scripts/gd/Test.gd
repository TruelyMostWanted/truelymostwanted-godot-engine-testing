extends FeatureTest
## Full API test of Node Tags. Same tests as scripts/cs/Test.cs.
## The tag names are in project.godot: enemy (1), flying (2), burning (4), boss (8).
## _test_wrong_names() prints four expected errors.

const OLD_SCENE: String = """[gd_scene format=3]

[node name="Old" type="Node"]

[node name="Child" type="Node" parent="."]
"""

## Set to 6 in test_gd.tscn.
@export_flags_node_tags var targets: int

## Only GDScript has the annotation, so Test.cs has no such list.
@export_flags_node_tags var target_list: Array[int]


## Collects the messages of the errors and warnings, from any thread.
class ErrorCatcher:
	extends Logger
	var messages: PackedStringArray = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, _code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		messages.append(rationale)
		_mutex.unlock()


## A script with its own names must still load (REQ-12).
class OwnTags:
	extends CharacterBody2D
	var tags: Array[String] = []

	func has_tag(tag: String) -> bool:
		return tags.has(tag)

	func add_tag(tag: String) -> void:
		tags.append(tag)


func _run_tests() -> void:
	_test_one_tag()
	_test_masks_and_names()
	_test_lists()
	_test_inspector_field()
	_test_save_and_load()
	_test_old_scene()
	_test_own_names()
	_test_wrong_names()


func _test_one_tag() -> void:
	var node := Node.new()
	expect_equal(node.node_tags, 0, "a new node has no tags")
	node.set_node_tag("enemy", true)
	node.set_node_tag("flying", true)
	expect_equal(node.node_tags, 3, "set_node_tag adds a tag and keeps the others")
	expect(node.has_node_tag("flying") and not node.has_node_tag("boss"), "has_node_tag")
	node.set_node_tag("flying", true)
	node.set_node_tag("boss", false)
	expect_equal(node.node_tags, 3, "adding twice or removing a missing tag does nothing")
	node.set_node_tag("flying", false)
	expect_equal(node.node_tags, 1, "set_node_tag removes only this tag")
	var child := Node.new()
	node.add_child(child)
	expect_equal(child.node_tags, 0, "a child has no tags of its parent")
	node.free()


func _test_masks_and_names() -> void:
	expect_equal(Node.get_node_tag_mask(["flying", "burning"]), 6, "get_node_tag_mask")
	expect_equal(Node.get_node_tag_mask([]), 0, "get_node_tag_mask of no names")
	expect_equal(Node.get_node_tag_names(3), PackedStringArray(["enemy", "flying"]), "get_node_tag_names")
	expect_equal(Node.get_node_tag_names(0), PackedStringArray(), "get_node_tag_names of 0")

	var node := Node.new()
	node.node_tags = 3
	expect(node.has_any_node_tag(6), "has_any_node_tag: one of the tags is enough")
	expect(not node.has_all_node_tags(6), "has_all_node_tags: every tag is needed")
	expect(node.has_all_node_tags(2), "has_all_node_tags: more tags are allowed")
	expect(not node.has_any_node_tag(0) and not node.has_all_node_tags(0), "no tag chosen matches nothing")

	# A save game stores names.
	var json := JSON.stringify({"tags": Node.get_node_tag_names(5)})
	var data: Dictionary = JSON.parse_string(json)
	node.node_tags = 0
	for tag: String in data["tags"]:
		node.set_node_tag(tag, true)
	expect_equal(node.node_tags, 5, "tags come back from a save game")
	node.free()


func _test_lists() -> void:
	var first := _add_node(self, "First", 0)
	var inner := _add_node(first, "Inner", 0)
	var second := _add_node(self, "Second", 0)
	var outside := Node.new()
	outside.node_tags = 6
	# Tagged from bottom to top: the list still goes from top to bottom.
	second.node_tags = 6
	inner.node_tags = 4
	first.node_tags = 2

	expect_equal(_names(get_tree().get_nodes_with_any_tag(6)), "First,Inner,Second", "get_nodes_with_any_tag, without nodes outside the tree")
	expect_equal(_names(get_tree().get_nodes_with_all_tags(6)), "Second", "get_nodes_with_all_tags")
	expect(get_tree().get_nodes_with_any_tag(0).is_empty() and get_tree().get_nodes_with_all_tags(0).is_empty(), "no tag chosen lists nothing")
	expect(get_tree().get_nodes_with_any_tag(8).is_empty(), "no node has the tag")

	inner.set_node_tag("burning", false)
	inner.set_node_tag("boss", true)
	expect(inner.has_node_tag("boss"), "the next check knows the change")
	expect_equal(_names(get_tree().get_nodes_with_any_tag(8)), "Inner", "the next list knows the change")
	remove_child(second)
	expect_equal(_names(get_tree().get_nodes_with_any_tag(6)), "First", "a removed node is missing")
	add_child(second)
	expect_equal(_names(get_tree().get_nodes_with_any_tag(14)), "First,Inner,Second", "an added node is listed at the end")
	move_child(second, first.get_index())
	expect_equal(_names(get_tree().get_nodes_with_any_tag(14)), "Second,First,Inner", "a moved node is listed at its new place")

	# From the bottom: freeing First would free Inner too.
	var listed: Array[Node] = get_tree().get_nodes_with_any_tag(14)
	listed.reverse()
	for node: Node in listed:
		node.set_node_tag("flying", false)
		node.free()
	expect(get_tree().get_nodes_with_any_tag(14).is_empty(), "tags change and nodes are freed while walking the list")
	outside.free()


func _test_inspector_field() -> void:
	expect_equal(targets, 6, "the field of my script comes from the scene")
	var hint: int = -1
	var list_hint: String = ""
	for property: Dictionary in get_property_list():
		if property.name == "targets":
			hint = property.hint
		elif property.name == "target_list":
			list_hint = property.hint_string
	expect_equal(hint, PROPERTY_HINT_LAYERS_NODE_TAGS, "the field of my script has the grid of the node tags")
	expect_equal(list_hint, "%d/%d:" % [TYPE_INT, PROPERTY_HINT_LAYERS_NODE_TAGS], "each field of a list has the grid of the node tags")
	target_list = [1 << 39]
	expect_equal(target_list[0], 1 << 39, "a list of int keeps tag 40")
	expect_equal(PackedInt32Array(target_list)[0], 0, "a PackedInt32Array loses tag 40, as the help says")


func _test_save_and_load() -> void:
	var root := Node.new()
	root.name = "Root"
	var bat := _add_node(root, "Bat", 3)
	var last := _add_node(root, "Last", 1 << 63)
	bat.owner = root
	last.owner = root
	var path: String = "user://node_tags_saved.tscn"
	var scene := PackedScene.new()
	expect_equal(scene.pack(root), OK, "pack the scene")
	expect_equal(ResourceSaver.save(scene, path), OK, "save the scene")
	var text: String = FileAccess.get_file_as_string(path)
	expect(text.contains("node_tags = 3\n"), "the scene stores the number")
	expect(text.contains("node_tags = -9223372036854775808"), "tag 64 is stored as a negative number")
	var loaded: Node = (ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene).instantiate()
	expect_equal(loaded.node_tags, 0, "a node without tags stays without")
	expect_equal(loaded.get_node("Bat").node_tags, 3, "tags come back")
	expect(loaded.get_node("Last").has_any_node_tag(1 << 63), "tag 64 comes back")
	loaded.free()
	root.free()
	DirAccess.remove_absolute(path)


func _test_old_scene() -> void:
	var path: String = "user://node_tags_old.tscn"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(OLD_SCENE)
	file.close()
	var scene := ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene
	var loaded: Node = scene.instantiate()
	expect(loaded.node_tags == 0 and loaded.get_node("Child").node_tags == 0, "an old scene loads without tags")
	var again := PackedScene.new()
	expect_equal(again.pack(loaded), OK, "pack the old scene")
	expect_equal(ResourceSaver.save(again, path), OK, "save the old scene again")
	expect(not FileAccess.get_file_as_string(path).contains("node_tags"), "the old scene gets no new line")
	loaded.free()
	DirAccess.remove_absolute(path)


func _test_own_names() -> void:
	var own := OwnTags.new()
	own.add_tag("elite")
	expect(own.has_tag("elite") and own.tags.size() == 1, "own tags, has_tag() and add_tag() still work")
	expect_equal(own.node_tags, 0, "own tags are not node tags")
	own.free()


func _test_wrong_names() -> void:
	var node := Node.new()
	node.node_tags = 1
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)

	expect(not node.has_node_tag("bos"), "has_node_tag of a wrong name is false")
	_expect_error(catcher, "bos")
	node.set_node_tag("burnin", true)
	_expect_error(catcher, "burnin")
	expect_equal(Node.get_node_tag_mask(["flyng", "burning"]), 0, "one wrong name turns the whole mask into 0")
	_expect_error(catcher, "flyng")
	expect(not node.has_node_tag(""), "has_node_tag of an empty name is false")
	_expect_error(catcher, "")
	expect_equal(node.node_tags, 1, "wrong names change nothing")

	node.has_any_node_tag(0)
	node.has_all_node_tags(0)
	get_tree().get_nodes_with_any_tag(0)
	get_tree().get_nodes_with_all_tags(0)
	expect(catcher.messages.is_empty(), "no tag chosen is no error")

	OS.remove_logger(catcher)
	node.free()


## Exactly one error since the last call, with the word in its message.
func _expect_error(catcher: ErrorCatcher, word: String) -> void:
	var message: String = "Node tag \"%s\" does not exist." % word
	expect(catcher.messages.size() == 1 and catcher.messages[0].begins_with(message), "one error that names \"%s\"" % word)
	catcher.messages.clear()


func _add_node(parent: Node, node_name: String, tags: int) -> Node:
	var node := Node.new()
	node.name = node_name
	node.node_tags = tags
	parent.add_child(node)
	return node


func _names(nodes: Array[Node]) -> String:
	return ",".join(nodes.map(func(node: Node) -> String: return node.name))
