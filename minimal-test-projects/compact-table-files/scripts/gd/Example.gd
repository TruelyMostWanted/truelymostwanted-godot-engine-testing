extends CenterContainer
## Minimal example of Compact Table Files: a game with a drop log, the snippets of the wiki guide in order. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Compact-Table-Files
## Step 3 is level_chart.gd. Steps 5 and 10 are done in the editor.
## With a window the game stays open: the keys 1 to 4 show the states of the chart. Headless it shows each step and quits.

# How many of 100 drops have level 1, 2, 3 and so on.
const LEVEL_SHARES: Array[int] = [3, 6, 10, 15, 17, 16, 12, 9, 6, 3, 2, 1]

var drops: Array[DroppedItem] = []
var writer: ParquetWriter

@onready var chart: LevelChart = $LevelChart


func _ready() -> void:
	if DisplayServer.get_name() != "headless":
		write_large_log(0)
		chart.show_levels()
		return
	add_drop("Sword", 3, 10)
	add_drop("Bow", 7, 15)
	add_drop("Axe", 1, 12)

	# 1. Save the log as Parquet
	save_drops()

	# 2. Load it
	load_drops()
	print("Loaded: ", drops.size(), " drops, the first is ", drops[0].item_name)

	# 3. Draw a chart from one column
	chart.show_levels()
	print("Chart: ", chart.message.text)

	# 4. Read some columns of all records
	var options := ParquetOptions.new()
	options.columns = ["item_name", "price"]
	ParquetDeserializer.deserialize_from_file_into("user://drops.parquet", drops, options)
	print("Without the levels: ", drops[1].item_name, ", level ", drops[1].level, ", price ", drops[1].price)
	load_drops()

	# 6. Write a log that does not fit into memory
	start_log()
	for item in drops:
		log_drop(item)
	end_log()
	print("Written one by one: ", ParquetReader.open("user://drops.parquet").get_record_count(), " drops")

	# 7. Save in the background
	var request := ParquetSerializer.request_serialize_to_file("user://drops.parquet", drops)
	request.changed.connect(func(): $Bar.value = request.get_ratio())
	request.failed.connect(func(_error): print(request.get_result().get_error_message()))
	while request.is_running():
		await get_tree().process_frame
	# The functions above hold the request, and the request holds them: without this it stays in memory.
	for connection in request.changed.get_connections() + request.failed.get_connections():
		connection.signal.disconnect(connection.callable)
	print("Saved in the background: ", request.is_finished())

	# 8. Keep the binary file and read one field fast
	var layout := BinaryLayout.create_from_class(DroppedItem)
	layout.order = BinaryLayout.ORDER_FIELDS
	BinaryRecordSerializer.serialize_to_file("user://drops.bin", drops, layout)
	var reader := BinaryRecordReader.open("user://drops.bin", layout)
	var levels: PackedInt64Array = reader.read_field_values("level")
	reader.seek_record(1)
	var bow = reader.read_record() # works in both orders
	reader.close()
	print("Levels: ", levels, ", record 1: ", bow)

	# 9. Overwrite one value of a binary file
	set_price(layout, 1, 20)
	print("New price: ", BinaryRecordReader.open("user://drops.bin", layout).read_field_values("price")[1])

	# The four states of the chart
	for state in range(1, 5):
		show_state(state)
		print("State ", state, ": ", chart.message.text)

	# Remove the files of this example.
	DirAccess.remove_absolute("user://drops.parquet")
	DirAccess.remove_absolute("user://drops.bin")
	get_tree().quit()


# The keys 1 to 4 show the four states of the chart.
func _unhandled_key_input(event: InputEvent) -> void:
	var state: int = event.keycode - KEY_0
	if event.is_pressed() and state >= 1 and state <= 4:
		show_state(state)


# 1. Save the log as Parquet
func save_drops() -> void:
	ParquetSerializer.serialize_to_file("user://drops.parquet", drops)


# 2. Load it
func load_drops() -> void:
	if ParquetDeserializer.deserialize_from_file_into("user://drops.parquet", drops) != OK:
		print("The log could not be read, the list stays as it was.")


# 6. Write a log that does not fit into memory
func start_log() -> void:
	var options := ParquetOptions.new()
	options.layout = DataLayout.create_from_class(DroppedItem)
	writer = ParquetWriter.open("user://drops.parquet", options)

func log_drop(item: DroppedItem) -> void:
	writer.write_record({ "item_name": item.item_name, "level": item.level, "price": item.price })

func end_log() -> void:
	if writer.close() != OK: # only now the file is there
		print(writer.get_result().get_error_message())


# 9. Overwrite one value of a binary file
func set_price(layout: BinaryLayout, index: int, price: int) -> void:
	var writer := BinaryRecordWriter.open_existing("user://drops.bin", layout)
	if writer.overwrite_value(index, "price", price) != OK:
		print("The price stays as it was.")
	writer.close()


func add_drop(item_name: String, level: int, price: int) -> void:
	var item := DroppedItem.new()
	item.item_name = item_name
	item.level = level
	item.price = price
	drops.append(item)


# 100,000 drops as in the mockup. The first ones have no level.
func write_large_log(without_level: int) -> void:
	start_log()
	for index in without_level:
		writer.write_record({ "item_name": "Sword", "price": 10 })
	var item := DroppedItem.new()
	item.item_name = "Sword"
	item.price = 10
	for level in range(1, LEVEL_SHARES.size() + 1):
		item.level = level
		var count := LEVEL_SHARES[level - 1] * 1000
		if level == 1:
			count -= without_level
		for index in count:
			log_drop(item)
	end_log()


func show_state(state: int) -> void:
	match state:
		1: # Levels of all drops
			write_large_log(0)
		2: # Values are missing
			write_large_log(12)
		3: # Nothing found yet
			DirAccess.remove_absolute("user://drops.parquet")
		4: # The file is broken: its end is missing
			write_large_log(0)
			var bytes := FileAccess.get_file_as_bytes("user://drops.parquet")
			var file := FileAccess.open("user://drops.parquet", FileAccess.WRITE)
			file.store_buffer(bytes.slice(0, -100))
			file.close()
	chart.show_levels()
