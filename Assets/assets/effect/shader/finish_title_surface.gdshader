shader_type canvas_item;
render_mode unshaded;
varying vec4 tint;
void vertex() { tint = COLOR; }
void fragment() {
	vec4 cached = texture(TEXTURE, UV);
	if (cached.a > 0.0) { cached.rgb /= cached.a; }
	COLOR = cached * tint;
}
