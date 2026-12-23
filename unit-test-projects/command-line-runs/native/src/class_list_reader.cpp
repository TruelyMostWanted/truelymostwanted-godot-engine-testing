#include "class_list_reader.h"

#include <godot_cpp/classes/project_settings.hpp>
#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/variant/dictionary.hpp>
#include <godot_cpp/variant/typed_array.hpp>

using namespace godot;

PackedStringArray ClassListReader::read_lines() const {
	PackedStringArray lines;
	TypedArray<Dictionary> list = ProjectSettings::get_singleton()->get_global_class_list();
	for (int i = 0; i < list.size(); i++) {
		Dictionary entry = list[i];
		lines.push_back(String(entry["class"]) + " is in " + String(entry["path"]));
	}
	return lines;
}

void ClassListReader::_bind_methods() {
	ClassDB::bind_method(D_METHOD("read_lines"), &ClassListReader::read_lines);
}
