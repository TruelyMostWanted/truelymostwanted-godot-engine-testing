shader_type canvas_item;

global uniform vec4 token_water : source_color;

void fragment() {
	COLOR = token_water;
}
