extends HBoxContainer
## Example of BSON: each button saves or loads something, also the files that go wrong, and shows what came back.
## Same as scripts/cs/Example.cs. Headless it runs every button once and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/BSON
## The other program is ../../python/bson_files.py. Web: preset "Web: BSON", with an editor without .NET.

const FOLDER := "user://bson/gd/"
const MONGO_FILE := "res://bson/resources/players.bson" # 200 players, written by another program
const LARGE := 50_000

var request: LoadRequest # The one that runs in the background.
var image_bytes: PackedByteArray

@onready var buttons: VBoxContainer = %Buttons
@onready var picture: TextureRect = %Picture
@onready var progress: ProgressBar = %Progress
@onready var output: RichTextLabel = %Output


func _ready() -> void:
	DirAccess.make_dir_recursive_absolute(FOLDER)
	var image := Image.create(16, 16, false, Image.FORMAT_RGB8)
	image.fill(Color.ORANGE)
	image.fill_rect(Rect2i(4, 4, 8, 8), Color.SADDLE_BROWN)
	image_bytes = image.save_png_to_buffer()
	var cases: Dictionary[String, Callable] = {
		"Save and load my player": save_and_load_player,
		"Send a record as bytes": send_bytes,
		"Give a player of MongoDB 50 gold": change_mongo_file,
		"The same with my own class": change_mongo_class,
		"Load my own file": load_my_file,
		"Load broken files": load_broken_files,
		"One item, and 200 as one": load_one_or_many,
		"Load an empty file": load_empty_file,
		"Save plain values": save_plain_values,
		"Save and load a wrong ObjectId": use_wrong_ids,
		"Load what looks like an ObjectId": load_lookalike,
		"Cancel a save": cancel_save,
		"Cancel a load": cancel_load,
		"Save and load in the background": use_background,
		"Measure beside JSON": measure,
	}
	show_line("Files: " + ProjectSettings.globalize_path(FOLDER))
	if DisplayServer.get_name() == "headless":
		for title in cases:
			await run(title, cases[title])
		get_tree().quit()
		return
	for title in cases:
		var button := Button.new()
		button.text = title
		button.pressed.connect(run.bind(title, cases[title]))
		buttons.add_child(button)
	%Cancel.pressed.connect(cancel_request)
	%OpenFolder.pressed.connect(func(): OS.shell_open(ProjectSettings.globalize_path(FOLDER)))
	%OpenFolder.visible = not OS.has_feature("web")


# 15 hp stay a whole number, 3.0 a decimal number, and the dates stay dates.
func save_and_load_player() -> void:
	var player := make_player("Ada")
	BSONSerializer.serialize_to_file(FOLDER + "player.bson", player)
	var loaded: BsonPlayer = BSONDeserializer.deserialize_from_file(FOLDER + "player.bson", BsonPlayer)
	for variable in ["name", "hp", "gold", "speed", "born", "last_visit", "banned_until"]:
		var value: Variant = loaded.get(variable)
		show_line("%s: saved %s, loaded %s (%s)" % [variable, player.get(variable), value, type_string(typeof(value))])
	show_line("picture: saved %d bytes, loaded %d" % [player.picture.size(), loaded.picture.size()])
	var image := Image.new()
	image.load_png_from_buffer(loaded.picture)
	picture.texture = ImageTexture.create_from_image(image)


func send_bytes() -> void:
	var result := BSONSerializer.try_serialize({ "hp": 15, "speed": 2.5 })
	if not result.is_ok():
		show_result("Nothing to send", result)
		return
	var bytes: PackedByteArray = result.get_value()
	show_line("%d bytes: %s" % [bytes.size(), bytes.hex_encode()])
	var message: Dictionary = BSONDeserializer.deserialize(bytes)
	show_line("Received: %s" % message)


# Without a class: every record is a Dictionary and keeps all its fields.
func change_mongo_file() -> void:
	var players: Array = BSONDeserializer.deserialize_from_file(MONGO_FILE, [])
	show_line("Player 8 before: %s" % players[7])
	players[7]["gold"] += 50
	BSONSerializer.serialize_to_file(FOLDER + "players.bson", players)
	compare_with_mongo_file(FOLDER + "players.bson")


func change_mongo_class() -> void:
	var options := BSONOptions.new()
	options.mapping.name_case = DataMapperOptions.NAME_CASE_AS_DECLARED
	var players: Array[BsonMongoPlayer] = []
	BSONDeserializer.deserialize_from_file_into(MONGO_FILE, players, options)
	show_line("Player 8 has the id %s" % players[7]._id["$oid"])
	players[7].gold += 50
	BSONSerializer.serialize_to_file(FOLDER + "players_class.bson", players, options)
	compare_with_mongo_file(FOLDER + "players_class.bson")


# A file of another program, for example the one of bson_files.py.
func load_my_file() -> void:
	var path := FOLDER + "my_file.bson"
	if not FileAccess.file_exists(path):
		show_line("Put a file here first: " + ProjectSettings.globalize_path(path))
		return
	var result := BSONDeserializer.try_deserialize_from_file(path, [])
	show_result("my_file.bson", result)
	if result.is_ok():
		show_line("%d records: %s" % [result.get_value().size(), result.get_value().slice(0, 3)])


