extends FeatureTest
## Full API test of Large Data Tables (DataTableView): every method, property, signal and enum. Same tests as scripts/cs/Test.cs.

const PATH := "user://large_view.csv"
const ROWS := 20000
const NAMES := ["banana", "Apple", "apple", "éclair", "zebra", "common_prefix_b", "common_prefix_a", "common_pre", "Zulu", "mango"]

var _states: Array = []


func _run_tests() -> void:
	_write_file()
	await _test_open_and_pages()
	await _test_sort()
	await _test_filter()
	await _test_edits_and_save()
	_test_budget()
	await _test_container()
	DirAccess.remove_absolute(PATH)
	DirAccess.remove_absolute(GD_PATH)


func _write_file() -> void:
	var file := FileAccess.open(PATH, FileAccess.WRITE)
	file.store_string("id,name,score\n")
	for row in ROWS:
		var score := "" if row % 7 == 3 else str((row * 37) % 101)
		file.store_string("%d,%s,%s\n" % [row, NAMES[(row * 3) % NAMES.size()], score])
	file.close()


func _wait_ready(view: DataTableView) -> void:
	while view.is_loading():
		await get_tree().process_frame


func _open(path: String = PATH) -> DataTableView:
	var view := DataTableView.new()
	expect_equal(view.open(path), OK, "open starts indexing the file")
	await _wait_ready(view)
	return view


func _test_open_and_pages() -> void:
	var view := DataTableView.new()
	expect_equal(view.get_state(), DataTableView.STATE_CLOSED, "a new view is closed")
	view.state_changed.connect(func(state: int) -> void: _states.append(state))
	expect_equal(view.open(PATH + ".missing"), ERR_FILE_NOT_FOUND, "open returns ERR_FILE_NOT_FOUND")
	expect_equal(view.open(PATH), OK, "open returns OK")
	expect(view.is_loading() or view.get_state() == DataTableView.STATE_READY, "the file is indexed in the background")
	await _wait_ready(view)
	expect_equal(view.get_state(), DataTableView.STATE_READY, "the view is ready after indexing")
	expect(_states.has(DataTableView.STATE_READY), "state_changed reports STATE_READY")
	expect_equal(view.get_path(), PATH, "get_path returns the path")
	expect_equal(view.get_row_count(), ROWS, "get_row_count counts the rows of the file")
	expect_equal(view.page_size, DataTableView.DEFAULT_PAGE_SIZE, "the page size is 1000")
	expect_equal(view.get_page_count(), 20, "get_page_count")
	var table := view.get_table()
	expect_equal(table.get_row_count(), 1000, "the table holds one page")
	expect_equal(table.get_cell(0, 0), 0, "the first row is row 0")
	view.page = 19
	expect_equal(view.page, 19, "page is set")
	expect_equal(table.get_row_count(), ROWS - 19 * 1000, "the last page holds the rest")
	expect_equal(table.get_cell(0, 0), 19 * 1000, "page 19 starts at row 19000")
	expect(view.get_table() == table, "the table is one object for the life of the view")
	expect_equal(view.get_row_id(0), 19 * 1000, "get_row_id of a page row")
	expect_equal(view.get_row_id(ROWS), -1, "get_row_id outside the page is -1")
	view.page = 99
	expect_equal(view.page, 19, "page stays inside the pages")
	view.page_size = 500
	expect_equal(view.page, 38, "a new page size keeps the first row of the page")
	view.close()
	expect_equal(view.get_state(), DataTableView.STATE_CLOSED, "close closes the view")


func _ids(view: DataTableView) -> Array:
	var ids := []
	for page in view.get_page_count():
		view.page = page
		for row in view.page_size:
			var id := view.get_row_id(row)
			if id < 0:
				break
			ids.append(id)
	return ids


func _test_sort() -> void:
	var full := _load_full()
	var view := await _open()
	view.page_size = 400
	for column in [2, 1, 0]:
		for order in [DataTable.SORT_ORDER_ASCENDING, DataTable.SORT_ORDER_DESCENDING]:
			expect_equal(view.sort(column, order), OK, "sort starts a scan")
			await _wait_ready(view)
			expect_equal(view.get_sort_column(), column, "get_sort_column")
			expect_equal(view.get_sort_order(), order, "get_sort_order")
			expect_equal(Array(_ids(view)), Array(full.get_sorted_rows(column, order)), "sort(%d, %d) is the order of get_sorted_rows" % [column, order])
	expect_equal(view.sort(-1), OK, "sort(-1) restores the file order")
	expect_equal(view.get_row_id(5), 5, "the file order again")
	view.close()


func _test_filter() -> void:
	var view := await _open()
	expect_equal(view.filter("common_prefix_a", 1, true), OK, "filter starts a scan")
	await _wait_ready(view)
	var expected := 0
	for row in ROWS:
		if NAMES[(row * 3) % NAMES.size()] == "common_prefix_a":
			expected += 1
	expect_equal(view.get_row_count(), expected, "the filter keeps the matching rows")
	expect_equal(view.get_filter_text(), "common_prefix_a", "get_filter_text")
	expect_equal(view.filter("COMMON_PREFIX_A", 1, true), OK, "a case-sensitive filter")
	await _wait_ready(view)
	expect_equal(view.get_row_count(), 0, "case-sensitive: no match")
	view.filter("")
	expect_equal(view.get_row_count(), ROWS, "an empty filter shows all rows")
	view.close()


