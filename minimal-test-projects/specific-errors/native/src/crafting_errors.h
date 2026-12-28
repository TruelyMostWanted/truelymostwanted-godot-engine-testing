#pragma once

#include <godot_cpp/classes/ref_counted.hpp>

using namespace godot;

// The crafting function of the guide specific-errors (step 1) and the general error (section C++), written in C++.
class CraftingErrors : public RefCounted {
	GDCLASS(CraftingErrors, RefCounted)

	bool recipe_unlocked = false;
	int wood = 0;
	int item_count = 0;

protected:
	static void _bind_methods();

public:
	void setup(bool p_recipe_unlocked, int p_wood, int p_item_count);
	Error craft_item();
	int general_error(int p_error) const;
};
