shader_type canvas_item;

uniform sampler2D audio_texture : hint_default_black, filter_linear, repeat_disable;
uniform vec4 line_color : source_color = vec4(0.28, 0.84, 1.0, 1.0);
uniform float thickness : hint_range(0.001, 0.1) = 0.01;
uniform float glow : hint_range(0.0, 1.0) = 0.5;
uniform float crackle : hint_range(0.0, 1.0) = 0.2;

float random(vec2 seed) {
	return fract(sin(dot(seed, vec2(12.9898, 78.233))) * 43758.5453);
}

void fragment() {
	float wave = texture(audio_texture, vec2(UV.x, 0.5)).r;
	float noise = random(vec2(floor(UV.x * 200.0), floor(TIME * 30.0))) - 0.5;
	wave += noise * crackle * abs(wave - 0.5);
	float from_line = abs(1.0 - UV.y - wave);
	float core = 1.0 - smoothstep(thickness * 0.5, thickness, from_line);
	float halo = glow * thickness * 2.0 / (from_line + thickness * 2.0);
	COLOR = vec4(mix(line_color.rgb, vec3(1.0), core), line_color.a * max(core, halo));
}
