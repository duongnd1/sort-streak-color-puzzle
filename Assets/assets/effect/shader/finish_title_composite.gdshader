shader_type canvas_item;
render_mode unshaded;
uniform sampler2D face_mask : filter_linear, repeat_disable;
uniform sampler2D outline_mask : filter_linear, repeat_disable;
uniform sampler2D shadow_mask : filter_linear, repeat_disable;
uniform vec2 texture_size = vec2(704.0, 201.0);
uniform vec4 face_color : source_color = vec4(1.0);
uniform vec4 outline_color : source_color = vec4(0.0);
uniform vec4 shadow_color : source_color = vec4(0.0);
uniform vec4 inner_color : source_color = vec4(0.996078, 0.643137, 0.380392, 1.0);
uniform bool inner_shadows = false;
uniform float shadow_sigma = 9.6;
uniform vec2 shadow_offset = vec2(0.0, 3.2);

float inner_blur(vec2 uv, float sigma) {
	float sum = 0.0;
	float weight_sum = 0.0;
	for (int y = -3; y <= 3; y++) {
		for (int x = -3; x <= 3; x++) {
			vec2 delta = vec2(float(x), float(y)) * sigma;
			float weight = exp(-dot(delta, delta) / (2.0 * sigma * sigma));
			sum += texture(face_mask, uv + delta / texture_size).a * weight;
			weight_sum += weight;
		}
	}
	return sum / weight_sum;
}

void fragment() {
	float face = texture(face_mask, UV).a;
	float outline = texture(outline_mask, UV).a;
	vec4 result = vec4(0.0);
	if (shadow_color.a > 0.0) {
		float sum = 0.0;
		float weight_sum = 0.0;
		for (int i = -8; i <= 8; i++) {
			float distance = float(i) * shadow_sigma * 0.375;
			float weight = exp(-distance * distance / (2.0 * shadow_sigma * shadow_sigma));
			sum += texture(shadow_mask, UV + (vec2(0.0, distance) - shadow_offset) / texture_size).a * weight;
			weight_sum += weight;
		}
		result = vec4(shadow_color.rgb * shadow_color.a, shadow_color.a) * (sum / weight_sum);
	}
	float border_alpha = outline * outline_color.a;
	result = vec4(outline_color.rgb * border_alpha, border_alpha) + result * (1.0 - border_alpha);
	vec3 fill = face_color.rgb;
	if (inner_shadows) {
		vec2 shifted = UV - vec2(0.0, -1.6) / texture_size;
		fill = mix(fill, inner_color.rgb, clamp(1.0 - inner_blur(shifted, 1.6), 0.0, 1.0) * inner_color.a);
		fill = mix(fill, inner_color.rgb, clamp(1.0 - inner_blur(shifted, 0.8), 0.0, 1.0) * inner_color.a);
	}
	float face_alpha = face * face_color.a;
	result = vec4(fill * face_alpha, face_alpha) + result * (1.0 - face_alpha);
	COLOR = result.a > 0.0 ? vec4(result.rgb / result.a, result.a) : vec4(0.0);
}
