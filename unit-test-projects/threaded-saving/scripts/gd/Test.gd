extends FeatureTest
## Full API test of Threaded Saving: every method, property, signal and enum. Same tests as scripts/cs/Test.cs.

const DIR := "user://threaded_saving_test"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	await _test_finished_formats()
	await _test_empty_path()
	await _test_failed_unrecognized()
	await _test_failed_null()
	await _test_failed_replace()
	await _test_cancel()
	await _test_supersede()
	_cleanup(DIR)


func _make_resource() -> Resource:
	var gradient := Gradient.new()
	gradient.add_point(0.5, Color.RED)
	return gradient


func _wait(request: SaveRequest) -> void:
	await get_tree().process_frame
	var frames := 0
	while request.state == SaveRequest.STATE_RUNNING and frames < 600:
		await get_tree().process_frame
		frames += 1


func _watch(request: SaveRequest) -> Dictionary:
	var counts := {"finished": 0, "failed": 0, "error": -1, "changed": 0}
	request.finished.connect(func(): counts.finished += 1)
	request.failed.connect(func(error: int): counts.failed += 1; counts.error = error)
	request.changed.connect(func(): counts.changed += 1)
	return counts


func _test_finished_formats() -> void:
	for ext in ["res", "tres"]:
		for flags in [0, ResourceSaver.FLAG_COMPRESS]:
			var label := "%s flags %d" % [ext, flags]
			var resource := _make_resource()
			var path := "%s/saved_%d.%s" % [DIR, flags, ext]
			var request := ResourceSaver.save_threaded_request(resource, path, flags)
			var counts := _watch(request)
			expect(request != null, "%s: request is returned" % label)
			expect_equal(request.path, path, "%s: path" % label)
			expect_equal(request.flags, flags, "%s: flags" % label)
			await _wait(request)
			expect_equal(request.state, SaveRequest.STATE_FINISHED, "%s: state finished" % label)
			expect_equal(counts.finished, 1, "%s: finished emitted once" % label)
			expect_equal(counts.failed, 0, "%s: failed not emitted" % label)
			expect_equal(request.progress, 1.0, "%s: progress 1.0" % label)
			expect(request.result != null and request.result.ok, "%s: result ok" % label)
			expect_equal(request.result.path, path, "%s: result path" % label)
			# Same path hash seeds scene unique ids: compare with save() to the same path.
			var saved_bytes := FileAccess.get_file_as_bytes(path)
			expect_equal(ResourceSaver.save(resource, path, flags), OK, "%s: save() to the same path" % label)
			expect_equal(saved_bytes, FileAccess.get_file_as_bytes(path), "%s: bytes identical to save()" % label)
			expect(not FileAccess.file_exists(path + ".tmp"), "%s: no tmp file" % label)
			expect(ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) is Gradient, "%s: loads" % label)


func _test_empty_path() -> void:
	var resource := _make_resource()
	var path := DIR + "/empty_path.res"
	resource.take_over_path(path)
	var request := ResourceSaver.save_threaded_request(resource)
	expect_equal(request.path, path, "empty path: uses resource_path")
	await _wait(request)
	expect_equal(request.state, SaveRequest.STATE_FINISHED, "empty path: finished")
	expect(FileAccess.file_exists(path), "empty path: file written")


func _test_failed_unrecognized() -> void:
	var request := ResourceSaver.save_threaded_request(_make_resource(), DIR + "/bad.xyz")
	var counts := _watch(request)
	await _wait(request)
	expect_equal(request.state, SaveRequest.STATE_FAILED, "unrecognized: state failed")
	expect_equal(counts.failed, 1, "unrecognized: failed emitted once")
	expect_equal(counts.finished, 0, "unrecognized: finished not emitted")
	expect_equal(counts.error, ERR_FILE_UNRECOGNIZED, "unrecognized: signal error")
	expect(request.result != null and not request.result.ok, "unrecognized: result not ok")
	expect_equal(request.result.error, ERR_FILE_UNRECOGNIZED, "unrecognized: result error")
	expect(not request.result.error_message.is_empty(), "unrecognized: error message")
	expect(not FileAccess.file_exists(DIR + "/bad.xyz.tmp"), "unrecognized: no tmp file")


