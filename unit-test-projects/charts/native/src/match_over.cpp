#include "match_over.h"

#include <godot_cpp/classes/button.hpp>
#include <godot_cpp/classes/font.hpp>
#include <godot_cpp/classes/input_event_mouse_button.hpp>
#include <godot_cpp/classes/label.hpp>
#include <godot_cpp/classes/resource_loader.hpp>
#include <godot_cpp/classes/resource_saver.hpp>
#include <godot_cpp/classes/theme_db.hpp>
#include <godot_cpp/classes/time.hpp>
#include <godot_cpp/classes/timer.hpp>

void MatchOver::_bind_methods() {
	ClassDB::bind_method(D_METHOD("show_money", "title", "money"), &MatchOver::show_money);
	ClassDB::bind_method(D_METHOD("compare_players"), &MatchOver::compare_players);
	ClassDB::bind_method(D_METHOD("color_first_line"), &MatchOver::color_first_line);
	ClassDB::bind_method(D_METHOD("show_trade", "title", "earned"), &MatchOver::show_trade);
	ClassDB::bind_method(D_METHOD("stack_trade"), &MatchOver::stack_trade);
	ClassDB::bind_method(D_METHOD("fill_area"), &MatchOver::fill_area);
	ClassDB::bind_method(D_METHOD("set_range_and_titles"), &MatchOver::set_range_and_titles);
	ClassDB::bind_method(D_METHOD("start_at_the_top"), &MatchOver::start_at_the_top);
	ClassDB::bind_method(D_METHOD("show_steps_and_gaps", "line"), &MatchOver::show_steps_and_gaps);
	ClassDB::bind_method(D_METHOD("count_from_one", "line"), &MatchOver::count_from_one);
	ClassDB::bind_method(D_METHOD("add_uneven_point", "line"), &MatchOver::add_uneven_point);
	ClassDB::bind_method(D_METHOD("show_times"), &MatchOver::show_times);
	ClassDB::bind_method(D_METHOD("show_today", "line"), &MatchOver::show_today);
	ClassDB::bind_method(D_METHOD("show_curve", "line"), &MatchOver::show_curve);
	ClassDB::bind_method(D_METHOD("hide_grid_and_labels"), &MatchOver::hide_grid_and_labels);
}

void MatchOver::compare_players() {
	show_money("Anna", PackedFloat64Array({ 100, 120, 90, 160 }));
	show_money("Ben", PackedFloat64Array({ 100, 90, 130, 140 }));
	get_node<Control>("%Legend")->set("chart", chart);
}

void MatchOver::color_first_line() {
	TypedArray<Resource> series = chart->get("series");
	Ref<Resource> anna = series[0];
	anna->set("color", Color("gold"));
}

String MatchOver::item_text(double x) {
	static const char *items[] = { "Iron", "Wood", "Wheat" };
	return items[int(x)];
}

void MatchOver::show_trade(const String &title, const PackedFloat64Array &earned) {
	Ref<Resource> bars = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
	bars->set("title", title);
	bars->set("values", earned);
	Control *trade_chart = get_node<Control>("%TradeChart");
	trade_chart->call("add_series", bars);
	Ref<Resource> x_axis = trade_chart->get("x_axis");
	x_axis->set("label_callback", callable_mp(this, &MatchOver::item_text));
}

void MatchOver::stack_trade() {
	show_trade("Anna", PackedFloat64Array({ 120, -40, 65 }));
	show_trade("Ben", PackedFloat64Array({ 80, 30, 95 }));
	get_node<Control>("%TradeChart")->set("stacked", true);
}

void MatchOver::fill_area() {
	chart->set("filled", true);
}

void MatchOver::set_range_and_titles() {
	Ref<Resource> x_axis = chart->get("x_axis");
	Ref<Resource> y_axis = chart->get("y_axis");
	x_axis->set("title", "Day");
	y_axis->set("title", "Money");
	y_axis->set("suffix", " G");
	y_axis->set("auto_min", false); // Starts at min_value, which is 0.
}

