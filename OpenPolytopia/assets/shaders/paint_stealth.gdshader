shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, depth_draw_always;

// Pieces that hide: painted like the others but half dissolved, with a cold light on the rim.

#include "paint.gdshaderinc"

uniform vec4 rim_color : source_color = vec4(0.72, 0.62, 0.96, 1.0);
uniform float presence : hint_range(0.0, 1.0) = 0.68;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
}

void fragment() {
  float glow;
  float stroke;
  vec3 paint = brush(UV, COLOR.r, glow, stroke);
  float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.2);
  ALBEDO = mix(paint, rim_color.rgb, 0.18 + rim * 0.5);
  EMISSION = rim_color.rgb * rim * 0.55 + paint * glow * glow_energy + ALBEDO * from_window(NORMAL, VIEW_MATRIX);
  ROUGHNESS = 0.5;
  SPECULAR = varnish;
  ALPHA = clamp(presence + rim * 0.3, 0.0, 1.0);
}
