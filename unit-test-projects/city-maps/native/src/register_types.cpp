#include "game.h"

#include <godot_cpp/godot.hpp>

using namespace godot;

void initialize_city_maps_native(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(Game);
	}
}

void uninitialize_city_maps_native(ModuleInitializationLevel p_level) {}

extern "C" {
GDExtensionBool GDE_EXPORT city_maps_native_init(GDExtensionInterfaceGetProcAddress p_get_proc_address, const GDExtensionClassLibraryPtr p_library, GDExtensionInitialization *r_initialization) {
	GDExtensionBinding::InitObject init_object(p_get_proc_address, p_library, r_initialization);
	init_object.register_initializer(initialize_city_maps_native);
	init_object.register_terminator(uninitialize_city_maps_native);
	init_object.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);
	return init_object.init();
}
}
