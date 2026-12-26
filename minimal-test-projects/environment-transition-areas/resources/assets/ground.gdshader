// Grass, forest floor, gravel road, shore and rock, from the values the land writes into its vertices:
// UV.x is the distance to the middle of the road in metres, UV.y says how much forest there is.
shader_type spatial;

uniform sampler2D grain : repeat_enable, filter_linear_mipmap_anisotropic;
uniform float wet : hint_range(0.0, 1.0) = 0.0;

varying vec3 at;
varying vec3 up;

void vertex() {
	at = VERTEX;
	up = NORMAL;
}

void fragment() {
	float wide = texture(grain, at.xz * 0.013).r;
	float fine = texture(grain, at.xz * 0.11).r;
	float tiny = texture(grain, at.xz * 0.53).r;

	vec3 color = mix(vec3(0.075, 0.135, 0.035), vec3(0.17, 0.23, 0.065), wide * 0.6 + fine * 0.4);
	color = mix(color, mix(vec3(0.075, 0.06, 0.035), vec3(0.10, 0.125, 0.045), fine), UV.y * 0.85);
	color = mix(color, mix(vec3(0.13, 0.125, 0.115), vec3(0.25, 0.24, 0.225), tiny), 1.0 - smoothstep(0.72, 0.86, up.y));
	color = mix(color, vec3(0.30, 0.25, 0.17), 1.0 - smoothstep(-1.35, -0.75, at.y + (fine - 0.5) * 0.5));
	float road = 1.0 - smoothstep(1.35, 2.1, UV.x + (fine - 0.5) * 1.5);
	color = mix(color, mix(vec3(0.17, 0.14, 0.10), vec3(0.34, 0.29, 0.22), tiny), road);

	ALBEDO = color * mix(0.75 + tiny * 0.5, 0.55 + tiny * 0.3, wet);
	float puddle = wet * road * smoothstep(0.5, 0.62, fine);
	ROUGHNESS = mix(0.95, mix(0.7, 0.32, puddle), wet);
	SPECULAR = 0.3 + puddle * 0.15;
}
