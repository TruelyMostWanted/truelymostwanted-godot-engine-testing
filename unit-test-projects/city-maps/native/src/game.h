#pragma once

#include <godot_cpp/classes/node2d.hpp>
#include <godot_cpp/classes/ref_counted.hpp>
#include <godot_cpp/classes/resource.hpp>

using namespace godot;

// The class Game of the guide City Maps. The map classes are reached by name, see README.md.
class Game : public Node2D {
	GDCLASS(Game, Node2D)

	Node2D *city = nullptr;
	Node2D *van = nullptr;
	Ref<Resource> map;
	Ref<Resource> night;
	Ref<Resource> town;
	Ref<RefCounted> request;

protected:
	static void _bind_methods();

public:
	void _ready() override;
	void _process(double p_delta) override;

	void print_place_of_van();
	void mark_schools();
	void show_flood();
	void end_flood();
	void follow_dark_mode();
	void update_look();
	void make_houses_solid(const Vector2 &around, float distance);
	void open_map(const String &path);
	void show_town();
};