void MatchOver::start_at_the_top() {
	get_node<Control>("%DepthChart")->set("coordinate_anchor", int(CORNER_TOP_LEFT));
}

void MatchOver::show_steps_and_gaps(const Ref<Resource> &line) {
	line->set("line_shape", 2); // LINE_SHAPE_STEPS
	line->set("values", PackedFloat64Array({ 20, 24, 22, NAN, NAN, 30 })); // Shop closed on two days.
}

void MatchOver::count_from_one(const Ref<Resource> &line) {
	line->set("x_values", PackedFloat64Array({ 1 })); // 1, 2, 3, 4
}

void MatchOver::add_uneven_point(const Ref<Resource> &line) {
	line->call("add_point", 7, 210);
}

String MatchOver::seconds_text(double seconds) {
	return vformat("%02d:%02d", int(seconds) / 60, int(seconds) % 60);
}

void MatchOver::show_times() {
	Ref<Resource> x_axis = chart->get("x_axis");
	x_axis->set("tick_step", 30);
	x_axis->set("label_callback", callable_mp(this, &MatchOver::seconds_text));
}

String MatchOver::date_text(double time) {
	Dictionary date = Time::get_singleton()->get_date_dict_from_unix_time(int64_t(time));
	return vformat("%02d.%02d.", date["day"], date["month"]);
}

void MatchOver::show_today(const Ref<Resource> &line) {
	line->call("add_point", Time::get_singleton()->get_unix_time_from_system(), 120);
	Ref<Resource> x_axis = chart->get("x_axis");
	x_axis->set("tick_step", 86400);
	x_axis->set("label_callback", callable_mp(this, &MatchOver::date_text));
}

void MatchOver::show_curve(const Ref<Resource> &line) {
	line->set("curve", ResourceLoader::get_singleton()->load("res://resources/volume_curve.tres"));
}

void MatchOver::hide_grid_and_labels() {
	for (const char *name : { "x_axis", "y_axis" }) {
		Ref<Resource> axis = chart->get(name);
		axis->set("grid_visible", false);
		axis->set("labels_visible", false);
	}
}

void WeaponMenu::_bind_methods() {
	ClassDB::bind_method(D_METHOD("show_weapons", "title", "weapons"), &WeaponMenu::show_weapons);
}

void WeaponMenu::show_weapons(const String &title, const PackedVector2Array &weapons) {
	Ref<Resource> points = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
	points->set("title", title);
	for (int i = 0; i < weapons.size(); i++) {
		points->call("add_point", weapons[i].x, weapons[i].y);
	}
	get_node<Control>("%WeaponChart")->call("add_series", points);
}

void WeaponMenu::_ready() {
	show_weapons("Swords", PackedVector2Array({ Vector2(120, 14), Vector2(300, 22), Vector2(310, 35) }));
	show_weapons("Bows", PackedVector2Array({ Vector2(150, 24), Vector2(420, 31) }));
}

void IncomeMenu::_bind_methods() {
	ClassDB::bind_method(D_METHOD("show_income", "income"), &IncomeMenu::show_income);
	ClassDB::bind_method(D_METHOD("on_chart_gui_input", "event"), &IncomeMenu::on_chart_gui_input);
	ClassDB::bind_method(D_METHOD("show_sum"), &IncomeMenu::show_sum);
}

void IncomeMenu::show_income(const Dictionary &income) {
	Control *chart = get_node<Control>("%IncomeChart");
	Array items = income.keys();
	for (int i = 0; i < items.size(); i++) {
		Ref<Resource> slice = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
		slice->set("title", items[i]);
		slice->set("values", PackedFloat64Array({ double(income[items[i]]) }));
		chart->call("add_series", slice);
	}
	chart->set("suffix", " G");
}

