shader_type texture_blit;
render_mode blend_disabled;

uniform sampler2D old_picture : hint_blit_source0;
uniform sampler2D new_picture : hint_blit_source1;
uniform float progress;

void blit() {
	COLOR0 = UV.x < progress ? texture(new_picture, UV) : texture(old_picture, UV);
}
