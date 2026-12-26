shader_type canvas_item;

uniform sampler2D audio_texture : hint_default_black, filter_nearest, repeat_disable;
uniform vec4 bar_color : source_color = vec4(0.3, 0.8, 1.0, 1.0);
uniform float gap : hint_range(0.0, 0.9) = 0.2;

void fragment() {
	float bands = float(textureSize(audio_texture, 0).x);
	float level = texture(audio_texture, vec2(UV.x, 0.5)).r;
	float inside_bar = step(fract(UV.x * bands), 1.0 - gap);
	float filled = step(1.0 - UV.y, level);
	COLOR = vec4(bar_color.rgb, bar_color.a * inside_bar * filled);
}