void IncomeMenu::on_chart_gui_input(const Ref<InputEvent> &event) {
	Ref<InputEventMouseButton> button = event;
	if (button.is_valid() && button->is_pressed()) {
		Ref<Resource> slice = get_node<Control>("%IncomeChart")->call("get_series_at_position", button->get_position());
		if (slice.is_valid()) {
			print_line(slice->get("title"));
		}
	}
}

void IncomeMenu::show_sum() {
	Control *chart = get_node<Control>("%IncomeChart");
	TypedArray<Resource> slices = chart->get("series");
	double sum = 0.0;
	for (int i = 0; i < slices.size(); i++) {
		Ref<Resource> slice = slices[i];
		PackedFloat64Array values = slice->get("values");
		sum += values[0];
	}
	chart->set("inner_radius_ratio", 0.6);
	get_node<Label>("%Sum")->set_text(vformat("%d G", int(sum)));
}

void IncomeMenu::_ready() {
	Dictionary income;
	income["Iron"] = 320.0;
	income["Wood"] = 180.0;
	income["Wheat"] = 240.0;
	income["Fish"] = 90.0;
	show_income(income);
}

void HeroMenu::_bind_methods() {
	ClassDB::bind_method(D_METHOD("show_hero", "title", "abilities"), &HeroMenu::show_hero);
}

void HeroMenu::_ready() {
	heroes = get_node<Control>("%HeroChart");
	heroes->set("axis_titles", PackedStringArray({ "Strength", "Speed", "Armor", "Magic", "Luck", "Health" }));
	Ref<Resource> value_axis = heroes->get("value_axis");
	value_axis->set("auto_max", false);
	value_axis->set("max_value", 100);
	show_hero("Mage", PackedFloat64Array({ 20, 55, 30, 95, 60, 45 }));
	show_hero("Knight", PackedFloat64Array({ 90, 40, 85, 10, 50, 80 }));
}

void HeroMenu::show_hero(const String &title, const PackedFloat64Array &abilities) {
	Ref<Resource> hero = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
	hero->set("title", title);
	hero->set("values", abilities);
	heroes->call("add_series", hero);
}

void DamageOverlay::_bind_methods() {
	ClassDB::bind_method(D_METHOD("add_damage", "amount"), &DamageOverlay::add_damage);
	ClassDB::bind_method(D_METHOD("on_second_timer_timeout"), &DamageOverlay::on_second_timer_timeout);
}

void DamageOverlay::_ready() {
	damage = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
	damage->set("max_point_count", 60);
	get_node<Control>("%DamageChart")->call("add_series", damage);
	get_node<Timer>("%SecondTimer")->connect("timeout", callable_mp(this, &DamageOverlay::on_second_timer_timeout));
}

void DamageOverlay::on_second_timer_timeout() {
	damage->call("add_value", damage_this_second);
	damage_this_second = 0.0;
}

void DamageOverlay::add_damage(double amount) {
	damage_this_second += amount;
}

void BossMark::_draw() {
	Node *chart = get_parent();
	TypedArray<Resource> series = chart->get("series");
	Ref<Resource> damage = series[0];
	Vector2 place = chart->call("chart_to_local", 42, damage->call("sample", 42));
	draw_circle(place, 6, Color("red")); // The boss died after 42 seconds.
}

void BarNumbers::_draw() {
	Node *chart = get_parent();
	TypedArray<Resource> all_series = chart->get("series");
	for (int s = 0; s < all_series.size(); s++) {
		Ref<Resource> series = all_series[s];
		PackedFloat64Array values = series->get("values");
		for (int i = 0; i < values.size(); i++) {
			if (!Math::is_finite(values[i])) {
				continue; // A gap has no bar.
			}
			Rect2 bar = chart->call("get_bar_rect", series, i);
			Ref<Font> font = ThemeDB::get_singleton()->get_fallback_font();
			String text = String::num(values[i]).trim_suffix(".0");
			Vector2 place(bar.get_center().x - font->get_string_size(text).x / 2, bar.position.y + font->get_ascent() + 3);
			if (all_series.size() > 1) {
				place.y += 12; // Below the marker of the series.
			}
			draw_string(font, place, text, HORIZONTAL_ALIGNMENT_LEFT, -1, 16, chart->call("get_theme_color", "marker_color"));
		}
	}
}

