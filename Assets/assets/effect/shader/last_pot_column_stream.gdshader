shader_type canvas_item;
render_mode blend_add;

uniform float stream_progress : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	float center_y = mix(1.1, -0.1, stream_progress);
	float stream_y = (UV.y - center_y) / 0.2 + 0.5;
	float inside = step(0.0, stream_y) * step(stream_y, 1.0);
	float stream_alpha = texture(TEXTURE, vec2(UV.x, clamp(stream_y, 0.0, 1.0))).a;
	COLOR.a *= stream_alpha * inside;
}
