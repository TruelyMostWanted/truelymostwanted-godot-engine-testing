// Trees and grass: colors from the mesh, a tint per plant from its MultiMesh, and the wind bends them more the higher they are.
shader_type spatial;
render_mode cull_disabled;

uniform float wind : hint_range(0.0, 1.0) = 0.15;
uniform float bend = 0.02;

void vertex() {
	vec3 foot = MODEL_MATRIX[3].xyz;
	float sway = sin(TIME * 1.7 + foot.x * 0.35 + foot.z * 0.2) + 0.5 * sin(TIME * 4.3 + foot.x + VERTEX.y);
	VERTEX.x += sway * wind * bend * VERTEX.y * VERTEX.y;
}

void fragment() {
	ALBEDO = COLOR.rgb;
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
	// Leaves have no back: both sides take the light of the front.
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
}