void WaveEditor::_bind_methods() {
	ClassDB::bind_method(D_METHOD("get_enemy_count", "wave"), &WaveEditor::get_enemy_count);
	ClassDB::bind_method(D_METHOD("on_edit_started"), &WaveEditor::on_edit_started);
	ClassDB::bind_method(D_METHOD("on_edit_ended", "changed"), &WaveEditor::on_edit_ended);
	ClassDB::bind_method(D_METHOD("undo_change"), &WaveEditor::undo_change);
	ClassDB::bind_method(D_METHOD("on_point_selected", "index"), &WaveEditor::on_point_selected);
	ClassDB::bind_method(D_METHOD("connect_buttons"), &WaveEditor::connect_buttons);
	ClassDB::bind_method(D_METHOD("save_waves"), &WaveEditor::save_waves);
	ClassDB::bind_method(D_METHOD("load_waves"), &WaveEditor::load_waves);
}

void WaveEditor::_ready() {
	chart = get_node<Control>("%WaveChart");
	enemies = ClassDBSingleton::get_singleton()->instantiate("ChartSeries");
	enemies->set("values", PackedFloat64Array({ 5, 8, 12, 9, 18, 22, 14, 30 }));
	enemies->set("x_values", PackedFloat64Array({ 1 }));
	chart->call("add_series", enemies);
	chart->set("x_snap", 1);
	chart->set("value_snap", 1);
	Ref<Resource> y_axis = chart->get("y_axis");
	y_axis->set("auto_min", false);
	y_axis->set("auto_max", false);
	y_axis->set("max_value", 40);
	chart->connect("edit_started", callable_mp(this, &WaveEditor::on_edit_started));
	chart->connect("edit_ended", callable_mp(this, &WaveEditor::on_edit_ended));
}

int WaveEditor::get_enemy_count(int wave) const {
	return int(Math::round(double(enemies->call("sample", wave))));
}

void WaveEditor::on_edit_started() {
	old_values = enemies->get("values");
	old_x = enemies->get("x_values");
}

void WaveEditor::on_edit_ended(bool changed) {
	if (!changed) {
		return;
	}
	undo->create_action("Change waves");
	undo->add_do_property(enemies.ptr(), "values", enemies->get("values"));
	undo->add_do_property(enemies.ptr(), "x_values", enemies->get("x_values"));
	undo->add_undo_property(enemies.ptr(), "values", old_values);
	undo->add_undo_property(enemies.ptr(), "x_values", old_x);
	undo->commit_action();
}

WaveEditor::~WaveEditor() {
	memdelete(undo);
}

void WaveEditor::undo_change() {
	undo->undo();
}

void WaveEditor::on_point_selected(int index) {
	get_node<Button>("%Add")->set_disabled(index == -1); // NO_POINT
	get_node<Button>("%Remove")->set_disabled(index == -1);
}

void WaveEditor::connect_buttons() {
	chart->add_theme_constant_override("grab_size", 44);
	get_node<Button>("%Add")->connect("pressed", Callable(chart, "add_point_after_selected"));
	get_node<Button>("%Remove")->connect("pressed", Callable(chart, "remove_selected_point"));
	chart->connect("point_selected", callable_mp(this, &WaveEditor::on_point_selected));
}

void WaveEditor::save_waves() {
	ResourceSaver::get_singleton()->save(enemies, "user://charts_waves.tres");
}

void WaveEditor::load_waves() {
	Ref<Resource> saved = ResourceLoader::get_singleton()->load("user://charts_waves.tres");
	enemies->set("values", saved->get("values"));
}
