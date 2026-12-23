#pragma once

#include <godot_cpp/classes/ref_counted.hpp>
#include <godot_cpp/variant/typed_array.hpp>

using namespace godot;

// The waiting line and the turn order of the guide array-queues-and-heaps (steps 1 and 2), written in C++.
class BattleQueue : public RefCounted {
	GDCLASS(BattleQueue, RefCounted)

	TypedArray<String> gate; // Waiting line, the first one is at index 0.
	TypedArray<Array> turns; // Priority queue of [time, unit].

protected:
	static void _bind_methods();

public:
	void add_to_gate(const String &p_name);
	String let_one_in();
	void add_unit(Object *p_unit, int64_t p_time);
	void next_turn();
};