func _test_failed_null() -> void:
	var request := ResourceSaver.save_threaded_request(null, DIR + "/null.res")
	expect(request != null, "null resource: request is returned")
	await _wait(request)
	expect_equal(request.state, SaveRequest.STATE_FAILED, "null resource: state failed")
	expect_equal(request.result.error, ERR_INVALID_PARAMETER, "null resource: result error")


func _test_failed_replace() -> void:
	var path := DIR + "/folder_target.res"
	DirAccess.make_dir_recursive_absolute(path)
	var request := ResourceSaver.save_threaded_request(_make_resource(), path)
	var counts := _watch(request)
	await _wait(request)
	expect_equal(request.state, SaveRequest.STATE_FAILED, "replace: state failed")
	expect_equal(counts.failed, 1, "replace: failed emitted")
	expect(request.result.error_message.contains(".tmp"), "replace: message names the kept tmp file")
	expect(DirAccess.dir_exists_absolute(path), "replace: target untouched")
	DirAccess.remove_absolute(path + ".tmp")


func _test_cancel() -> void:
	var path := DIR + "/canceled.res"
	var request := ResourceSaver.save_threaded_request(_make_resource(), path)
	var counts := _watch(request)
	request.cancel()
	await _wait(request)
	for i in 5:
		await get_tree().process_frame
	expect(request.state in [SaveRequest.STATE_CANCELED, SaveRequest.STATE_FINISHED], "cancel: ended")
	if request.state == SaveRequest.STATE_CANCELED:
		expect_equal(counts.finished + counts.failed, 0, "cancel: no signal")
		expect_equal(request.result.error, ERR_SKIP, "cancel: result is ERR_SKIP")
		expect(not FileAccess.file_exists(path), "cancel: no file")
	expect(not FileAccess.file_exists(path + ".tmp"), "cancel: no tmp file")
	expect_equal(SaveRequest.STATE_RUNNING, 0, "enum STATE_RUNNING")
	expect_equal(SaveRequest.STATE_FINISHED, 1, "enum STATE_FINISHED")
	expect_equal(SaveRequest.STATE_FAILED, 2, "enum STATE_FAILED")
	expect_equal(SaveRequest.STATE_CANCELED, 3, "enum STATE_CANCELED")


func _test_supersede() -> void:
	var path := DIR + "/supersede.res"
	# Only a waiting request is superseded: the first save is large, so it still runs when the others come.
	var large := _make_resource()
	var data := PackedByteArray()
	data.resize(32 * 1024 * 1024)
	large.set_meta("data", data)
	var r1 := ResourceSaver.save_threaded_request(large, path)
	var r2 := ResourceSaver.save_threaded_request(_make_resource(), path)
	var r3 := ResourceSaver.save_threaded_request(_make_resource(), path)
	var c2 := _watch(r2)
	await _wait(r1)
	await _wait(r3)
	expect_equal(r1.state, SaveRequest.STATE_FINISHED, "supersede: first finished")
	expect_equal(r2.state, SaveRequest.STATE_CANCELED, "supersede: waiting request canceled")
	expect_equal(c2.finished + c2.failed, 0, "supersede: canceled emits no signal")
	expect_equal(r3.state, SaveRequest.STATE_FINISHED, "supersede: newest finished")
	expect(FileAccess.file_exists(path), "supersede: file written")


func _cleanup(dir: String) -> void:
	for entry in DirAccess.get_files_at(dir):
		DirAccess.remove_absolute(dir + "/" + entry)
	for entry in DirAccess.get_directories_at(dir):
		DirAccess.remove_absolute(dir + "/" + entry)
	DirAccess.remove_absolute(dir)
