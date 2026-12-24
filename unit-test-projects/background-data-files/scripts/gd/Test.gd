extends FeatureTest
## Loading data files in the background, in every format: records, progress, cancel, failure. Same tests as scripts/cs/Test.cs.
## The name of each check starts with its requirement of issue #866.

const DIR := "user://background_data_files"
const FORMATS: Array[String] = ["json", "csv", "yaml", "toml", "ini", "xml", "bin", "sqlite"]
## The formats that keep nested objects without a layout of their own.
const RULE_FORMATS: Array[String] = ["json", "csv", "yaml", "toml", "ini", "xml"]
const MAX_WAIT_MSEC := 60000
## A file whose third line (binary: third record) is broken. SQLite has no text that could break.
const BROKEN := {
	"json": "[\n{ \"id\": 1 },\n{ \"id\": }\n]",
	"csv": "id,name\n1,a\n2,\"b\n",
	"yaml": "- id: 1\n- id: 2\n- id: *missing\n",
	"toml": "[[items]]\nid = 1\nno equal sign\n",
	"ini": "[0]\nid=1\nno equal sign\n",
	"xml": "<a>\n<b>\n</a>",
}

var _count: int = 10000 if OS.has_feature("web") else 100000
var _db := SQLiteDatabase.new()
var _ended: Array[String] = []


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	expect_equal(_db.open(DIR + "/data.db"), OK, "the database opens")
	_write_files()
	await _test_load()
	await _test_cancel()
	await _test_failure()
	await _test_one_object()
	await _test_broken_line()
	await _test_hints()
	_test_ini_text()
	await _test_value_rules()
	await _test_resource_request()
	await _test_scene_change()
	await _test_freed_target()
	_db.close()
	for file: String in DirAccess.get_files_at(DIR):
		DirAccess.remove_absolute(DIR + "/" + file)
	DirAccess.remove_absolute(DIR)


func _make_item(id: int) -> Item:
	var item := Item.new()
	item.id = id
	item.name = "Item %d" % id
	item.price = id % 100
	return item


func _write_files() -> void:
	var items: Array[Item] = []
	for id: int in _count:
		items.append(_make_item(id))
	var by_name: Dictionary[String, Item] = {"a": _make_item(1), "b/c": _make_item(2)}
	for format: String in FORMATS:
		_save(format, "items", items)
		_save(format, "by_name", by_name)
		_save(format, "one", _make_item(5))
		# The first values fit, the last one does not.
		_save(format, "bad_item", {"id": 5, "name": "new", "price": "many"})
		_save(format, "node", {"process_priority": 5, "process_physics_priority": 6})
		_save(format, "bad_node", {"process_priority": 5, "process_physics_priority": "many"})


func _path(format: String, file: String) -> String:
	return "%s/%s.%s" % [DIR, file, format]


