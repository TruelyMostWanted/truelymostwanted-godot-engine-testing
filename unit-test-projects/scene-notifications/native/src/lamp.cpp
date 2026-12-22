#include "lamp.h"

#include <godot_cpp/core/class_db.hpp>

void Lamp::_bind_methods() {
	ClassDB::bind_method(D_METHOD("tell_night", "root"), &Lamp::tell_night);
}

void Lamp::_notification(int p_what) {
	if (p_what == VillageNotifications::night()) {
		set_enabled(true);
	} else if (p_what == VillageNotifications::day()) {
		set_enabled(false);
	}
}

// Returns how many nodes were chosen.
int Lamp::tell_night(Node *p_root) {
	return VillageNotifications::server()->call("send_to_subtree", p_root, VillageNotifications::night());
}
