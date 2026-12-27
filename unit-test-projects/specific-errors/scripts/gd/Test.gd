extends FeatureTest
## Full test of Specific Errors: the 35 new values of Error, error_base() and the exact causes of the engine functions.
## Same tests as scripts/cs/Test.cs, plus CraftingErrors of the GDExtension in native/ (build steps: native/README.md).
##
## The engine reads the setting application/run/specific_errors once, at the start. So the test runs twice:
## 1. On, as in project.godot: tools/run-checks.ps1 -Feature specific-errors
## 2. Off: a file override.cfg in this folder with the section [application] and the line run/specific_errors=false,
##    then the same call with -NoBuild. Delete the file afterwards, never commit it.
## Everything right gives 111 PASS lines with it on and 110 with it off here, and 104 and 103 in C#. A full disk adds 6.
## A full disk is skipped without the variable GODOT_TEST_FULL_DISK: a folder on a volume with less than 4 MiB free.

const SETTING: String = "application/run/specific_errors"
const DIR: String = "user://specific_errors_gd"
const FOLDER: String = DIR + "/folder"
const PROTECTED: String = DIR + "/protected.txt"
const TEST_COUNT: int = 16

var recipe_unlocked: bool = false
var wood: int = 0
var items: Array[String] = []

var _on: bool = ProjectSettings.get_setting(SETTING, false)
var _windows: bool = OS.get_name() == "Windows"
var _finished: int = 0


func _run_tests() -> void:
	# The root is busy in _ready(), and TransitionScreen goes below it.
	await get_tree().create_timer(0.0).timeout
	_remove_folder(DIR)
	DirAccess.make_dir_recursive_absolute(FOLDER)
	_test_numbers()
	_test_own_function()
	_test_error_base()
	_test_setting()
	_test_open()
	_test_remove()
	_test_newer_version()
	_test_ports()
	_test_save()
	await _test_canceled_save()
	await _test_canceled_table()
	await _test_transition_screen()
	await _test_http_server()
	_test_database()
	await _test_full_disk()
	_test_extension()
	_remove_folder(DIR)
	expect_equal(_finished, TEST_COUNT, "all test functions ran to their end")


