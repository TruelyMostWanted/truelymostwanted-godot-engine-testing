#pragma once

#include <godot_cpp/classes/event_server.hpp>
#include <godot_cpp/classes/node.hpp>
#include <godot_cpp/variant/callable_method_pointer.hpp>

using namespace godot;

// The enemy of the guide Broadcast Events, written in C++. It also listens, to show that C++ can do both.
class Enemy : public Node {
	GDCLASS(Enemy, Node)

	String heard;

	void _on_enemy_defeated(Object *p_sender, const StringName &p_event, int p_payload);

protected:
	static void _bind_methods();

public:
	void die();
	void listen();
	String take_heard();
};
