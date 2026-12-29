shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;
uniform float strength;

void fragment() {
	vec3 seen = texture(screen, SCREEN_UV).rgb;
	COLOR = vec4(mix(seen, 1.0 - seen, strength), 1.0);
}
