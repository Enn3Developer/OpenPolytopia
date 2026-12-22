shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled;

// The land of the city in question: a thin coat of paint over its tiles, with the strokes of the brush in it.

#include "paint.gdshaderinc"

uniform float strength : hint_range(0.0, 1.0) = 0.30;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  grain_normal = vec3(0.0, 1.0, 0.0);
}

void fragment() {
  float glow;
  float stroke;
  ALBEDO = brush(UV, 1.0, glow, stroke);
  ALPHA = clamp(strength + stroke * 0.25, 0.0, 1.0) * tint.a;
}
