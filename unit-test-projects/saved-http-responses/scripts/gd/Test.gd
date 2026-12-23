extends FeatureTest
## Full API test of Saved HTTP Responses (HTTPResponse as a resource). Same tests as scripts/cs/Test.cs.
## No real network: a loopback TCPServer answers every request with a fixed response.

const TRES_PATH := "user://saved_http_responses_check.tres"
const RES_PATH := "user://saved_http_responses_check.res"
const BROKEN_PATH := "user://saved_http_responses_broken.tres"
const MISSING_PATH := "user://saved_http_responses_missing.tres"
const RESPONSE_BODY := "{\"ok\":true,\"items\":[1,2]}"
const MAX_FRAMES := 600

var _server := TCPServer.new()
var _peer: StreamPeerTCP
var _buffer := PackedByteArray()
var _port: int


func _run_tests() -> void:
	_test_new_response()
	_test_fill_from_script()
	_test_duplicate()
	_test_error_answers()
	_test_save_and_load()
	_test_load_again()
	_server.listen(0, "127.0.0.1")
	_port = _server.get_local_port()
	await _test_old_reading_calls()
	await _test_same_function()
	await _test_remove_secret_header()
	_server.stop()
	_test_missing_and_broken_file()
	for path in [TRES_PATH, RES_PATH, BROKEN_PATH]:
		DirAccess.remove_absolute(path)


func _test_new_response() -> void:
	var response := HTTPResponse.new()
	expect_equal(response.result, HTTPRequest.RESULT_SUCCESS, "a new response has RESULT_SUCCESS")
	expect_equal(response.status_code, 200, "a new response has status 200")
	expect_equal(response.headers, {}, "a new response has no headers")
	expect(response.raw_headers.is_empty(), "a new response has no header lines")
	expect(response.body.is_empty(), "a new response has an empty body")
	expect_equal(response.text, "", "a new response has an empty text")
	expect(response.target == null, "a new response has no target")
	expect(response.is_success(), "a new response is a success")
	expect(response.is_class("Resource"), "a response is a Resource")


func _test_fill_from_script() -> void:
	var response := HTTPResponse.new()
	response.result = HTTPRequest.RESULT_TIMEOUT
	response.status_code = 503
	response.raw_headers = ["Content-Type: text/plain"]
	response.text = "hello"
	expect_equal(response.result, HTTPRequest.RESULT_TIMEOUT, "result can be set")
	expect_equal(response.status_code, 503, "status_code can be set")
	expect_equal(response.raw_headers, PackedStringArray(["Content-Type: text/plain"]), "raw_headers can be set")
	expect_equal(response.headers, { "content-type": "text/plain" }, "headers follows raw_headers")
	expect_equal(response.text, "hello", "text can be set")
	expect_equal(response.body, "hello".to_utf8_buffer(), "body follows text")

	response.body = "hi".to_utf8_buffer()
	expect_equal(response.text, "hi", "text follows body")
	response.headers = { "X-Count": 3 }
	expect_equal(response.get_header("x-count"), "3", "headers can be set, a number becomes a text")
	response.set_header("Content-Type", "application/json")
	expect_equal(response.get_header("content-type"), "application/json", "set_header adds a header")
	response.remove_header("CONTENT-TYPE")
	expect_equal(response.get_header("Content-Type", "none"), "none", "remove_header removes a header without case")


func _test_duplicate() -> void:
	var response := HTTPResponse.new()
	response.status_code = 404
	response.text = "a"
	var copy: HTTPResponse = response.duplicate()
	copy.text = "b"
	expect(copy != response, "duplicate gives another object")
	expect_equal(copy.status_code, 404, "duplicate keeps the status")
	expect_equal(copy.text, "b", "the copy has its own text")
	expect_equal(response.text, "a", "the original keeps its text")