## REQ-20, REQ-21: number, general error, and what an own function returns. The same with the setting on and off.
func _test_numbers() -> void:
	var rows: Array[Array] = [
		["ERR_NOT_READY", ERR_NOT_READY, 258, ERR_UNAVAILABLE],
		["ERR_NOT_STARTED", ERR_NOT_STARTED, 514, ERR_UNAVAILABLE],
		["ERR_ALREADY_RUNNING", ERR_ALREADY_RUNNING, 300, ERR_BUSY],
		["ERR_ALREADY_DONE", ERR_ALREADY_DONE, 513, FAILED],
		["ERR_INVALID_STATE", ERR_INVALID_STATE, 769, FAILED],
		["ERR_DISABLED", ERR_DISABLED, 770, ERR_UNAVAILABLE],
		["ERR_CLOSED", ERR_CLOSED, 1026, ERR_UNAVAILABLE],
		["ERR_CANCELED", ERR_CANCELED, 301, ERR_SKIP],
		["ERR_INTERRUPTED", ERR_INTERRUPTED, 1025, FAILED],
		["ERR_REJECTED", ERR_REJECTED, 1281, FAILED],
		["ERR_CONFLICT", ERR_CONFLICT, 1537, FAILED],
		["ERR_INCOMPLETE", ERR_INCOMPLETE, 286, ERR_INVALID_DATA],
		["ERR_BROKEN", ERR_BROKEN, 1793, FAILED],
		["ERR_EMPTY", ERR_EMPTY, 2049, FAILED],
		["ERR_MISSING", ERR_MISSING, 289, ERR_DOES_NOT_EXIST],
		["ERR_EXPIRED", ERR_EXPIRED, 1282, ERR_UNAVAILABLE],
		["ERR_OUTDATED", ERR_OUTDATED, 2305, FAILED],
		["ERR_TOO_NEW", ERR_TOO_NEW, 2561, FAILED],
		["ERR_DUPLICATE", ERR_DUPLICATE, 288, ERR_ALREADY_EXISTS],
		["ERR_FULL", ERR_FULL, 2817, FAILED],
		["ERR_LIMIT_REACHED", ERR_LIMIT_REACHED, 3073, FAILED],
		["ERR_NOT_ENOUGH", ERR_NOT_ENOUGH, 3329, FAILED],
		["ERR_TOO_SMALL", ERR_TOO_SMALL, 261, ERR_PARAMETER_RANGE_ERROR],
		["ERR_TOO_LARGE", ERR_TOO_LARGE, 517, ERR_PARAMETER_RANGE_ERROR],
		["ERR_FORBIDDEN", ERR_FORBIDDEN, 260, ERR_UNAUTHORIZED],
		["ERR_READ_ONLY", ERR_READ_ONLY, 279, ERR_LOCKED],
		["ERR_NOT_SUPPORTED", ERR_NOT_SUPPORTED, 1538, ERR_UNAVAILABLE],
		["ERR_NOT_IMPLEMENTED", ERR_NOT_IMPLEMENTED, 1794, ERR_UNAVAILABLE],
		["ERR_INCOMPATIBLE", ERR_INCOMPATIBLE, 3585, FAILED],
		["ERR_WRONG_TYPE", ERR_WRONG_TYPE, 287, ERR_INVALID_PARAMETER],
		["ERR_WRONG_FORMAT", ERR_WRONG_FORMAT, 543, ERR_INVALID_PARAMETER],
		["ERR_DIRECTORY_NOT_EMPTY", ERR_DIRECTORY_NOT_EMPTY, 257, FAILED],
		["ERR_FILE_IS_DIRECTORY", ERR_FILE_IS_DIRECTORY, 268, ERR_FILE_CANT_OPEN],
		["ERR_FILE_DISK_FULL", ERR_FILE_DISK_FULL, 269, ERR_FILE_CANT_WRITE],
		["ERR_PORT_IN_USE", ERR_PORT_IN_USE, 278, ERR_ALREADY_IN_USE],
	]
	for row: Array in rows:
		var error: int = row[1]
		expect_equal([error, error_base(error), _own(error)], [row[2], row[3], row[2]], "%s: number, general error, own function" % row[0])
	_finished += 1


## REQ-21: step 1 of the guide.
func _test_own_function() -> void:
	expect_equal(_craft(false, 5, 0), ERR_LOCKED, "craft: the recipe is locked")
	expect_equal(_message(_craft(false, 5, 0)), "You do not know this recipe yet.", "craft: message for locked")
	expect_equal(_craft(true, 2, 0), ERR_NOT_ENOUGH, "craft: not enough wood")
	expect_equal(_message(_craft(true, 2, 0)), "You need 3 wood.", "craft: message for not enough")
	expect_equal(_craft(true, 5, 10), ERR_FULL, "craft: the inventory is full")
	expect_equal(_message(_craft(true, 5, 10)), "Your inventory is full.", "craft: message for full")
	expect_equal(_craft(true, 5, 9), OK, "craft: it works")
	expect_equal([wood, items.size()], [2, 10], "craft: wood and items afterwards")
	expect_equal(_message(OK), "You made a chair.", "craft: message for OK")
	_finished += 1


## REQ-12, REQ-14: the lines of the class page, and numbers that are no error.
func _test_error_base() -> void:
	expect_equal(error_base(ERR_FILE_DISK_FULL), ERR_FILE_CANT_WRITE, "error_base: a full disk")
	expect_equal(error_base(ERR_CANCELED), ERR_SKIP, "error_base: canceled")
	expect_equal(error_base(ERR_FULL), FAILED, "error_base: full")
	expect_equal(error_base(ERR_BUSY), ERR_BUSY, "error_base: a general error returns itself")
	for number: int in [-5, 49, 255, 256, 305]:
		expect_equal(error_base(number), FAILED, "error_base: %d is no error" % number)
	expect_equal(error_base(271), ERR_FILE_UNRECOGNIZED, "error_base: a specific error of a later engine")
	var successes: Array[int] = []
	for number: int in range(-300, 5000):
		if error_base(number) == OK:
			successes.append(number)
	expect_equal(successes, [OK] as Array[int], "error_base: only OK gives OK")
	expect_equal(error_string(-5), "(invalid error code)", "error_string: a number that is no error")
	_finished += 1


