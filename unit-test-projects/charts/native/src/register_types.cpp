#include "match_over.h"

#include <godot_cpp/godot.hpp>

using namespace godot;

void initialize_charts(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(MatchOver);
		GDREGISTER_CLASS(WeaponMenu);
		GDREGISTER_CLASS(IncomeMenu);
		GDREGISTER_CLASS(HeroMenu);
		GDREGISTER_CLASS(DamageOverlay);
		GDREGISTER_CLASS(BossMark);
		GDREGISTER_CLASS(BarNumbers);
		GDREGISTER_CLASS(WaveEditor);
	}
}

void uninitialize_charts(ModuleInitializationLevel p_level) {}

extern "C" {
GDExtensionBool GDE_EXPORT charts_init(GDExtensionInterfaceGetProcAddress p_get_proc_address, const GDExtensionClassLibraryPtr p_library, GDExtensionInitialization *r_initialization) {
	GDExtensionBinding::InitObject init_object(p_get_proc_address, p_library, r_initialization);
	init_object.register_initializer(initialize_charts);
	init_object.register_terminator(uninitialize_charts);
	init_object.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);
	return init_object.init();
}
}
