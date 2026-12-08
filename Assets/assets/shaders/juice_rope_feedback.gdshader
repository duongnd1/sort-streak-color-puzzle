shader_type canvas_item;

uniform highp vec2 controls[17];
uniform int segment_count = 0;
uniform highp float weight_blend = 0.0;

uniform highp vec2 fixed_controls[4];
// Effective source texel centers, independent of a patch's geometric crop.
uniform highp vec4 sample_uv_bounds = vec4(0.0, 0.0, 1.0, 1.0);

const int TAPS = 4;
varying vec4 vertex_tint;

void vertex() {
	vertex_tint = COLOR;
	if (segment_count > 0) {
		highp float height = VERTEX.y;
		highp float dx;
		if (height <= controls[0].x) {
			int low = 0;
			int high = 3;
			for (int step = 0; step < 2; step++) {
				if (high - low > 1) {
					int mid = (low + high) / 2;
					if (fixed_controls[mid].x <= height) {
						low = mid;
					} else {
						high = mid;
					}
				}
			}
			highp float weight = clamp((height - fixed_controls[low].x) / max(fixed_controls[low + 1].x - fixed_controls[low].x, 0.001), 0.0, 1.0);
			dx = mix(fixed_controls[low].y, fixed_controls[low + 1].y, weight);
		} else {

			int low = 0;
			int high = segment_count;
			for (int step = 0; step < 4; step++) {
				if (high - low > 1) {
					int mid = (low + high) / 2;
					if (controls[mid].x <= height) {
						low = mid;
					} else {
						high = mid;
					}
				}
			}
			highp float weight = clamp((height - controls[low].x) / max(controls[low + 1].x - controls[low].x, 0.001), 0.0, 1.0);
			weight = mix(weight, smoothstep(0.0, 1.0, weight), weight_blend);
			dx = controls[low].y * (1.0 - weight) + controls[low + 1].y * weight;
		}
		VERTEX.x += dx;
	}
}

void fragment() {
	vec2 du = dFdx(UV) / float(TAPS);
	vec2 uv = UV - du * (float(TAPS) - 1.0) * 0.5;
	vec4 acc = vec4(0.0);
	for (int sample_index = 0; sample_index < TAPS; sample_index++) {
		vec2 sample_uv = clamp(uv + du * float(sample_index), sample_uv_bounds.xy, sample_uv_bounds.zw);
		vec4 sample_color = texture(TEXTURE, sample_uv);
		acc += vec4(sample_color.rgb * sample_color.a, sample_color.a);
	}
	acc /= float(TAPS);
	vec3 rgb = acc.a > 0.0 ? acc.rgb / acc.a : vec3(1.0);
	COLOR = vec4(rgb, acc.a) * vertex_tint;
}