## REQ-10, REQ-11.
func _test_setting() -> void:
	var revert: Variant = ProjectSettings.property_get_revert(SETTING)
	expect(revert is bool and not revert, "setting: off in a project that does not have it")
	ProjectSettings.set_setting(SETTING, not _on)
	expect_equal(_open_error(FOLDER, FileAccess.READ), _exact(ERR_FILE_IS_DIRECTORY, ERR_FILE_CANT_OPEN), "setting: a change counts from the next start")
	ProjectSettings.set_setting(SETTING, _on)
	_finished += 1


## REQ-2, REQ-3, REQ-4, REQ-19.
func _test_open() -> void:
	expect_equal(_open_error(FOLDER, FileAccess.READ), _exact(ERR_FILE_IS_DIRECTORY, ERR_FILE_CANT_OPEN), "open: read a folder")
	expect_equal(_open_error(FOLDER, FileAccess.WRITE), _exact(ERR_FILE_IS_DIRECTORY, ERR_FILE_CANT_OPEN), "open: write a folder")
	expect_equal(_open_error(DIR + "/missing.txt", FileAccess.READ), ERR_FILE_NOT_FOUND, "open: a missing file, as before")

	_write(PROTECTED, "text")
	_protect(true)
	var error: Error = _open_error(PROTECTED, FileAccess.READ_WRITE)
	if error == OK:
		print("  SKIP  open: a protected file (this user may write to every file)")
	else:
		expect_equal(error, _exact(ERR_FILE_NO_PERMISSION, ERR_FILE_CANT_OPEN), "open: a protected file")
	_protect(false)

	if _windows:
		# Windows holds the file of a running program. Nothing is written.
		expect_equal(_open_error(OS.get_executable_path(), FileAccess.READ_WRITE), _exact(ERR_FILE_ALREADY_IN_USE, ERR_FILE_CANT_OPEN), "open: a file in use")
	else:
		var holder: FileAccess = FileAccess.open(PROTECTED, FileAccess.READ_WRITE)
		expect(holder != null, "open: the first program opens the file")
		expect_equal(_open_error(PROTECTED, FileAccess.READ_WRITE), OK, "open: other systems let a second one in")
	_finished += 1


## REQ-6.
func _test_remove() -> void:
	_write(FOLDER + "/content.txt", "text")
	expect_equal(DirAccess.remove_absolute(FOLDER), _exact(ERR_DIRECTORY_NOT_EMPTY, FAILED), "remove: a folder with content")
	expect_equal(DirAccess.remove_absolute(FOLDER + "/missing"), _exact(ERR_FILE_NOT_FOUND, FAILED), "remove: nothing there")
	# Elsewhere the permission of the folder counts, not the one of the file.
	if _windows:
		_protect(true)
		expect_equal(DirAccess.remove_absolute(PROTECTED), _exact(ERR_FILE_NO_PERMISSION, FAILED), "remove: a protected file")
		_protect(false)
	_finished += 1


## REQ-5.
func _test_newer_version() -> void:
	_write(DIR + "/new.tres", "[gd_resource type=\"Resource\" format=999]\n\n[resource]\n")
	ResourceSaver.save(Resource.new(), DIR + "/new.res")
	var pack: PCKPackage = PCKPackage.new()
	pack.add_file_from_buffer("res://a.txt", "Alpha".to_utf8_buffer())
	expect_equal(PCKPackageServer.build(pack, DIR + "/new.pck"), OK, "newer version: build a pack")
	# Where the number of the format stands.
	var positions: Dictionary[String, int] = {"new.res": 20, "new.pck": 4}
	for file_name: String in positions:
		var file: FileAccess = FileAccess.open(DIR.path_join(file_name), FileAccess.READ_WRITE)
		file.seek(positions[file_name])
		file.store_32(999)
		file.close()
	expect_equal(_load_error("new.tres"), _exact(ERR_TOO_NEW, ERR_FILE_UNRECOGNIZED), "newer version: .tres")
	expect_equal(_load_error("new.res"), _exact(ERR_TOO_NEW, ERR_FILE_EOF), "newer version: .res")
	expect_equal(_load_error("new.pck"), _exact(ERR_TOO_NEW, ERR_FILE_UNRECOGNIZED), "newer version: .pck")

	_write(DIR + "/broken.tres", "[gd_resource type=\"Resource\" format=3]\n\n[resource\nbroken")
	var broken: Error = _load_error("broken.tres")
	expect(broken != OK and broken != ERR_TOO_NEW, "newer version: a broken file is not a newer one")
	_finished += 1