func _test_error_answers() -> void:
	_check_error_answer(HTTPRequest.RESULT_CANT_CONNECT, 0, "no connection")
	_check_error_answer(HTTPRequest.RESULT_TIMEOUT, 0, "time limit reached")
	_check_error_answer(HTTPRequest.RESULT_SUCCESS, 404, "404")
	_check_error_answer(HTTPRequest.RESULT_SUCCESS, 500, "500")


func _check_error_answer(result: HTTPRequest.Result, status_code: int, title: String) -> void:
	var response := HTTPResponse.new()
	response.result = result
	response.status_code = status_code
	expect(not response.is_success(), "%s is no success" % title)
	var loaded: HTTPResponse = _save_and_load(response, TRES_PATH)
	expect(not loaded.is_success(), "%s is no success after loading" % title)
	expect_equal(loaded.result, result, "%s keeps the result" % title)
	expect_equal(loaded.status_code, status_code, "%s keeps the status" % title)


func _test_save_and_load() -> void:
	var lines := PackedStringArray(["Content-Type: application/json", "Set-Cookie: a=1", "set-cookie: b=2"])
	var response := HTTPResponse.new()
	response.status_code = 201
	response.raw_headers = lines
	response.text = "{\"ok\":true}"
	for path in [TRES_PATH, RES_PATH]:
		var extension: String = path.get_extension()
		var loaded: HTTPResponse = _save_and_load(response, path)
		expect(ResourceLoader.exists(path), "%s: the file exists" % extension)
		expect_equal(loaded.result, HTTPRequest.RESULT_SUCCESS, "%s: the same result" % extension)
		expect_equal(loaded.status_code, 201, "%s: the same status" % extension)
		expect_equal(loaded.raw_headers, lines, "%s: the same header lines" % extension)
		expect_equal(loaded.get_header("Set-Cookie"), "a=1, b=2", "%s: repeated headers are joined" % extension)
		expect_equal(loaded.body, response.body, "%s: the same body" % extension)
		expect_equal(loaded.get_json()["ok"], true, "%s: the body is still JSON" % extension)


func _test_load_again() -> void:
	for path in [TRES_PATH, RES_PATH]:
		var extension: String = path.get_extension()
		var old_answer := HTTPResponse.new()
		old_answer.status_code = 404
		old_answer.raw_headers = ["X-Old: 1"]
		old_answer.text = "old"
		expect_equal(ResourceSaver.save(old_answer, path), OK, "%s: the old answer is saved" % extension)
		var cached: HTTPResponse = ResourceLoader.load(path)
		expect_equal(cached.status_code, 404, "%s: the old answer is loaded" % extension)
		expect_equal(ResourceSaver.save(HTTPResponse.new(), path), OK, "%s: the new answer is saved" % extension)
		var loaded: HTTPResponse = ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_REPLACE)
		expect(loaded == cached, "%s: CACHE_MODE_REPLACE updates the answer in memory" % extension)
		expect_equal(loaded.status_code, 200, "%s: the old status is gone" % extension)
		expect(loaded.raw_headers.is_empty(), "%s: the old headers are gone" % extension)
		expect_equal(loaded.text, "", "%s: the old body is gone" % extension)


func _test_old_reading_calls() -> void:
	var response: HTTPResponse = await _receive()
	expect_equal(response.result, HTTPRequest.RESULT_SUCCESS, "received: result")
	expect_equal(response.status_code, 200, "received: status_code")
	expect(response.is_success(), "received: is_success")
	expect_equal(response.get_header("X-Echo"), "yes", "received: get_header")
	expect_equal(response.get_header("X-Missing", "none"), "none", "received: get_header with a default")
	expect_equal(response.headers["x-echo"], "yes", "received: headers")
	expect(response.raw_headers.has("X-Echo: yes"), "received: raw_headers")
	expect_equal(response.get_text(), RESPONSE_BODY, "received: get_text")
	expect_equal(response.body, RESPONSE_BODY.to_utf8_buffer(), "received: body")
	expect_equal(response.get_json()["items"], [1.0, 2.0], "received: get_json")
	expect(response.target == null, "received: request() has no target")


