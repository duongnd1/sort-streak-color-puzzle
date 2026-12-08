shader_type canvas_item;
render_mode unshaded, blend_mix;

uniform vec4 rim_color : source_color = vec4(1.0, 0.96, 0.82, 0.92);
uniform vec4 glow_color : source_color = vec4(1.0, 0.82, 0.48, 0.7);
uniform float rim_width : hint_range(0.0, 16.0) = 3.0;
uniform float glow_width : hint_range(0.0, 32.0) = 10.0;
uniform float intensity : hint_range(0.0, 1.0) = 0.0;

const int DIRECTION_COUNT = 16;
const float LIGHT_GAIN = 1.69;
varying vec4 item_modulate;

void vertex() {
	item_modulate = COLOR;
	float padding = rim_width + glow_width + 2.0;
	VERTEX += (UV * 2.0 - 1.0) * padding;
}

float in_texture_bounds(vec2 source_uv) {
	return step(0.0, source_uv.x) * step(source_uv.x, 1.0)
			* step(0.0, source_uv.y) * step(source_uv.y, 1.0);
}

void fragment() {
	float padding = rim_width + glow_width + 2.0;
	vec2 padding_uv = TEXTURE_PIXEL_SIZE * padding;
	vec2 source_uv = UV * (vec2(1.0) + padding_uv * 2.0) - padding_uv;
	float source_alpha = texture(TEXTURE, source_uv).a * in_texture_bounds(source_uv);
	float rim_mask = source_alpha;
	float glow_inner_mask = source_alpha;
	float glow_outer_mask = source_alpha;
	for (int direction_index = 0; direction_index < DIRECTION_COUNT; direction_index++) {
		float angle = TAU * float(direction_index) / float(DIRECTION_COUNT);
		vec2 direction = vec2(cos(angle), sin(angle)) * TEXTURE_PIXEL_SIZE;
		vec2 rim_inner_uv = source_uv + direction * rim_width * 0.5;
		vec2 rim_outer_uv = source_uv + direction * rim_width;
		vec2 glow_inner_uv = source_uv + direction * (rim_width + glow_width * 0.45);
		vec2 glow_outer_uv = source_uv + direction * (rim_width + glow_width);
		rim_mask = max(rim_mask, texture(TEXTURE, rim_inner_uv).a * in_texture_bounds(rim_inner_uv));
		rim_mask = max(rim_mask, texture(TEXTURE, rim_outer_uv).a * in_texture_bounds(rim_outer_uv));
		glow_inner_mask = max(glow_inner_mask,
				texture(TEXTURE, glow_inner_uv).a * in_texture_bounds(glow_inner_uv));
		glow_outer_mask = max(glow_outer_mask,
				texture(TEXTURE, glow_outer_uv).a * in_texture_bounds(glow_outer_uv));
	}
	float rim_alpha = clamp(rim_mask - source_alpha, 0.0, 1.0) * rim_color.a;
	float glow_alpha = max(clamp(glow_inner_mask - source_alpha, 0.0, 1.0) * 0.5,
			clamp(glow_outer_mask - source_alpha, 0.0, 1.0) * 0.16) * glow_color.a;
	float result_alpha = rim_alpha + glow_alpha * (1.0 - rim_alpha);
	vec3 premultiplied = rim_color.rgb * rim_alpha
			+ glow_color.rgb * glow_alpha * (1.0 - rim_alpha);
	COLOR = vec4(premultiplied / max(result_alpha, 0.00001),
			clamp(result_alpha * intensity * LIGHT_GAIN, 0.0, 1.0) * item_modulate.a);
}
