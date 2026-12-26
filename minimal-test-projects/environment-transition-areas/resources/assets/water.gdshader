// Dark water that mirrors the sky, so it changes with every look by itself.
shader_type spatial;

uniform sampler2D waves : hint_normal, repeat_enable, filter_linear_mipmap;
uniform float wind : hint_range(0.0, 1.0) = 0.15;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 one = texture(waves, at.xz * 0.06 + TIME * vec2(0.010, 0.006)).rgb;
	vec3 two = texture(waves, at.xz * 0.15 - TIME * vec2(0.014, 0.004)).rgb;
	NORMAL_MAP = mix(one, two, 0.5);
	NORMAL_MAP_DEPTH = 0.25 + wind * 0.7;
	ALBEDO = vec3(0.012, 0.045, 0.05);
	ROUGHNESS = 0.06 + wind * 0.1;
	SPECULAR = 0.7;
}
