shader_type canvas_item;
render_mode unshaded;
uniform float radius = 12.8;
uniform vec2 texture_size = vec2(704.0, 201.0);

void fragment() {
	float alpha = texture(TEXTURE, UV).a;
	for (int i = 0; i < 64; i++) {
		float angle = float(i) * 6.28318530718 / 64.0;
		alpha = max(alpha, texture(TEXTURE, UV + vec2(cos(angle), sin(angle)) * radius / texture_size).a);
	}
	COLOR = vec4(1.0, 1.0, 1.0, alpha);
}