func load_broken_files() -> void:
	var good := FileAccess.get_file_as_bytes(MONGO_FILE)
	var wrong_length := good.duplicate()
	wrong_length.encode_s32(0, good.decode_s32(0) + 1)
	var two_gigabytes := good.duplicate()
	two_gigabytes.encode_s32(0, 0x7FFFFFFF)
	var broken: Dictionary[String, PackedByteArray] = {
		"Cut off": good.slice(0, -10),
		"Wrong length": wrong_length,
		"Claims 2 GB": two_gigabytes,
		"Nested 200,000 times": make_deep_record(200_000),
		"The character NUL in a text": "10000000026100040000006200630000".hex_decode(),
	}
	var players: Array[BsonPlayer] = [make_player("Ada")]
	for title in broken:
		save_bytes(FOLDER + "broken.bson", broken[title])
		var peak := OS.get_static_memory_peak_usage() # 0 in a release build
		var start := Time.get_ticks_usec()
		var result := BSONDeserializer.try_deserialize_from_file_into(FOLDER + "broken.bson", players)
		var took := (Time.get_ticks_usec() - start) / 1000.0
		show_result(title, result)
		show_line("    %.1f ms, %.1f MB more memory at most" % [took, (OS.get_static_memory_peak_usage() - peak) / 1e6])
	show_line("My list still has %d player: %s" % [players.size(), players[0].name])


func load_one_or_many() -> void:
	var items: Array[BsonPlayer] = [make_player("Ada")]
	BSONSerializer.serialize_to_file(FOLDER + "one.bson", items)
	var loaded: Array = BSONDeserializer.deserialize_from_file(FOLDER + "one.bson", [])
	show_line("Loaded with []: a list with %d entry" % loaded.size())
	show_result("200 records without []", BSONDeserializer.try_deserialize_from_file(MONGO_FILE))


func load_empty_file() -> void:
	save_bytes(FOLDER + "empty.bson", PackedByteArray())
	var result := BSONDeserializer.try_deserialize_from_file(FOLDER + "empty.bson", [])
	show_result("As a list", result)
	show_line("The list: %s" % [result.get_value()])
	show_result("As one player", BSONDeserializer.try_deserialize_from_file(FOLDER + "empty.bson", BsonPlayer))


func save_plain_values() -> void:
	var ids := [{ "$oid": "65a1f0c2e4b0a1b2c3d40001" }, { "$oid": "65a1f0c2e4b0a1b2c3d40002" }, { "$oid": "65a1f0c2e4b0a1b2c3d40003" }]
	# A `value` that holds a Dictionary is a field of its own: the records stay records.
	var wrapped := [{ "value": 5 }, { "value": { "a": 1 } }]
	for values: Array in [[5, 7], ids, wrapped]:
		BSONSerializer.serialize_to_file(FOLDER + "values.bson", values)
		var loaded: Array = BSONDeserializer.deserialize_from_file(FOLDER + "values.bson", [])
		show_line("Saved %s, loaded %s, the same: %s" % [values, loaded, values == loaded])
	show_result("A record among them", BSONSerializer.try_serialize_to_file(FOLDER + "mixed.bson", [5, { "hp": 15 }]))
	show_line("A file was written: %s" % FileAccess.file_exists(FOLDER + "mixed.bson"))


func use_wrong_ids() -> void:
	var path := FOLDER + "old.bson"
	BSONSerializer.serialize_to_file(path, { "_id": { "$oid": "65a1f0c2e4b0a1b2c3d4e5f6" } })
	var before := FileAccess.get_file_as_bytes(path)
	show_result("An id that is too short", BSONSerializer.try_serialize_to_file(path, { "_id": { "$oid": "65a1" } }))
	show_line("The old file is unchanged: %s" % (FileAccess.get_file_as_bytes(path) == before))
	var player := make_player("Ada")
	var bytes := BSONSerializer.serialize({ "name": { "$oid": "65a1f0c2e4b0a1b2c3d4e5f6" } })
	show_result("An id in the text variable `name`", BSONDeserializer.try_deserialize_into(bytes, player))
	show_line("The player is still called %s" % player.name)


# In this file `note` is a plain record with the field `$oid`, no ObjectId.
func load_lookalike() -> void:
	var path := "res://bson/resources/lookalike.bson"
	var record: Dictionary = BSONDeserializer.deserialize_from_file(path)
	show_line("Loaded: %s" % record)
	var bytes := BSONSerializer.serialize(record)
	show_line("Saved again, the same bytes: %s" % (bytes == FileAccess.get_file_as_bytes(path)))


func cancel_save() -> void:
	var path := FOLDER + "canceled.bson"
	BSONSerializer.serialize_to_file(path, { "name": "Ada" })
	var before := FileAccess.get_file_as_bytes(path)
	request = BSONSerializer.request_serialize_to_file(path, make_players(LARGE))
	await get_tree().process_frame
	request.cancel()
	await get_tree().create_timer(0.5).timeout
	show_line("Canceled: %s" % (request.get_state() == LoadRequest.STATE_CANCELED))
	show_line("The old file is unchanged: %s" % (FileAccess.get_file_as_bytes(path) == before))


