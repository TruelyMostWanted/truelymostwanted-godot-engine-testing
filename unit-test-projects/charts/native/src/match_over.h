#pragma once

// The C++ code of the wiki guide Charts. The charts of the engine are reached by name: call(), get(), set() and connect().
// Code that the guide shows without a function is a method here, of the class whose chart it changes.

#include <godot_cpp/classes/class_db_singleton.hpp>
#include <godot_cpp/classes/control.hpp>
#include <godot_cpp/classes/input_event.hpp>
#include <godot_cpp/classes/panel_container.hpp>
#include <godot_cpp/classes/resource.hpp>
#include <godot_cpp/classes/undo_redo.hpp>

using namespace godot;

class MatchOver : public PanelContainer {
	GDCLASS(MatchOver, PanelContainer)

	Control *chart = nullptr;

	String item_text(double x);
	String seconds_text(double seconds);
	String date_text(double time);

protected:
	static void _bind_methods();

public:
	// Step 1: show one line.
	void _ready() override {
		chart = get_node<Control>("%MoneyChart");
	}

	void show_money(const String &title, const PackedFloat64Array &money) {
		Ref<Resource> line = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
		line->set("title", title);
		line->set("values", money);
		chart->call("add_series", line);
	}

	void compare_players(); // Step 2.
	void color_first_line(); // Step 2.
	void show_trade(const String &title, const PackedFloat64Array &earned); // Step 3.
	void stack_trade(); // Step 4.
	void fill_area(); // Step 5.
	void set_range_and_titles(); // Step 10.
	void start_at_the_top(); // Step 11.
	void show_steps_and_gaps(const Ref<Resource> &line); // Step 12.
	void count_from_one(const Ref<Resource> &line); // Step 13.
	void add_uneven_point(const Ref<Resource> &line); // Step 13.
	void show_times(); // Step 15.
	void show_today(const Ref<Resource> &line); // Step 15.
	void show_curve(const Ref<Resource> &line); // Step 16.
	void hide_grid_and_labels(); // Step 18.
};

// Step 6: show single points.
class WeaponMenu : public PanelContainer {
	GDCLASS(WeaponMenu, PanelContainer)

protected:
	static void _bind_methods();

public:
	void show_weapons(const String &title, const PackedVector2Array &weapons);
	void _ready() override;
};

// Step 7: show shares as a pie.
class IncomeMenu : public PanelContainer {
	GDCLASS(IncomeMenu, PanelContainer)

protected:
	static void _bind_methods();

public:
	void show_income(const Dictionary &income);
	void on_chart_gui_input(const Ref<InputEvent> &event);
	void show_sum(); // Step 8: make a ring with a sum in the middle.
	void _ready() override;
};

// Step 9: compare heroes in a radar chart.
class HeroMenu : public PanelContainer {
	GDCLASS(HeroMenu, PanelContainer)

	Control *heroes = nullptr;

protected:
	static void _bind_methods();

public:
	void _ready() override;
	void show_hero(const String &title, const PackedFloat64Array &abilities);
};

// Step 14: show live data.
class DamageOverlay : public PanelContainer {
	GDCLASS(DamageOverlay, PanelContainer)

	Ref<Resource> damage;
	double damage_this_second = 0.0;

protected:
	static void _bind_methods();

public:
	void _ready() override;
	void add_damage(double amount); // Not in the guide: the fight of the game.
	void on_second_timer_timeout();
};

// Step 17: write something on a chart.
class BossMark : public Control {
	GDCLASS(BossMark, Control)

protected:
	static void _bind_methods() {}

public:
	void _draw() override;
};

class BarNumbers : public Control {
	GDCLASS(BarNumbers, Control)

protected:
	static void _bind_methods() {}

public:
	void _draw() override;
};

// Steps 19 to 22: let the player change points.
class WaveEditor : public PanelContainer {
	GDCLASS(WaveEditor, PanelContainer)

	Control *chart = nullptr;
	Ref<Resource> enemies;
	UndoRedo *undo = memnew(UndoRedo);
	PackedFloat64Array old_values;
	PackedFloat64Array old_x;

protected:
	static void _bind_methods();

public:
	void _ready() override;
	int get_enemy_count(int wave) const;
	void on_edit_started();
	void on_edit_ended(bool changed);
	void undo_change(); // Not in the guide: the undo button of the game.
	void on_point_selected(int index);
	void connect_buttons();
	void save_waves();
	void load_waves();
	~WaveEditor();
};
