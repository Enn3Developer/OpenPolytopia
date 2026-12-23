shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "paint.gdshaderinc"

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  VERTEX = swing(VERTEX, MODEL_MATRIX, COLOR.a, TIME);
}

void fragment() {
  float glow;
  float stroke;
  vec3 paint = brush(UV, COLOR.r, glow, stroke);
  ALBEDO = paint * (1.0 - glow * 0.5);
  AO = COLOR.r;
  AO_LIGHT_AFFECT = 0.25;
  ROUGHNESS = clamp(0.62 - stroke * 0.5, 0.3, 1.0);
  SPECULAR = varnish;
  EMISSION = paint * glow * glow_energy + flash.rgb * flash.a * 0.4 + ALBEDO * from_window(NORMAL, VIEW_MATRIX) * mix(1.0, AO, AO_LIGHT_AFFECT);
}
