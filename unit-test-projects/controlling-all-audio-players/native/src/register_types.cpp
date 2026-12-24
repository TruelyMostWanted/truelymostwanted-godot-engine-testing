#include "silent_cutscene.h"

#include <godot_cpp/godot.hpp>

using namespace godot;

void initialize_controlling_all_audio_players(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(SilentCutscene);
	}
}

void uninitialize_controlling_all_audio_players(ModuleInitializationLevel p_level) {}

extern "C" {
GDExtensionBool GDE_EXPORT controlling_all_audio_players_init(GDExtensionInterfaceGetProcAddress p_get_proc_address, const GDExtensionClassLibraryPtr p_library, GDExtensionInitialization *r_initialization) {
	GDExtensionBinding::InitObject init_object(p_get_proc_address, p_library, r_initialization);
	init_object.register_initializer(initialize_controlling_all_audio_players);
	init_object.register_terminator(uninitialize_controlling_all_audio_players);
	init_object.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);
	return init_object.init();
}
}