func cancel_load() -> void:
	BSONSerializer.serialize_to_file(FOLDER + "large.bson", make_players(LARGE))
	var players: Array[BsonPlayer] = [make_player("Ada")]
	request = BSONDeserializer.request_deserialize_from_file_into(FOLDER + "large.bson", players)
	await get_tree().process_frame
	request.cancel()
	await get_tree().create_timer(0.5).timeout
	show_line("Canceled: %s" % (request.get_state() == LoadRequest.STATE_CANCELED))
	show_line("My list still has %d player: %s" % [players.size(), players[0].name])


# The button Cancel stops it.
func use_background() -> void:
	await follow("Save", BSONSerializer.request_serialize_to_file(FOLDER + "large.bson", make_players(LARGE)))
	var players: Array[BsonPlayer] = []
	await follow("Load", BSONDeserializer.request_deserialize_from_file_into(FOLDER + "large.bson", players))
	show_line("%d players in the list" % players.size())


# The same 50,000 players in both formats, the fastest of three runs.
func measure() -> void:
	var players := make_players(LARGE)
	var target: Array[BsonPlayer] = []
	var bson := FOLDER + "large.bson"
	var json := FOLDER + "large.json"
	var bson_save := measure_fastest(func(): BSONSerializer.serialize_to_file(bson, players))
	var bson_load := measure_fastest(func(): BSONDeserializer.deserialize_from_file_into(bson, target))
	var json_save := measure_fastest(func(): JSONSerializer.serialize_to_file(json, players))
	var json_load := measure_fastest(func(): JSONDeserializer.deserialize_from_file_into(json, target))
	show_line("BSON: %.1f MB, saved in %.0f ms, loaded in %.0f ms" % [FileAccess.get_size(bson) / 1e6, bson_save, bson_load])
	show_line("JSON: %.1f MB, saved in %.0f ms, loaded in %.0f ms" % [FileAccess.get_size(json) / 1e6, json_save, json_load])


func run(title: String, case: Callable) -> void:
	for button: Button in buttons.get_children():
		button.disabled = true
	show_line("\n" + title)
	await case.call()
	for button: Button in buttons.get_children():
		button.disabled = false


func show_line(line: String) -> void:
	print(line)
	output.add_text(line + "\n")


func show_result(title: String, result: DataResult) -> void:
	show_line("%s: %s. %s" % [title, error_string(result.get_error()), result.get_error_message()])
	for warning in result.get_warnings():
		show_line("    Warning: " + warning)


func compare_with_mongo_file(path: String) -> void:
	var before: Array = BSONDeserializer.deserialize_from_file(MONGO_FILE, [])
	var after: Array = BSONDeserializer.deserialize_from_file(path, [])
	var same_ids := 0
	var same_players := 0
	for index in before.size():
		same_ids += int(before[index]["_id"] == after[index]["_id"])
		same_players += int(before[index] == after[index])
	show_line("Player 8 after: %s" % after[7])
	show_line("Of %d players %d have the same id, and %d are as before" % [after.size(), same_ids, same_players])


func cancel_request() -> void:
	if request != null:
		request.cancel()


func follow(title: String, new_request: LoadRequest) -> void:
	request = new_request
	var frames := 0
	while request.is_running():
		progress.value = request.get_ratio()
		frames += 1
		await get_tree().process_frame
	progress.value = request.get_ratio()
	show_line("%s: finished: %s, the game drew %d frames meanwhile" % [title, request.is_finished(), frames])


func measure_fastest(work: Callable) -> float:
	var fastest := INF
	for run_index in 3:
		var start := Time.get_ticks_usec()
		work.call()
		fastest = minf(fastest, (Time.get_ticks_usec() - start) / 1000.0)
	return fastest


func save_bytes(path: String, bytes: PackedByteArray) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()


func make_player(player_name: String) -> BsonPlayer:
	var player := BsonPlayer.new()
	player.name = player_name
	player.hp = 15
	player.gold = 5_000_000_000
	player.speed = 3.0
	player.born = DateTime.from_parts(1965, 5, 4, 12, 0, 0, DateTime.UTC)
	player.last_visit = DateTime.now()
	player.picture = image_bytes
	return player


func make_players(count: int) -> Array[BsonPlayer]:
	var players: Array[BsonPlayer] = []
	for index in count:
		players.append(make_player("Player %d" % index))
	return players


# Records inside of each other, all with the field `a`.
func make_deep_record(levels: int) -> PackedByteArray:
	var bytes := PackedByteArray()
	var header := PackedByteArray([0, 0, 0, 0, 3, 97, 0])
	for level in range(levels - 1, 0, -1):
		header.encode_s32(0, 5 + 8 * level)
		bytes.append_array(header)
	bytes.append_array(PackedByteArray([5, 0, 0, 0, 0]))
	var ends := PackedByteArray()
	ends.resize(levels - 1)
	ends.fill(0)
	bytes.append_array(ends)
	return bytes
