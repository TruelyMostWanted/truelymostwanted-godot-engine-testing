#pragma once

#include <godot_cpp/classes/node.hpp>

using namespace godot;

// The cutscene of the guide controlling-all-audio-players (step 1), written in C++.
class SilentCutscene : public Node {
	GDCLASS(SilentCutscene, Node)

protected:
	static void _bind_methods();

public:
	void start();
};