func _write_text(path: String, text: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


## The fields of the records in [param file]: a dictionary has a key, the last value of a bad record is a text.
func _make_layout(file: String) -> BinaryLayout:
	var layout := BinaryLayout.new()
	var last_kind := BinaryLayout.FIELD_TEXT if file.begins_with("bad") else BinaryLayout.FIELD_INT32
	if file.ends_with("node"):
		layout.add_field("process_priority", BinaryLayout.FIELD_INT32)
		layout.add_field("process_physics_priority", last_kind, 8)
		return layout
	if file == "by_name":
		layout.add_field("key", BinaryLayout.FIELD_TEXT, 8)
	layout.add_field("id", BinaryLayout.FIELD_INT32)
	layout.add_field("name", BinaryLayout.FIELD_TEXT, 32)
	layout.add_field("price", last_kind, 8)
	return layout


func _save(format: String, file: String, value: Variant, options: Resource = null) -> void:
	var path := _path(format, file)
	var error := ERR_UNAVAILABLE
	match format:
		"json": error = JSONSerializer.serialize_to_file(path, value, options)
		"csv": error = CSVSerializer.serialize_to_file(path, value, options)
		"yaml": error = YAMLSerializer.serialize_to_file(path, value, options)
		"toml": error = TOMLSerializer.serialize_to_file(path, value, options)
		"ini": error = INISerializer.serialize_to_file(path, value, options)
		"xml": error = XMLSerializer.serialize_to_file(path, value, options)
		"bin": error = BinaryRecordSerializer.serialize_to_file(path, value, _make_layout(file))
		"sqlite": error = SQLiteSerializer.serialize_to_table(_db, file, value)
	if error != OK:
		expect(false, "%s is written: %s" % [path, error_string(error)])


func _load(format: String, file: String, target: Variant, options: Resource = null) -> LoadRequest:
	var path := _path(format, file)
	match format:
		"json": return JSONDeserializer.request_deserialize_from_file_into(path, target, options)
		"csv": return CSVDeserializer.request_deserialize_from_file_into(path, target, options)
		"yaml": return YAMLDeserializer.request_deserialize_from_file_into(path, target, options)
		"toml": return TOMLDeserializer.request_deserialize_from_file_into(path, target, options)
		"ini": return INIDeserializer.request_deserialize_from_file_into(path, target, options)
		"xml": return XMLDeserializer.request_deserialize_from_file_into(path, target, options)
		"bin": return BinaryRecordDeserializer.request_deserialize_from_file_into(path, target, _make_layout(file))
	return SQLiteDeserializer.request_deserialize_table_into(_db, file, target)


## Waits for the end of [param request], or with [param until_built] for its first records. Returns how often the progress rose before 100 %.
func _wait(request: LoadRequest, until_built: bool = false) -> int:
	_ended.clear()
	request.finished.connect(func() -> void: _ended.append("finished"))
	request.failed.connect(func(_error: Error) -> void: _ended.append("failed"))
	var rises: int = 0
	var ratio: float = request.get_ratio()
	var start: int = Time.get_ticks_msec()
	while request.is_running() and Time.get_ticks_msec() - start < MAX_WAIT_MSEC:
		if until_built and request.get_completed_count() > 0:
			break
		await get_tree().process_frame
		if request.is_running() and request.get_ratio() > ratio:
			ratio = request.get_ratio()
			rises += 1
	return rises


## Cancels [param request] and waits until it would have come to its end.
func _cancel(request: LoadRequest) -> void:
	request.cancel()
	for _frame: int in 5:
		await get_tree().process_frame


## Waits for [param request] and returns its error, [code]OK[/code] when it did not fail.
func _error_of(request: LoadRequest) -> Error:
	await _wait(request)
	return request.get_error()


func _is_complete(items: Array[Item]) -> bool:
	for id: int in items.size():
		if items[id].id != id or items[id].name != "Item %d" % id or items[id].price != id % 100:
			return false
	return items.size() == _count


func _test_load() -> void:
	var is_web: bool = OS.has_feature("web")
	if not is_web:
		print("  SKIP  REQ-29 and REQ-30 count only in the web export")
	for format: String in FORMATS:
		var items: Array[Item] = []
		var request := _load(format, "items", items)
		expect(items.is_empty(), "REQ-12: %s, the list is empty while the load runs" % format)
		var rises: int = await _wait(request)
		expect(request.is_finished() and _is_complete(items), "REQ-12: %s, all %d records in file order" % [format, _count])
		expect(rises > 1, "REQ-13: %s, the progress rises in several steps (%d)" % [format, rises])
		if is_web:
			expect(_is_complete(items), "REQ-29: %s, the load finishes in the web export" % format)
		if is_web and format in ["yaml", "toml"]:
			expect(_is_complete(items), "REQ-30: %s, a large file loads completely" % format)


func _test_cancel() -> void:
	for format: String in FORMATS:
		var old := _make_item(-1)
		var items: Array[Item] = [old]
		var request := _load(format, "items", items)
		request.frame_budget_msec = 1
		await _wait(request, true)
		expect(request.is_running(), "REQ-18: %s, the cancel comes while records are built" % format)
		await _cancel(request)
		var by_name: Dictionary[String, Item] = {"old": old}
		await _cancel(_load(format, "by_name", by_name))
		expect_equal(request.get_state(), LoadRequest.STATE_CANCELED, "REQ-18: %s, the load is canceled" % format)
		expect(items.size() == 1 and items[0] == old, "REQ-18: %s, the list is as before" % format)
		expect(by_name.size() == 1 and by_name.get("old") == old, "REQ-18: %s, the dictionary is as before" % format)
		expect(_ended.is_empty(), "REQ-18: %s, neither finished nor failed comes" % format)


func _test_failure() -> void:
	for format: String in FORMATS:
		var old := _make_item(-1)
		var items: Array[Item] = [old]
		var by_name: Dictionary[String, Item] = {"old": old}
		expect_equal(await _error_of(_load(format, "missing", items)), ERR_FILE_NOT_FOUND, "REQ-19: %s, a missing file" % format)
		expect(await _error_of(_load(format, "missing", by_name)) != OK, "REQ-19: %s, a missing file for a dictionary" % format)
		expect(await _error_of(_load(format, "bad_item", items)) != OK, "REQ-19: %s, a value that does not fit" % format)
		if BROKEN.has(format):
			_write_text(_path(format, "broken"), BROKEN[format])
			expect(await _error_of(_load(format, "broken", items)) != OK, "REQ-19: %s, a broken file" % format)
			expect(await _error_of(_load(format, "broken", by_name)) != OK, "REQ-19: %s, a broken file for a dictionary" % format)
			DirAccess.make_dir_absolute(_path(format, "folder"))
			expect(await _error_of(_load(format, "folder", items)) != OK, "REQ-19: %s, a path that cannot be opened as a file" % format)
			DirAccess.remove_absolute(_path(format, "folder"))
		expect(items.size() == 1 and items[0] == old, "REQ-19: %s, the list is as before" % format)
		expect(by_name.size() == 1 and by_name.get("old") == old, "REQ-19: %s, the dictionary is as before" % format)


func _test_one_object() -> void:
	for format: String in FORMATS:
		var item := _make_item(1)
		var node := Node.new()
		await _cancel(_load(format, "one", item))
		await _cancel(_load(format, "node", node))
		expect(item.id == 1 and item.name == "Item 1" and item.price == 1, "REQ-43: %s, an object is as before after a cancel" % format)
		expect(node.process_priority == 0 and node.process_physics_priority == 0, "REQ-43: %s, a node is as before after a cancel" % format)
		expect_equal(await _error_of(_load(format, "bad_item", item)), ERR_INVALID_DATA, "REQ-43: %s, the price does not fit" % format)
		expect(item.id == 1 and item.name == "Item 1" and item.price == 1, "REQ-43: %s, an object is as before after an error" % format)
		expect_equal(await _error_of(_load(format, "bad_node", node)), ERR_INVALID_DATA, "REQ-43: %s, the priority does not fit" % format)
		expect(node.process_priority == 0 and node.process_physics_priority == 0, "REQ-43: %s, a node is as before after an error" % format)
		node.free()


func _test_broken_line() -> void:
	for format: String in BROKEN:
		var request := _load(format, "broken", [])
		await _wait(request)
		expect_equal(request.get_result().get_error_line(), 3, "REQ-28: %s, the error names the line" % format)
		expect(not request.get_result().get_error_message().is_empty(), "REQ-28: %s, the error has a text" % format)
	# A bool is the byte 0 or 1.
	var file := FileAccess.open(_path("bin", "broken"), FileAccess.WRITE)
	file.store_buffer([0, 1, 7])
	file.close()
	var layout := BinaryLayout.new()
	layout.add_field("flag", BinaryLayout.FIELD_BOOL)
	var binary := BinaryRecordDeserializer.request_deserialize_from_file_into(_path("bin", "broken"), [], layout)
	await _wait(binary)
	expect_equal(binary.get_result().get_error_line(), 3, "REQ-28: bin, the error names the record")


func _test_hints() -> void:
	var list := _load("json", "items", _make_item(1))
	await _wait(list)
	expect(list.get_result() != null and list.get_result().get_error_message().contains("holds a list"), "REQ-36: the error says that the file holds a list")
	_write_text(_path("csv", "twice"), "id,price,price\n1,2,3\n")
	var twice := _load("csv", "twice", [])
	await _wait(twice)
	expect_equal(twice.get_error(), ERR_DUPLICATE_SYMBOL, "REQ-37: the same column name twice is an error")
	expect(twice.get_result().get_error_message().contains("\"price\""), "REQ-37: the error names the column")


func _test_ini_text() -> void:
	var text := "[0]\nid=7\nname=axe\n"
	var item: Item = INIDeserializer.deserialize(text, Item)
	expect(item != null and item.id == 7 and item.name == "axe", "REQ-38: one record with a type is that object")
	var plain: Variant = INIDeserializer.deserialize(text, null)
	var record: Variant = plain[0] if plain is Array else plain
	expect(record is Dictionary and str(record.id) == "7", "REQ-39: without a type it is a dictionary")


## The rules of the wiki that say which values come back. V-1, V-2, V-4, V-6 to V-8, V-10 and V-13 are about writing, errors or the build.
func _test_value_rules() -> void:
	var list := RuleItem.make_list()
	for format: String in RULE_FORMATS:
		_save(format, "rules", list)
		var back: Array[RuleItem] = []
		await _wait(_load(format, "rules", back))
		expect(_is_same(back, list), "REQ-40: %s, V-3, V-5, V-11, T1 and T2: a list with inner objects and lists" % format)
		_save(format, "rule", list[0])
		var one := RuleItem.new()
		await _wait(_load(format, "rule", one))
		expect_equal(one.as_text(), list[0].as_text(), "REQ-40: %s, T4: one object" % format)
		var by_name: Dictionary[String, Item] = {}
		await _wait(_load(format, "by_name", by_name))
		expect(by_name.keys() == ["a", "b/c"] and by_name["b/c"].name == "Item 2", "REQ-40: %s, T3: a dictionary of objects" % format)
		var node := Node.new()
		await _wait(_load(format, "node", node))
		expect(node.process_priority == 5 and node.process_physics_priority == 6, "REQ-40: %s, T5: a node" % format)
		node.free()

		var options: Resource = ClassDB.instantiate(format.to_upper() + "Options")
		options.mapping.enum_form = DataMapperOptions.ENUM_FORM_NUMBER
		options.mapping.color_form = DataMapperOptions.COLOR_FORM_PARTS
		options.mapping.name_case = DataMapperOptions.NAME_CASE_CAMEL
		_save(format, "forms", list, options)
		back.clear()
		await _wait(_load(format, "forms", back))
		expect(_is_same(back, list), "REQ-40: %s, V-14: other forms of names, enums and colors" % format)
		if format != "csv": # A CSV file is one table without a name.
			await _test_named_list(format, list)

		DataMapper.register_converter(Item, _item_to_text, _text_to_item)
		_save(format, "converted", list)
		back.clear()
		await _wait(_load(format, "converted", back))
		DataMapper.unregister_converter(Item)
		expect(_is_same(back, list), "REQ-40: %s, V-9: a converter of a class" % format)


func _test_named_list(format: String, list: Array[RuleItem]) -> void:
	var options: Resource = ClassDB.instantiate(format.to_upper() + "Options")
	options.name = "things"
	_save(format, "named", list, options)
	var back: Array[RuleItem] = []
	await _wait(_load(format, "named", back, options))
	expect(_is_same(back, list), "REQ-40: %s, V-12: a list with a name" % format)
	options.name = "other"
	expect(await _error_of(_load(format, "named", back, options)) != OK, "REQ-40: %s, V-15: another name is an error" % format)


func _is_same(back: Array[RuleItem], list: Array[RuleItem]) -> bool:
	return back.map(func(item: RuleItem) -> String: return item.as_text()) == list.map(func(item: RuleItem) -> String: return item.as_text())


func _item_to_text(item: Item) -> String:
	return "%d:%s:%d" % [item.id, item.name, item.price]


func _text_to_item(text: String) -> Item:
	var item := Item.new()
	item.id = text.get_slice(":", 0).to_int()
	item.name = text.get_slice(":", 1)
	item.price = text.get_slice(":", 2).to_int()
	return item


## A resource request, watched as in res://load-requests/.
func _test_resource_request() -> void:
	var path := DIR + "/gradient.tres"
	ResourceSaver.save(Gradient.new(), path)
	var request := LoadRequest.new()
	var step := request.add_resource(path)
	var counts := {"started": 0, "changed": 0}
	request.started.connect(func() -> void: counts.started += 1)
	request.changed.connect(func() -> void: counts.changed += 1)
	request.start()
	await _wait(request)
	expect_equal(_ended, ["finished"] as Array[String], "REQ-41: finished comes once")
	expect(counts.started == 1 and counts.changed > 0, "REQ-41: started and changed come")
	expect_equal(step.get_kind(), LoadRequest.KIND_RESOURCE, "REQ-41: the kind of the step")
	expect(request.get_resource(path) is Gradient, "REQ-41: the resource is there")
	expect_equal(request.get_ratio(), 1.0, "REQ-41: the progress is complete")


func _test_scene_change() -> void:
	# The test leaves the current scene, so that it survives the change.
	var level := Node.new()
	get_tree().root.add_child(level)
	get_tree().current_scene = level
	var next := PackedScene.new()
	var next_root := Node.new()
	next.pack(next_root)
	next_root.free()
	var items: Array[Item] = []
	_load("json", "items", items) # No variable holds the request.
	expect_equal(get_tree().change_scene_to_packed(next), OK, "REQ-46: the scene changes")
	var start: int = Time.get_ticks_msec()
	while items.is_empty() and Time.get_ticks_msec() - start < MAX_WAIT_MSEC:
		await get_tree().process_frame
	expect(not is_instance_valid(level), "REQ-46: the old scene is gone")
	expect(_is_complete(items), "REQ-46: the load goes on after the scene changed")


func _test_freed_target() -> void:
	for format: String in FORMATS:
		var node := Node.new()
		var request := _load(format, "node", node)
		node.free()
		expect_equal(await _error_of(request), ERR_DOES_NOT_EXIST, "REQ-46: %s, a freed target fails" % format)
