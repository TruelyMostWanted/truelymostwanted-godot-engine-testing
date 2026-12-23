#include "cutscene.h"

#include <godot_cpp/classes/audio_stream_player_server.hpp>
#include <godot_cpp/core/class_db.hpp>

void Cutscene::_bind_methods() {
	ClassDB::bind_method(D_METHOD("start"), &Cutscene::start);
}

// Every player called "Steps" fades out, whatever scene it is in.
void Cutscene::start() {
	AudioStreamPlayerServer::get_singleton()->stop("Steps", 0.5);
}
