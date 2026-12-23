#pragma once

#include <godot_cpp/classes/ref_counted.hpp>
#include <godot_cpp/variant/packed_string_array.hpp>

namespace godot {

// Step 5 of the guide Command-Line-Runs in C++: the list of global classes, one line per class.
class ClassListReader : public RefCounted {
	GDCLASS(ClassListReader, RefCounted)

protected:
	static void _bind_methods();

public:
	PackedStringArray read_lines() const;
};

} // namespace godot