## Edits and save need a binary .gdtable: a CSV view is read-only by design (DataTableView doc, #879).
const GD_PATH := "user://large_view.gdtable"


func _test_edits_and_save() -> void:
	ResourceSaver.save(_load_full(), GD_PATH)
	var view := await _open(GD_PATH)
	var table := view.get_table()
	expect(not view.is_modified(), "a new view has no edits")
	expect_equal(view.set_cell(3, 2, 999), OK, "set_cell edits a cell of the page")
	expect_equal(table.get_cell(3, 2), 999, "the page shows the edit")
	var inserted_id := view.insert_row(2, { "id": 5000, "name": "inserted" })
	expect_equal(inserted_id, ROWS, "insert_row returns the new row id")
	var removed := view.remove_rows(PackedInt32Array([5, 6]))
	expect_equal(removed, PackedInt32Array([4, 5]), "remove_rows returns the row ids")
	expect_equal(view.get_row_count(), ROWS - 1, "the view has the edits")
	expect(view.is_modified(), "is_modified after edits")
	expect_equal(view.erase_cell(3, 2), OK, "erase_cell")
	expect(not table.has_cell(3, 2), "the cell is absent")
	expect_equal(view.set_row_cell(3, 2, 7), OK, "set_row_cell by row id")
	expect_equal(view.get_row_values(3)["score"], 7, "get_row_values has the edits")
	expect_equal(view.restore_rows(removed, PackedInt32Array([5, 6])), OK, "restore_rows brings removed rows back")
	expect_equal(view.get_row_count(), ROWS + 1, "the rows are back")
	expect_equal(view.find_view_row(4), 5, "find_view_row")
	expect_equal(view.restore_rows(removed, PackedInt32Array([5, 6])), OK, "restore_rows of rows that are not removed is accepted")
	expect_equal(view.get_row_count(), ROWS + 1, "restore_rows of rows that are not removed adds no row")
	view.remove_rows(PackedInt32Array([5, 6]))
	expect_equal(view.save(), OK, "save writes the file")
	await _wait_ready(view)
	expect_equal(view.get_generation(), 1, "a save is a new generation")
	expect(not view.is_modified(), "no edits after the save")
	expect_equal(view.get_row_count(), ROWS - 1, "the saved file has the edits")
	expect_equal(view.translate_row_id(ROWS, 0), 2, "the inserted row got its place")
	expect_equal(view.translate_row_id(4, 0), -1, "a removed and saved row has no id")
	expect_equal(view.translate_row_id(6, 0), 5, "later rows moved up")
	var row := view.insert_row_at(view.get_row_count(), { "id": 4 })
	view.register_row_alias(4, 0, row)
	expect_equal(view.translate_row_id(4, 0), row, "an alias finds a revived row")
	view.clear_history()
	expect_equal(view.translate_row_id(6, 0), -1, "clear_history forgets the remaps")
	var saved := ResourceLoader.load(GD_PATH, "", ResourceLoader.CACHE_MODE_IGNORE) as DataTable
	expect_equal(saved.get_row_count(), ROWS - 1, "the file on disk has the edits")
	expect_equal(saved.get_cell(2, 0), 5000, "the inserted row is in the file")
	view.close()
	_write_file()


func _test_budget() -> void:
	expect_equal(DataTableView.get_memory_budget(), 256 * 1024 * 1024, "the default budget is 256 MiB")
	expect(DataTableView.is_pageable(PATH), "CSV is pageable")
	expect(not DataTableView.is_pageable("user://x.yaml"), "YAML is not pageable")
	expect_equal(DataTableView.estimate_table_bytes(PATH + ".missing"), -1, "a missing file has no estimate")
	expect(DataTableView.estimate_table_bytes(PATH) > 0, "estimate_table_bytes of a file")
	expect(not DataTableView.needs_view(PATH), "a small file is loaded whole")
	expect_equal(DataTableView.new().open("user://x.yaml"), ERR_FILE_NOT_FOUND, "a missing file")


func _test_container() -> void:
	ProjectSettings.set_setting("filesystem/data_tables/memory_budget_mb", 1)
	expect(DataTableView.needs_view(PATH), "a file above the budget needs a view")
	var box := DataTableContainer.new()
	add_child(box)
	box.load_table(PATH)
	while box.is_loading():
		await get_tree().process_frame
	expect(box.is_paged(), "load_table opens a file above the budget as a view")
	expect_equal(box.get_view().get_row_count(), ROWS, "the container holds the view")
	box.queue_free()
	ProjectSettings.set_setting("filesystem/data_tables/memory_budget_mb", 256)


## Whole-file load for the comparisons: a DataTableReader reads every row (#879, DataTable.load_table is gone).
func _load_full() -> DataTable:
	var table := DataTable.new()
	var reader := DataTableReader.new()
	reader.open(PATH)
	reader.read_rows(table, 2147483647, 0)
	reader.close()
	return table
