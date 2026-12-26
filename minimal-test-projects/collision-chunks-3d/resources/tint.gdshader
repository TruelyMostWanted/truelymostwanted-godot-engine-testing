shader_type spatial;
// One color per material. "tint" is the part that a script can change for a single wall.

uniform vec4 albedo : source_color = vec4(1.0);
instance uniform vec4 tint : source_color = vec4(1.0);

void fragment() {
	ALBEDO = albedo.rgb * tint.rgb;
	ROUGHNESS = 0.9;
}
