extends Node
## Minimal example of Large Data Tables: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Large-Data-Tables

const PATH := "user://large_items.csv"


func _ready() -> void:
	# A CSV with 50,000 rows.
	var file := FileAccess.open(PATH, FileAccess.WRITE)
	file.store_string("id,name,price\n")
	for row in 50000:
		file.store_string("%d,Item %d,%d\n" % [row, row, (row * 37) % 1000])
	file.close()

	# Open the file as a view: it indexes in the background.
	var view := DataTableView.new()
	view.open(PATH)
	while view.is_loading():
		await get_tree().process_frame
	print("Rows: ", view.get_row_count())

	# The table holds one page.
	var grid := DataTableGrid.new()
	add_child(grid)
	grid.table = view.get_table()
	view.page = 3
	print("First row of page 3: ", view.get_table().get_cell(0, 0))

	# Sort and filter scan the whole file.
	view.sort(2, DataTable.SORT_ORDER_DESCENDING)
	while view.is_loading():
		await get_tree().process_frame
	print("Highest price: ", view.get_table().get_cell(0, 2))
	view.filter("Item 4999")
	while view.is_loading():
		await get_tree().process_frame
	print("Matches: ", view.get_row_count())

	# Edit and save: a CSV view is read-only, so the rows go to a binary .gdtable and that view is edited.
	view.close()
	var full := DataTable.new()
	var reader := DataTableReader.new()
	reader.open(PATH)
	reader.read_rows(full, 2147483647, 0)
	reader.close()
	const BINARY := "user://large_items.gdtable"
	ResourceSaver.save(full, BINARY)
	var editable := DataTableView.new()
	editable.open(BINARY)
	while editable.is_loading():
		await get_tree().process_frame
	editable.set_cell(0, 2, 1)
	editable.save()
	editable.close()

	# Leave no file behind.
	DirAccess.remove_absolute(PATH)
	DirAccess.remove_absolute(BINARY)
	get_tree().quit()
