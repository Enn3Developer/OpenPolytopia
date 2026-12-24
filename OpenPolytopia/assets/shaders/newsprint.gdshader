shader_type canvas_item;

// A picture as newspapers print them: one ink, and dots that get larger where it's darker.

uniform vec4 ink : source_color = vec4(0.2, 0.145, 0.114, 1.0);
/** Rows of dots from the top to the bottom. */
uniform float rows = 58.0;

void fragment() {
	vec4 picture = texture(TEXTURE, UV);
	float shape = 1.0 / max(TEXTURE_PIXEL_SIZE.x / TEXTURE_PIXEL_SIZE.y, 0.001);
	vec2 at = UV * vec2(rows * shape, rows);
	// The screen is turned by half a right angle, so that nobody notices the rows.
	vec2 turned = vec2(at.x + at.y, at.y - at.x) * 0.7071;
	float distance_to_dot = length(fract(turned) - 0.5);
	float light = smoothstep(0.06, 0.92, dot(picture.rgb, vec3(0.299, 0.587, 0.114)));
	float radius = sqrt(1.0 - light) * 0.76;
	float soft = fwidth(distance_to_dot) * 0.8;
	float covered = 1.0 - smoothstep(radius - soft, radius + soft, distance_to_dot);
	COLOR = vec4(ink.rgb, covered * smoothstep(0.35, 0.65, picture.a) * COLOR.a);
}
