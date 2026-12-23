#include "battle_queue.h"

#include <godot_cpp/core/class_db.hpp>

void BattleQueue::_bind_methods() {
	ClassDB::bind_method(D_METHOD("add_to_gate", "name"), &BattleQueue::add_to_gate);
	ClassDB::bind_method(D_METHOD("let_one_in"), &BattleQueue::let_one_in);
	ClassDB::bind_method(D_METHOD("add_unit", "unit", "time"), &BattleQueue::add_unit);
	ClassDB::bind_method(D_METHOD("next_turn"), &BattleQueue::next_turn);
}

void BattleQueue::add_to_gate(const String &p_name) {
	gate.enqueue(p_name);
}

// Returns the name of the one who comes in, "" if nobody waits.
String BattleQueue::let_one_in() {
	if (gate.is_empty()) {
		return String(); // Nobody waits.
	}
	return gate.dequeue();
}

// The time is int64_t for every entry: arrays compare their first element, and whole and decimal numbers mixed there sort wrongly.
void BattleQueue::add_unit(Object *p_unit, int64_t p_time) {
	turns.enqueue_by_priority(Array::make(p_time, p_unit));
}

void BattleQueue::next_turn() {
	if (turns.is_empty()) {
		return; // The battle is over.
	}
	// Holds the reference of the unit until it is back in the priority queue.
	const Array turn = turns.dequeue_by_priority(); // The smallest time.
	Object *unit = turn[1].get_validated_object();
	if (unit == nullptr) {
		return; // The unit was freed.
	}
	unit->call("attack");
	const int64_t time = turn[0];
	const int64_t delay = unit->get("delay");
	turns.enqueue_by_priority(Array::make(time + delay, unit)); // Back with a later time.
}
