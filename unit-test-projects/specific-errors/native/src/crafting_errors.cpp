#include "crafting_errors.h"

#include <godot_cpp/core/class_db.hpp>

void CraftingErrors::_bind_methods() {
	ClassDB::bind_method(D_METHOD("setup", "recipe_unlocked", "wood", "item_count"), &CraftingErrors::setup);
	ClassDB::bind_method(D_METHOD("craft_item"), &CraftingErrors::craft_item);
	ClassDB::bind_method(D_METHOD("general_error", "error"), &CraftingErrors::general_error);
}

void CraftingErrors::setup(bool p_recipe_unlocked, int p_wood, int p_item_count) {
	recipe_unlocked = p_recipe_unlocked;
	wood = p_wood;
	item_count = p_item_count;
}

Error CraftingErrors::craft_item() {
	if (!recipe_unlocked) {
		return ERR_LOCKED;
	}
	if (wood < 3) {
		return ERR_NOT_ENOUGH;
	}
	if (item_count >= 10) {
		return ERR_FULL;
	}
	wood -= 3;
	item_count++;
	return OK;
}

// Needs no function of the engine, so it also works in an extension that was built for an older one.
int CraftingErrors::general_error(int p_error) const {
	return p_error & 255; // 269 becomes 13, ERR_FILE_CANT_WRITE.
}
