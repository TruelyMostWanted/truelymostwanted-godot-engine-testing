#include "silent_cutscene.h"

#include <godot_cpp/classes/audio_stream_player_server.hpp>
#include <godot_cpp/core/class_db.hpp>

void SilentCutscene::_bind_methods() {
	ClassDB::bind_method(D_METHOD("start"), &SilentCutscene::start);
}

// Every player called "Steps" fades out, whatever scene it is in.
void SilentCutscene::start() {
	AudioStreamPlayerServer::get_singleton()->stop("Steps", 0.5);
}
