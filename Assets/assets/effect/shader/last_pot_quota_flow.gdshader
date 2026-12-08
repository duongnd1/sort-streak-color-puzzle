shader_type canvas_item;
render_mode blend_add;

uniform vec2 rect_size_px = vec2(600.0, 169.0);
uniform vec2 body_size_px = vec2(600.0, 169.0);
uniform sampler2D frame_texture : filter_linear, repeat_disable;
uniform float padding_px = 14.0;
uniform float flow_progress : hint_range(0.0, 1.0) = 0.0;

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

float frame_coverage(vec2 point) {
	vec2 corner = body_size_px * vec2(32.0) / vec2(494.0, 92.0);
	vec2 source_point = vec2(frame_axis(point.x, rect_size_px.x, 494.0, corner.x),
		frame_axis(point.y, rect_size_px.y, 92.0, corner.y));
	vec2 frame_uv = (vec2(9.0, 210.0) + source_point) / 512.0;
	float inside = step(0.0, frame_uv.x) * step(0.0, frame_uv.y)
		* step(frame_uv.x, 1.0) * step(frame_uv.y, 1.0);
	return smoothstep(0.04, 0.49, texture(frame_texture, frame_uv).a) * 0.72 * inside;
}

void vertex() {
	local_px = VERTEX;
}

void fragment() {
	vec2 point = local_px - vec2(padding_px) - rect_size_px * 0.5;
	float radius = min(body_size_px.y * 32.0 / 92.0, min(rect_size_px.x, rect_size_px.y) * 0.5);
	float line_alpha = frame_coverage(local_px - vec2(padding_px));
	vec2 straight_half = rect_size_px * 0.5 - vec2(radius);
	vec2 absolute_point = abs(point);
	float quarter_length = straight_half.x + straight_half.y + radius * 1.57079632679;
	float quadrant_distance;
	if (absolute_point.x <= straight_half.x) {
		quadrant_distance = absolute_point.x;
	} else if (absolute_point.y <= straight_half.y) {
		quadrant_distance = straight_half.x + radius * 1.57079632679
			+ straight_half.y - absolute_point.y;
	} else {
		vec2 corner_offset = max(absolute_point - straight_half, vec2(0.0001));
		quadrant_distance = straight_half.x + radius * atan(corner_offset.x, corner_offset.y);
	}
	float perimeter_distance;
	if (point.x >= 0.0) {
		perimeter_distance = point.y <= 0.0 ? quadrant_distance : 2.0 * quarter_length - quadrant_distance;
	} else {
		perimeter_distance = point.y >= 0.0 ? 2.0 * quarter_length + quadrant_distance : 4.0 * quarter_length - quadrant_distance;
	}
	float perimeter_phase = perimeter_distance / max(4.0 * quarter_length, 0.0001);
	float trail = fract(flow_progress - perimeter_phase + 1.0);
	float brightness = smoothstep(0.0, 0.025, trail) * (1.0 - smoothstep(0.025, 0.22, trail));
	vec3 gold = mix(vec3(1.0, 0.60, 0.12), vec3(1.0, 0.94, 0.54), brightness);
	COLOR = vec4(gold * COLOR.rgb, COLOR.a * line_alpha * (0.12 + 0.88 * brightness));
}
