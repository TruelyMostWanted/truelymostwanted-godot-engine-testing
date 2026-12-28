#include "user_folder.h"

#include <godot_cpp/classes/file_access.hpp>
#include <godot_cpp/classes/os.hpp>
#include <godot_cpp/variant/utility_functions.hpp>

void StartCounter::_ready() {
	int64_t count = 0;
	if (FileAccess::file_exists("user://save.txt")) {
		count = FileAccess::get_file_as_string("user://save.txt").to_int();
	}
	count++;
	Ref<FileAccess> file = FileAccess::open("user://save.txt", FileAccess::WRITE);
	file->store_string(String::num_int64(count));
	UtilityFunctions::print("Start number ", count, " in ", OS::get_singleton()->get_user_data_dir());
}