## REQ-7, and step 8 of the guide. Port 0 lets the system choose a free one.
func _test_ports() -> void:
	if not HTTPServer.is_available():
		print("  SKIP  ports (no servers on this platform)")
		_finished += 1
		return
	var tcp: TCPServer = TCPServer.new()
	expect_equal(tcp.listen(0, "127.0.0.1"), OK, "ports: TCP on a free port")
	var port: int = tcp.get_local_port()
	expect_equal(TCPServer.new().listen(port, "127.0.0.1"), _exact(ERR_PORT_IN_USE, ERR_ALREADY_IN_USE), "ports: TCPServer on a taken port")
	expect_equal(HTTPServer.new().listen(port, "127.0.0.1"), _exact(ERR_PORT_IN_USE, ERR_ALREADY_IN_USE), "ports: HTTPServer on a taken port")
	var socket: WebSocketMultiplayerPeer = WebSocketMultiplayerPeer.new()
	expect_equal(_quietly(func() -> Error: return socket.create_server(port, "127.0.0.1")), _exact(ERR_PORT_IN_USE, ERR_ALREADY_IN_USE), "ports: WebSocketMultiplayerPeer on a taken port")
	tcp.stop()

	# Two servers of UDPServer may share a port on Linux, so a peer holds it.
	var udp: PacketPeerUDP = PacketPeerUDP.new()
	expect_equal(udp.bind(0, "127.0.0.1"), OK, "ports: UDP on a free port")
	port = udp.get_local_port()
	expect_equal(UDPServer.new().listen(port, "127.0.0.1"), _exact(ERR_PORT_IN_USE, ERR_UNAVAILABLE), "ports: UDPServer on a taken port")
	expect_equal(PacketPeerUDP.new().bind(port, "127.0.0.1"), _exact(ERR_PORT_IN_USE, ERR_UNAVAILABLE), "ports: PacketPeerUDP on a taken port")
	udp.close()

	var enet: ENetMultiplayerPeer = ENetMultiplayerPeer.new()
	expect_equal(enet.create_server(0), OK, "ports: ENet on a free port")
	port = enet.host.get_local_port()
	var peer: ENetMultiplayerPeer = ENetMultiplayerPeer.new()
	expect_equal(_quietly(func() -> Error: return peer.create_server(port)), _exact(ERR_PORT_IN_USE, ERR_CANT_CREATE), "ports: ENetMultiplayerPeer on a taken port")
	var connection: ENetConnection = ENetConnection.new()
	expect_equal(_quietly(func() -> Error: return connection.create_host_bound("*", port)), _exact(ERR_PORT_IN_USE, ERR_CANT_CREATE), "ports: ENetConnection on a taken port")
	# With the setting off nothing tells the loop that the port is taken.
	if _on:
		var next: int = port
		while next < port + 10 and _quietly(func() -> Error: return peer.create_server(next)) == ERR_PORT_IN_USE:
			next += 1
		expect(next > port and peer.get_connection_status() == MultiplayerPeer.CONNECTION_CONNECTED, "ports: the loop of the guide ends on a free port")
		peer.close()
	enet.close()
	_finished += 1


## REQ-8. With the setting off, .tres gives another error than .res.
func _test_save() -> void:
	var before: Dictionary[String, Error] = {"tres": ERR_CANT_OPEN, "res": ERR_FILE_CANT_OPEN}
	for extension: String in before:
		var path: String = DIR + "/save." + extension
		DirAccess.make_dir_recursive_absolute(path)
		var expected: Error = _exact(ERR_FILE_IS_DIRECTORY, before[extension])
		expect_equal(_quietly(func() -> Error: return ResourceSaver.save(Resource.new(), path)), expected, "save: .%s onto a folder, save()" % extension)
		expect_equal(_quietly(func() -> Error: return ResourceSaver.save_result(Resource.new(), path).error), expected, "save: .%s onto a folder, save_result()" % extension)
	_finished += 1


