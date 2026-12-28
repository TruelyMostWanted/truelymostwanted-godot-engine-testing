#include "game.h"

#include <godot_cpp/classes/class_db_singleton.hpp>
#include <godot_cpp/classes/collision_polygon2d.hpp>
#include <godot_cpp/classes/control.hpp>
#include <godot_cpp/classes/engine.hpp>
#include <godot_cpp/classes/label.hpp>
#include <godot_cpp/classes/resource_loader.hpp>
#include <godot_cpp/classes/static_body2d.hpp>
#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/variant/callable_method_pointer.hpp>
#include <godot_cpp/variant/utility_functions.hpp>

static constexpr int WATER = 8; // COLOR_CATEGORY_WATER
static constexpr int RIVERS = 9; // COLOR_CATEGORY_RIVERS

// Step 4: start at a real place.
void Game::_ready() {
	city = get_node<Node2D>("City");
	van = get_node<Node2D>("Van");
	map = city->get("map");
	Vector2 town_hall = map->call("get_position", 47.0, 9.0);
	van->set_global_position(city->call("map_to_global", town_hall));
}

void Game::print_place_of_van() {
	Vector2 place = city->call("global_to_map", van->get_global_position());
	UtilityFunctions::print(map->call("get_latitude", place), ", ", map->call("get_longitude", place));
}

// Step 5: find schools, shops and streets.
void Game::mark_schools() {
	PackedInt32Array schools = map->call("find_features", "amenity", "school");
	for (int index : schools) {
		Dictionary tags = map->call("get_feature_tags", index);
		Label *label = memnew(Label);
		label->set_text(tags.get("name", "School"));
		add_child(label);
		label->set_global_position(city->call("map_to_global", map->call("get_feature_center", index)));
	}
}

// Step 6: change single colors.
void Game::show_flood() {
	city->call("set_color_override", WATER, Color(0.545, 0.271, 0.075));
	city->call("set_color_override", RIVERS, Color(0.545, 0.271, 0.075));
}

void Game::end_flood() {
	city->call("clear_color_override", WATER);
	city->call("clear_color_override", RIVERS);
}

// Step 8: change the colors at night.
void Game::follow_dark_mode() {
	night = ResourceLoader::get_singleton()->load("res://resources/night_style.tres");
	if (Engine::get_singleton()->has_singleton("ColorTokenServer")) {
		Object *tokens = Engine::get_singleton()->get_singleton("ColorTokenServer");
		tokens->connect("tokens_changed", callable_mp(this, &Game::update_look));
	}
	update_look();
}

void Game::update_look() {
	bool dark = false;
	if (Engine::get_singleton()->has_singleton("ColorTokenServer")) {
		dark = Engine::get_singleton()->get_singleton("ColorTokenServer")->call("is_dark");
	}
	city->set("style", dark ? Variant(night) : Variant());
}

// Step 9: make houses solid.
void Game::make_houses_solid(const Vector2 &around, float distance) {
	StaticBody2D *walls = memnew(StaticBody2D);
	city->add_child(walls);
	float pixels = city->get("pixels_per_meter");
	Transform2D to_pixels = Transform2D().scaled(Vector2(pixels, pixels));
	PackedInt32Array houses = map->call("find_features", "building");
	for (int index : houses) {
		Vector2 center = map->call("get_feature_center", index);
		if (center.distance_to(around) < distance) {
			CollisionPolygon2D *shape = memnew(CollisionPolygon2D);
			shape->set_polygon(to_pixels.xform(PackedVector2Array(map->call("get_feature_points", index))));
			walls->add_child(shape);
		}
	}
}

// Step 10: add a minimap.
void Game::_process(double p_delta) {
	Node2D *small = get_node<Node2D>("CanvasLayer/Minimap/SmallCity");
	Vector2 place = city->call("global_to_map", van->get_global_position());
	float pixels = small->get("pixels_per_meter");
	small->set_position(get_node<Control>("CanvasLayer/Minimap")->get_size() / 2.0 - place * pixels);
}

// Step 11: open a map of the player.
void Game::open_map(const String &path) {
	ClassDBSingleton *db = ClassDBSingleton::get_singleton();
	Ref<Resource> options = db->instantiate("OSMOptions");
	options->set("center_latitude", 47.0);
	options->set("center_longitude", 9.0);
	options->set("size", Vector2(2000, 2000));
	town = db->instantiate("OpenStreetMap");
	request = db->class_call_static("OSMDeserializer", "request_deserialize_from_file_into", path, town, options);
	request->connect("finished", callable_mp(this, &Game::show_town));
}

void Game::show_town() {
	city->set("map", town);
	map = town;
}

void Game::_bind_methods() {
	ClassDB::bind_method(D_METHOD("print_place_of_van"), &Game::print_place_of_van);
	ClassDB::bind_method(D_METHOD("mark_schools"), &Game::mark_schools);
	ClassDB::bind_method(D_METHOD("show_flood"), &Game::show_flood);
	ClassDB::bind_method(D_METHOD("end_flood"), &Game::end_flood);
	ClassDB::bind_method(D_METHOD("follow_dark_mode"), &Game::follow_dark_mode);
	ClassDB::bind_method(D_METHOD("make_houses_solid", "around", "distance"), &Game::make_houses_solid);
	ClassDB::bind_method(D_METHOD("open_map", "path"), &Game::open_map);
}
