#include "enemy.h"

#include <godot_cpp/core/class_db.hpp>

void Enemy::_bind_methods() {
	ClassDB::bind_method(D_METHOD("die"), &Enemy::die);
	ClassDB::bind_method(D_METHOD("listen"), &Enemy::listen);
	ClassDB::bind_method(D_METHOD("take_heard"), &Enemy::take_heard);
}

void Enemy::die() {
	EventServer::get_singleton()->emit(this, "enemy/defeated", 10);
	queue_free();
}

void Enemy::listen() {
	EventServer::get_singleton()->add_listener("enemy/defeated", callable_mp(this, &Enemy::_on_enemy_defeated));
}

void Enemy::_on_enemy_defeated(Object *p_sender, const StringName &p_event, int p_payload) {
	Node *sender = Object::cast_to<Node>(p_sender);
	const String sender_name = sender == nullptr ? String("null") : String(sender->get_name());
	heard = String("{0} {1} {2}").format(Array::make(sender_name, p_event, p_payload));
}

// Returns what was heard last and forgets it.
String Enemy::take_heard() {
	const String text = heard;
	heard = String();
	return text;
}