## REQ-24. The first request may be finished already, so the second one is canceled.
## Without threads (a web export built without them) a save is over when the call returns: cancel() does nothing then.
func _test_canceled_save() -> void:
	var first: SaveRequest = ResourceSaver.save_threaded_request(Resource.new(), DIR + "/canceled.res")
	var second: SaveRequest = ResourceSaver.save_threaded_request(Resource.new(), DIR + "/canceled.res")
	second.cancel()
	if OS.has_feature("threads"):
		expect_equal(second.result.error, _exact(ERR_CANCELED, ERR_SKIP), "canceled: SaveRequest")
	else:
		expect_equal([second.state, second.result.error, FileAccess.file_exists(DIR + "/canceled.res")], [SaveRequest.STATE_FINISHED, OK, true], "canceled: SaveRequest without threads is saved already")
	await _wait_until(func() -> bool: return first.state != SaveRequest.STATE_RUNNING)
	expect_equal(first.state, SaveRequest.STATE_FINISHED, "canceled: the first save ends")
	_finished += 1


## REQ-24.
func _test_canceled_table() -> void:
	_write(DIR + "/rows.csv", "name,hp\nOrc,1\n")
	var table: DataTableContainer = DataTableContainer.new()
	add_child(table)
	var errors: Array[int] = []
	table.load_finished.connect(func(error: int) -> void: errors.append(error))
	expect_equal(table.load_table(DIR + "/rows.csv"), OK, "canceled: load_table() starts")
	table.cancel_load()
	await _wait_until(func() -> bool: return not errors.is_empty())
	expect_equal(errors, [_exact(ERR_CANCELED, ERR_SKIP)] as Array[int], "canceled: DataTableContainer")
	table.queue_free()
	_finished += 1


## REQ-24: a canceled request, and one that ended before the screen opened.
func _test_transition_screen() -> void:
	var node: Node = Node.new()
	var next: PackedScene = PackedScene.new()
	next.pack(node)
	node.free()
	ResourceSaver.save(next, DIR + "/next.tscn")

	for canceled: bool in [true, false]:
		var screen: TransitionScreen = TransitionScreen.new()
		screen.next_scene = DIR + "/next.tscn"
		screen.fade_in_duration = 0.0
		screen.fade_out_duration = 0.0
		var request: LoadRequest = screen.get_load_progress()
		var step: LoadRequest = request.add_custom(&"server")
		if canceled:
			request.cancel()
		else:
			request.start()
			step.finish()
			await _wait_until(func() -> bool: return not request.is_running())
		var errors: Array[int] = []
		screen.load_failed.connect(func(error: Error) -> void: errors.append(error))
		var id: int = screen.get_instance_id()
		# The screen reports the error over several frames, then it frees itself.
		Engine.print_error_messages = false
		get_tree().root.add_child(screen)
		await _wait_until(func() -> bool: return not is_instance_id_valid(id))
		Engine.print_error_messages = true
		if canceled:
			expect_equal(errors, [_exact(ERR_CANCELED, ERR_SKIP)] as Array[int], "canceled: TransitionScreen")
		else:
			expect_equal(errors, [_exact(ERR_NOT_STARTED, ERR_SKIP)] as Array[int], "not started: TransitionScreen")
	expect(is_inside_tree(), "canceled: the current scene stays")
	_finished += 1


