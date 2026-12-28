#include "shop_item_native.h"

#include <godot_cpp/classes/csv_deserializer.hpp>
#include <godot_cpp/core/class_db.hpp>

// BIND_FIELD(Variant::INT, id) binds get_id(), set_id() and the property "id".
#define BIND_FIELD_HINT(m_type, m_name, m_hint, m_hint_string)                              \
	ClassDB::bind_method(D_METHOD("get_" #m_name), &ShopItemNative::get_##m_name);          \
	ClassDB::bind_method(D_METHOD("set_" #m_name, "value"), &ShopItemNative::set_##m_name); \
	ADD_PROPERTY(                                                                           \
			PropertyInfo(m_type, #m_name, m_hint, m_hint_string),                               \
			"set_" #m_name,                                                                     \
			"get_" #m_name);
#define BIND_FIELD(m_type, m_name) BIND_FIELD_HINT(m_type, m_name, PROPERTY_HINT_NONE, "")

Array ShopItemNative::load_rows(const String &p_path) {
	Array rows = Array(Array(), Variant::OBJECT, StringName("ShopItemNative"), Variant());
	Error error = CSVDeserializer::deserialize_from_file_into(p_path, rows);
	ERR_FAIL_COND_V_MSG(error != OK, Array(), "deserialize_from_file_into failed.");
	return rows;
}

void ShopItemNative::_bind_methods() {
	ClassDB::bind_static_method("ShopItemNative", D_METHOD("load_rows", "path"), &ShopItemNative::load_rows);
	BIND_FIELD(Variant::INT, id)
	BIND_FIELD(Variant::STRING, item_name)
	BIND_FIELD(Variant::STRING, description)
	BIND_FIELD(Variant::INT, item_level)
	BIND_FIELD(Variant::INT, buy_price)
	BIND_FIELD(Variant::INT, sell_price)
	BIND_FIELD(Variant::INT, required_level)
	BIND_FIELD_HINT(Variant::INT, item_type, PROPERTY_HINT_ENUM, "WEAPON,ARMOR,POTION")
	BIND_FIELD_HINT(Variant::INT, rarity, PROPERTY_HINT_ENUM, "COMMON,UNCOMMON,RARE,EPIC")
	BIND_FIELD(Variant::INT, max_stack_size)
	BIND_FIELD(Variant::BOOL, tradable)
	BIND_FIELD(Variant::FLOAT, weight)
	BIND_ENUM_CONSTANT(WEAPON);
	BIND_ENUM_CONSTANT(ARMOR);
	BIND_ENUM_CONSTANT(POTION);
	BIND_ENUM_CONSTANT(COMMON);
	BIND_ENUM_CONSTANT(UNCOMMON);
	BIND_ENUM_CONSTANT(RARE);
	BIND_ENUM_CONSTANT(EPIC);
}
