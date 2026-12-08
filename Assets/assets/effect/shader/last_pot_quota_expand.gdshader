shader_type canvas_item;
render_mode blend_mix;

uniform vec2 rect_size_px = vec2(600.0, 169.0);
uniform vec2 body_size_px = vec2(600.0, 169.0);
uniform sampler2D frame_texture : filter_linear, repeat_disable;
uniform float padding_px = 14.0;

varying vec2 local_px;

float frame_axis(float point, float extent, float source_extent, float corner) {
	if (point < corner) {
		return point / corner * 32.0;
	}
	if (point > extent - corner) {
		return source_extent - (extent - point) / corner * 32.0;
	}
	return 32.0 + (point - corner) / max(extent - corner * 2.0, 1.0) * (source_extent - 64.0);
}

void vertex() {
	local_px = VERTEX;
}

void fragment() {
	vec2 point = local_px - vec2(padding_px);
	vec2 corner = body_size_px * vec2(32.0) / vec2(494.0, 92.0);
	vec2 source_point = vec2(frame_axis(point.x, rect_size_px.x, 494.0, corner.x),
		frame_axis(point.y, rect_size_px.y, 92.0, corner.y));
	vec2 frame_uv = (vec2(9.0, 210.0) + source_point) / 512.0;
	float inside = step(0.0, frame_uv.x) * step(0.0, frame_uv.y)
		* step(frame_uv.x, 1.0) * step(frame_uv.y, 1.0);
	float line_alpha = smoothstep(0.04, 0.49, texture(frame_texture, frame_uv).a) * 0.72 * inside;
	COLOR = vec4(COLOR.rgb, COLOR.a * line_alpha);
}