## REQ-25.
func _test_http_server() -> void:
	if not HTTPServer.is_available():
		print("  SKIP  HTTPServer (no servers on this platform)")
		_finished += 1
		return
	var server: HTTPServer = HTTPServer.new()
	expect_equal(server.listen(0), OK, "HTTPServer: listen() on a free port")
	expect_equal(_quietly(func() -> Error: return server.listen(0)), _exact(ERR_ALREADY_RUNNING, ERR_ALREADY_IN_USE), "HTTPServer: listen() twice")

	var responses: Array[HTTPServerResponse] = []
	server.add_route(HTTPClient.METHOD_GET, "/", func(_request: HTTPServerRequest, response: HTTPServerResponse) -> void: responses.append(response))
	# Without its client, the server would close the connection.
	var clients: Array[StreamPeerTCP] = []
	for count: int in [1, 2]:
		var client: StreamPeerTCP = StreamPeerTCP.new()
		clients.append(client)
		client.connect_to_host("127.0.0.1", server.get_local_port())
		await _wait_until(func() -> bool: return client.poll() != OK or client.get_status() != StreamPeerTCP.STATUS_CONNECTING)
		client.put_data("GET / HTTP/1.1\r\nHost: localhost\r\n\r\n".to_utf8_buffer())
		await _wait_until(func() -> bool: return responses.size() == count)
	if expect_equal(responses.size(), 2, "HTTPServer: two requests wait for their answer"):
		expect_equal(responses[0].send_text(200, "text"), OK, "HTTPServer: the first answer")
		expect_equal(responses[0].send_text(200, "text"), _exact(ERR_ALREADY_DONE, ERR_UNAVAILABLE), "HTTPServer: send_text() after the answer")
		expect_equal(_quietly(func() -> Error: return responses[0].set_header("X-Test", "1")), _exact(ERR_ALREADY_DONE, ERR_ALREADY_IN_USE), "HTTPServer: set_header() after the answer")
		server.stop()
		expect_equal(responses[1].send_text(200, "text"), _exact(ERR_CLOSED, ERR_UNAVAILABLE), "HTTPServer: send_text() after stop()")
	server.stop()
	_finished += 1


## REQ-25.
func _test_database() -> void:
	var db: SQLiteDatabase = SQLiteDatabase.new()
	expect_equal(db.open(DIR + "/items.db"), OK, "database: open a new one")
	expect_equal(db.execute("CREATE TABLE items (id INTEGER)"), OK, "database: create a table")
	db.close()
	expect_equal(db.open(DIR + "/items.db", SQLiteDatabase.OPEN_MODE_READ_ONLY), OK, "database: open it read-only")
	expect_equal(_quietly(func() -> Error: return SQLiteSerializer.serialize_to_table(db, "items", [{"id": 1}])), _exact(ERR_READ_ONLY, ERR_FILE_CANT_WRITE), "database: write to a read-only one")
	db.close()
	_finished += 1


## REQ-1, REQ-8.
func _test_full_disk() -> void:
	var folder: String = OS.get_environment("GODOT_TEST_FULL_DISK")
	if folder.is_empty():
		print("  SKIP  full disk (GODOT_TEST_FULL_DISK is not set)")
		_finished += 1
		return
	# Random bytes stay large when they are compressed.
	var data: PackedByteArray = Crypto.new().generate_random_bytes(8 * 1024 * 1024)
	var path: String = folder.path_join("specific_errors.bin")
	var file: FileAccess = FileAccess.open(path, FileAccess.WRITE)
	if expect(file != null, "full disk: the file opens"):
		file.store_buffer(data)
		file.flush()
		expect_equal(file.get_error(), _exact(ERR_FILE_DISK_FULL, ERR_FILE_CANT_WRITE), "full disk: FileAccess after flush()")
		file.close()
	DirAccess.remove_absolute(path)

	var resource: Resource = Resource.new()
	resource.set_meta("data", data)
	for extension: String in ["tres", "res"]:
		path = folder.path_join("specific_errors." + extension)
		expect_equal(_quietly(func() -> Error: return ResourceSaver.save(resource, path)), _exact(ERR_FILE_DISK_FULL, ERR_CANT_CREATE), "full disk: ResourceSaver.save(), .%s" % extension)
		DirAccess.remove_absolute(path)
	for flags: ResourceSaver.SaverFlags in [ResourceSaver.FLAG_NONE, ResourceSaver.FLAG_COMPRESS]:
		var request: SaveRequest = ResourceSaver.save_threaded_request(resource, path, flags)
		await _wait_until(func() -> bool: return request.state != SaveRequest.STATE_RUNNING)
		expect_equal(request.result.error, _exact(ERR_FILE_DISK_FULL, ERR_FILE_CANT_WRITE), "full disk: SaveRequest, %s" % ("plain" if flags == ResourceSaver.FLAG_NONE else "compressed"))
		DirAccess.remove_absolute(path)
	_finished += 1