func _test_same_function() -> void:
	var expected: String = "0 200 yes " + RESPONSE_BODY
	var received: HTTPResponse = await _receive()
	var loaded: HTTPResponse = _save_and_load(received, TRES_PATH)
	expect_equal(_describe(received), expected, "a function reads the received answer")
	expect_equal(_describe(loaded), expected, "the same function reads the loaded answer")
	expect_equal(received.get_class(), "HTTPResponse", "the received answer is an HTTPResponse")
	expect_equal(loaded.get_class(), "HTTPResponse", "the loaded answer is an HTTPResponse")


func _test_remove_secret_header() -> void:
	var response: HTTPResponse = await _receive()
	response.headers.erase("set-cookie")
	expect_equal(response.get_header("Set-Cookie"), "session=abc", "headers is a copy, erase() changes nothing")
	response.remove_header("Set-Cookie")
	expect_equal(response.get_header("Set-Cookie"), "", "remove_header removes the secret")
	expect_equal(ResourceSaver.save(response, TRES_PATH), OK, "the answer without the secret is saved")
	var file_text: String = FileAccess.get_file_as_string(TRES_PATH)
	expect(not file_text.contains("Set-Cookie"), "the file has no Set-Cookie")
	expect(not file_text.contains("session=abc"), "the file has no secret")
	expect(file_text.contains("X-Echo: yes"), "the file still has the other headers")


func _test_missing_and_broken_file() -> void:
	expect(not ResourceLoader.exists(MISSING_PATH), "the missing file does not exist")
	var file := FileAccess.open(BROKEN_PATH, FileAccess.WRITE)
	file.store_string("this is no resource")
	file.close()
	print("the next errors are expected (REQ-12)")
	var missing: Resource = ResourceLoader.load(MISSING_PATH, "", ResourceLoader.CACHE_MODE_IGNORE)
	var broken: Resource = ResourceLoader.load(BROKEN_PATH, "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(missing == null, "a missing file loads as null")
	expect(broken == null, "a broken file loads as null")


func _describe(response: HTTPResponse) -> String:
	return "%d %d %s %s" % [response.result, response.status_code, response.get_header("X-Echo"), response.get_text()]


func _save_and_load(response: HTTPResponse, path: String) -> HTTPResponse:
	expect_equal(ResourceSaver.save(response, path), OK, "save as .%s" % path.get_extension())
	return ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)


func _receive() -> HTTPResponse:
	var http := HTTPRequest.new()
	add_child(http)
	var responses: Array[HTTPResponse] = []
	http.response_received.connect(responses.append)
	http.request("http://127.0.0.1:%d/" % _port)
	var frames := 0
	while responses.is_empty() and frames < MAX_FRAMES:
		_poll_server()
		await get_tree().process_frame
		frames += 1
	http.queue_free()
	return responses[0]


## Accepts a connection, reads one request without a body and answers it with a fixed response.
func _poll_server() -> void:
	if _server.is_connection_available():
		_peer = _server.take_connection()
		_buffer.clear()
	if _peer == null:
		return
	_peer.poll()
	var available: int = _peer.get_available_bytes()
	if available > 0:
		_buffer.append_array(_peer.get_data(available)[1])
	if not _buffer.get_string_from_utf8().contains("\r\n\r\n"):
		return
	var lines := PackedStringArray([
		"HTTP/1.1 200 OK",
		"Content-Type: application/json",
		"X-Echo: yes",
		"Date: Fri, 18 Dec 2026 19:04:11 GMT",
		"Set-Cookie: session=abc",
		"Content-Length: %d" % RESPONSE_BODY.length(),
		"Connection: close",
		"",
		RESPONSE_BODY,
	])
	_peer.put_data("\r\n".join(lines).to_utf8_buffer())
	_buffer.clear()
	_peer = null
