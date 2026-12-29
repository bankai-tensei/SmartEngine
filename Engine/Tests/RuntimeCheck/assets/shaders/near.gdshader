shader_type spatial;
render_mode unshaded, fog_disabled;
#include "depth.gdshaderinc"
// Paints what is closer than `reach` and faces the camera.
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D normal_map : hint_normal_roughness_texture, repeat_disable, filter_nearest;
uniform vec3 color : source_color = vec3(1.0, 0.0, 0.0);
uniform float reach = 10.0;
uniform float strength;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
	vec3 normal = normalize(texture(normal_map, SCREEN_UV).xyz * 2.0 - 1.0);
	ALBEDO = color;
	ALPHA = strength * step(metres(texture(depth_map, SCREEN_UV).r, SCREEN_UV, INV_PROJECTION_MATRIX), reach) * step(0.9, normal.z);
}
