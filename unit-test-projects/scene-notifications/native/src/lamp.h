#pragma once

#include <godot_cpp/classes/engine.hpp>
#include <godot_cpp/classes/point_light2d.hpp>
#include <godot_cpp/variant/string_name.hpp>

using namespace godot;

// The numbers of the guide scene-notifications (step 1), written in C++.
struct VillageNotifications {
	static Object *server() { return Engine::get_singleton()->get_singleton("SceneNotificationServer"); }
	static int get(const StringName &name) { return server()->call("register_notification", name); }
	static int day() {
		static const int number = get("village/day");
		return number;
	}
	static int night() {
		static const int number = get("village/night");
		return number;
	}
};

// The lamp of the guide (step 2). It also sends, to show that C++ can do both.
class Lamp : public PointLight2D {
	GDCLASS(Lamp, PointLight2D)

protected:
	static void _bind_methods();
	void _notification(int p_what);

public:
	int tell_night(Node *p_root);
};
