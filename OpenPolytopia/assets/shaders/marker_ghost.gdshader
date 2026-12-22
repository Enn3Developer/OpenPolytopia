shader_type spatial;
render_mode unshaded, depth_test_disabled, shadows_disabled;

// Second pass of the markers: a faint print of the part hidden behind trees, houses and mountains.

#include "paint.gdshaderinc"
#include "marker.gdshaderinc"

uniform float strength : hint_range(0.0, 1.0) = 0.42;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  VERTEX = pose(VERTEX, TIME);
}

void fragment() {
  float glow;
  float stroke;
  ALBEDO = brush(UV, 1.0, glow, stroke);
  ALPHA = strength * tint.a;
}
