shader_type canvas_item;
render_mode unshaded;
uniform float sigma = 9.6;
uniform vec2 texture_size = vec2(704.0, 201.0);

void fragment() {
	float sum = 0.0;
	float weight_sum = 0.0;
	for (int i = -8; i <= 8; i++) {
		float distance = float(i) * sigma * 0.375;
		float weight = exp(-distance * distance / (2.0 * sigma * sigma));
		sum += texture(TEXTURE, UV + vec2(distance, 0.0) / texture_size).a * weight;
		weight_sum += weight;
	}
	COLOR = vec4(1.0, 1.0, 1.0, sum / weight_sum);
}
