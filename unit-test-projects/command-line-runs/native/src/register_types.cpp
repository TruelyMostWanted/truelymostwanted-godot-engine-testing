#include "class_list_reader.h"

#include <godot_cpp/godot.hpp>

using namespace godot;

void initialize_class_list_reader(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(ClassListReader);
	}
}

void uninitialize_class_list_reader(ModuleInitializationLevel p_level) {}

extern "C" {
GDExtensionBool GDE_EXPORT class_list_reader_init(GDExtensionInterfaceGetProcAddress p_get_proc_address, const GDExtensionClassLibraryPtr p_library, GDExtensionInitialization *r_initialization) {
	GDExtensionBinding::InitObject init_object(p_get_proc_address, p_library, r_initialization);
	init_object.register_initializer(initialize_class_list_reader);
	init_object.register_terminator(uninitialize_class_list_reader);
	init_object.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);
	return init_object.init();
}
}
