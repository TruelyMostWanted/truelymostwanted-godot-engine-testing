#pragma once

#include <godot_cpp/classes/node.hpp>

using namespace godot;

// The start counter of the guide User-Data-Folder in C++: counts in user://save.txt how often the game was started.
class StartCounter : public Node {
	GDCLASS(StartCounter, Node)

protected:
	static void _bind_methods() {}

public:
	void _ready() override;
};