## REQ-17: the class exists only with the extension, so its name stands nowhere as a type.
func _test_extension() -> void:
	if not FileAccess.file_exists("res://native/specific_errors.gdextension"):
		print("  SKIP  CraftingErrors (GDExtension not built, see native/README.md)")
		_finished += 1
		return
	if expect(ClassDB.class_exists(&"CraftingErrors"), "CraftingErrors: the built GDExtension is loaded and registers the class"):
		var crafting: RefCounted = ClassDB.instantiate(&"CraftingErrors")
		crafting.setup(false, 5, 0)
		expect_equal(crafting.craft_item(), ERR_LOCKED, "CraftingErrors: the recipe is locked")
		crafting.setup(true, 2, 0)
		expect_equal(crafting.craft_item(), ERR_NOT_ENOUGH, "CraftingErrors: not enough wood")
		crafting.setup(true, 5, 10)
		expect_equal(crafting.craft_item(), ERR_FULL, "CraftingErrors: the inventory is full")
		crafting.setup(true, 5, 9)
		expect_equal(crafting.craft_item(), OK, "CraftingErrors: it works")
		expect_equal(crafting.general_error(ERR_FILE_DISK_FULL), ERR_FILE_CANT_WRITE, "CraftingErrors: the general error from the low 8 bits")
	_finished += 1


## The error that a function of the engine must give: `specific` with the setting on, `before` with it off.
func _exact(specific: Error, before: Error) -> Error:
	return specific if _on else before


func _own(error: Error) -> Error:
	return error


## craft_item() of the guide.
func craft_item() -> Error:
	if not recipe_unlocked:
		return ERR_LOCKED
	if wood < 3:
		return ERR_NOT_ENOUGH
	if items.size() >= 10:
		return ERR_FULL
	wood -= 3
	items.append("chair")
	return OK


func _craft(unlocked: bool, wood_count: int, item_count: int) -> Error:
	recipe_unlocked = unlocked
	wood = wood_count
	items.resize(item_count)
	return craft_item()


## The caller of the guide.
func _message(error: Error) -> String:
	match error:
		OK:
			return "You made a chair."
		ERR_LOCKED:
			return "You do not know this recipe yet."
		ERR_NOT_ENOUGH:
			return "You need 3 wood."
		ERR_FULL:
			return "Your inventory is full."
		_:
			return "That did not work."


func _open_error(path: String, mode: FileAccess.ModeFlags) -> Error:
	var file: FileAccess = FileAccess.open(path, mode)
	return OK if file != null else FileAccess.get_open_error()


func _load_error(file_name: String) -> Error:
	return _quietly(func() -> Error: return ResourceLoader.load_result(DIR.path_join(file_name)).error)


func _write(path: String, text: String) -> void:
	var file: FileAccess = FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


func _protect(enabled: bool) -> void:
	if _windows:
		FileAccess.set_read_only_attribute(PROTECTED, enabled)
	else:
		FileAccess.set_unix_permissions(PROTECTED, FileAccess.UNIX_READ_OWNER if enabled else FileAccess.UNIX_READ_OWNER | FileAccess.UNIX_WRITE_OWNER)


## With everything in it. A run that was stopped can leave the protected file.
func _remove_folder(path: String) -> void:
	if not DirAccess.dir_exists_absolute(path):
		return
	if FileAccess.file_exists(PROTECTED):
		_protect(false)
	for file_name: String in DirAccess.get_files_at(path):
		DirAccess.remove_absolute(path.path_join(file_name))
	for folder_name: String in DirAccess.get_directories_at(path):
		_remove_folder(path.path_join(folder_name))
	DirAccess.remove_absolute(path)


## Ends after ten seconds at the latest, then the next check fails.
func _wait_until(condition: Callable) -> void:
	var end: int = Time.get_ticks_msec() + 10000
	while not condition.call() and Time.get_ticks_msec() < end:
		await get_tree().process_frame


## For a call that reports an error on purpose. FAIL lines are errors too, so they are on again right after it.
func _quietly(action: Callable) -> Variant:
	Engine.print_error_messages = false
	var result: Variant = action.call()
	Engine.print_error_messages = true
	return result
