shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, shadows_disabled;

#include "paint.gdshaderinc"
#include "marker.gdshaderinc"

uniform float shine = 0.35;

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
  vec3 paint = brush(UV, COLOR.r, glow, stroke);
  ALBEDO = paint;
  ROUGHNESS = 0.55;
  SPECULAR = varnish;
  EMISSION = paint * max(shine, glow * glow_energy) + ALBEDO * from_window(NORMAL, VIEW_MATRIX);
}
