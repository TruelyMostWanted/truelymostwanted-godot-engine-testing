extends SceneTree
## The small game of the test: makes every read that was silent before #948 and prints each result as one JSON line.
## ReadFiles.cs makes the same reads in C#. Every call reads its own path, because each path is reported once. Started with [code]-s[/code], the mode follows after [code]--[/code]:
## [code]reads[/code], [code]none[/code] (reads nothing), [code]load[/code] (one missing resource) or the path of an extra pack to load before the reads.

const PASSWORD := "secret"


func _initialize() -> void:
	var mode: String = OS.get_cmdline_user_args()[0]
	if mode == "none":
		quit()
		return
	if mode == "load":
		print("LOADED ", load("res://missing_resource.tres") != null)
		quit()
		return
	if mode != "reads":
		print("PACK ", ProjectSettings.load_resource_pack(mode))
	var results: Dictionary[String, String] = {}
	_read_files(results)
	_read_settings(results)
	_read_other_reasons(results)
	_read_quiet(results)
	print("RESULTS ", JSON.stringify(results))
	quit()


func _path(call_name: String) -> String:
	return "res://missing/%s.txt" % call_name


## What a script sees: the value and the error code.
func _opened(file: FileAccess) -> String:
	return "%s, %d" % ["null" if file == null else "file", FileAccess.get_open_error()]


func _read_files(results: Dictionary[String, String]) -> void:
	var key := PackedByteArray()
	key.resize(32)
	results["open"] = _opened(FileAccess.open(_path("open"), FileAccess.READ))
	results["open_encrypted"] = _opened(FileAccess.open_encrypted(_path("open_encrypted"), FileAccess.READ, key))
	results["open_encrypted_with_pass"] = _opened(FileAccess.open_encrypted_with_pass(_path("open_encrypted_with_pass"), FileAccess.READ, PASSWORD))
	results["open_compressed"] = _opened(FileAccess.open_compressed(_path("open_compressed"), FileAccess.READ))
	var text: String = FileAccess.get_file_as_string(_path("get_file_as_string"))
	results["get_file_as_string"] = "%d, %d" % [text.length(), FileAccess.get_open_error()]
	var bytes: PackedByteArray = FileAccess.get_file_as_bytes(_path("get_file_as_bytes"))
	results["get_file_as_bytes"] = "%d, %d" % [bytes.size(), FileAccess.get_open_error()]
	results["get_md5"] = FileAccess.get_md5(_path("get_md5"))
	results["get_sha256"] = FileAccess.get_sha256(_path("get_sha256"))


func _read_settings(results: Dictionary[String, String]) -> void:
	var key := PackedByteArray()
	key.resize(32)
	var config := ConfigFile.new()
	results["load"] = str(config.load(_path("load")))
	results["load_encrypted"] = str(config.load_encrypted(_path("load_encrypted"), key))
	results["load_encrypted_pass"] = str(config.load_encrypted_pass(_path("load_encrypted_pass"), PASSWORD))


func _read_other_reasons(results: Dictionary[String, String]) -> void:
	results["intro"] = FileAccess.get_file_as_string("res://docs/intro.txt").strip_edges()
	results["spelling"] = _opened(FileAccess.open("res://docs/Intro.txt", FileAccess.READ))
	results["converted"] = _opened(FileAccess.open("res://icon.png", FileAccess.READ))
	var dir: DirAccess = DirAccess.open("res://data")
	results["folder"] = "%s, %d" % ["null" if dir == null else "folder", DirAccess.get_open_error()]
	for i: int in 100:
		results["credits"] = _opened(FileAccess.open("res://credits.txt", FileAccess.READ))


func _read_quiet(results: Dictionary[String, String]) -> void:
	results["file_exists"] = str(FileAccess.file_exists("res://quiet/file_exists.txt"))
	results["dir_exists"] = str(DirAccess.dir_exists_absolute("res://quiet"))
	results["user"] = _opened(FileAccess.open("user://quiet/save.dat", FileAccess.READ))
	results["write"] = "null" if FileAccess.open("res://quiet/write.txt", FileAccess.WRITE) == null else "file"
