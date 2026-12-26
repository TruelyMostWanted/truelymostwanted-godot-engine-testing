// One sky for all four looks: only the values of the material differ.
// The sun stands where the first DirectionalLight3D says, so both skies of a change agree on it.
shader_type sky;

uniform vec3 top_color : source_color = vec3(0.2, 0.4, 0.8);
uniform vec3 horizon_color : source_color = vec3(0.7, 0.8, 0.9);
uniform vec3 ground_color : source_color = vec3(0.3, 0.3, 0.3);
uniform vec3 cloud_light : source_color = vec3(1.0);
uniform float cloud_energy = 1.0;
uniform vec3 cloud_dark : source_color = vec3(0.6);
uniform vec3 sun_color : source_color = vec3(1.0, 0.95, 0.85);
uniform float cloud_cover : hint_range(0.0, 1.0) = 0.45;
uniform float cloud_softness : hint_range(0.01, 1.0) = 0.25;
uniform float cloud_speed = 0.02;
uniform float sun_glow = 1.0;
uniform float sun_disc = 12.0;
uniform float moon = 0.0;
uniform vec3 moon_direction = vec3(0.2195, 0.530, -0.819);

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

float fbm(vec2 p) {
	float sum = 0.0;
	float size = 0.5;
	for (int i = 0; i < 5; i++) {
		sum += noise(p) * size;
		p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 7.3;
		size *= 0.5;
	}
	return sum / 0.97;
}

void sky() {
	float up = max(EYEDIR.y, 0.0);
	vec3 color = mix(top_color, horizon_color, pow(1.0 - up, 4.0));

	float to_sun = LIGHT0_ENABLED ? max(dot(EYEDIR, LIGHT0_DIRECTION), 0.0) : 0.0;
	vec3 halo = sun_color * sun_glow * (pow(to_sun, 6.0) * 0.18 + pow(to_sun, 90.0) * 0.55);
	float to_moon = max(dot(EYEDIR, moon_direction), 0.0);
	vec3 moon_light = vec3(0.6, 0.72, 1.0) * moon;
	halo += moon_light * (pow(to_moon, 30.0) * 0.06 + pow(to_moon, 300.0) * 0.2);
	color += halo;

	// The discs stay out of the light the sky gives: the lamps of the scene do that.
	vec3 discs = vec3(0.0);
	if (!AT_CUBEMAP_PASS) {
		discs = sun_color * sun_disc * smoothstep(0.9993, 0.9997, to_sun);
		discs += moon_light * 1.6 * smoothstep(0.9990, 0.9993, to_moon);
	}

	float clear = 1.0;
	if (EYEDIR.y > 0.0) {
		vec2 at = EYEDIR.xz / (EYEDIR.y + 0.15) * 1.3 + vec2(TIME * cloud_speed, TIME * cloud_speed * 0.4);
		float cloud = fbm(at);
		vec2 to_light = LIGHT0_ENABLED ? LIGHT0_DIRECTION.xz : vec2(0.0);
		float lit = clamp(0.55 + (cloud - fbm(at + to_light * 0.22)) * 3.0, 0.0, 1.0);
		float shape = smoothstep(1.0 - cloud_cover, 1.0 - cloud_cover + cloud_softness, cloud) * smoothstep(0.0, 0.16, EYEDIR.y);
		color = mix(color, mix(cloud_dark, cloud_light * cloud_energy, lit) + halo * 0.8, shape);
		clear = 1.0 - shape;
	}
	color += discs * clear * clear;
	COLOR = mix(ground_color, color, smoothstep(-0.06, 0.0, EYEDIR.y));
}
