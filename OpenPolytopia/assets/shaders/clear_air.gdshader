// cspell:ignore premul
shader_type canvas_item;
render_mode blend_premul_alpha;

// What a viewport without a background sees, laid over everything else. There, light is multiplied by how much of a pixel it
// covers before it becomes a color, and the edges would shine: here every color is found again before it's put on top.

vec3 to_light(vec3 color) {
  return mix(pow((color + vec3(0.055)) / 1.055, vec3(2.4)), color / 12.92, lessThan(color, vec3(0.04045)));
}

vec3 to_color(vec3 light) {
  return mix(1.055 * pow(light, vec3(1.0 / 2.4)) - 0.055, light * 12.92, lessThan(light, vec3(0.0031308)));
}

void fragment() {
  vec4 seen = texture(TEXTURE, UV);
  COLOR = seen.a <= 0.0 ? vec4(0.0) : vec4(to_color(min(to_light(seen.rgb) / seen.a, vec3(1.0))) * seen.a, seen.a);
}
