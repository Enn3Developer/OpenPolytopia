shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, shadows_disabled, cull_disabled;

// The dark of the room when the light comes from one side of the table: a veil over the whole picture that gets thicker away
// from there. It costs less than a lamp that knows how far everything is, and by day it isn't there at all.

// Where the light is, on the plane of the table.
uniform vec2 source = vec2(0.0);
// Its alpha is how thick the veil gets.
uniform vec4 dusk : source_color = vec4(0.0);
// From where it begins to where it can't get any darker.
uniform float near = 5.0;
uniform float far = 20.0;

void vertex() {
  POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

vec3 seen(vec2 screen, float depth, mat4 from_screen, mat4 from_view) {
  vec4 at = from_screen * vec4(screen * 2.0 - 1.0, depth, 1.0);
  return (from_view * vec4(at.xyz / at.w, 1.0)).xyz;
}

void fragment() {
  // The point of the table behind this pixel.
  vec3 eye = seen(SCREEN_UV, 1.0, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX);
  vec3 way = seen(SCREEN_UV, 0.5, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX) - eye;
  vec2 place = eye.xz - way.xz * (eye.y / way.y);
  ALBEDO = dusk.rgb;
  ALPHA = dusk.a * smoothstep(near, far, length(place - source));
}
