shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "paint.gdshaderinc"

// Turns the whole piece around its own Z axis, for sails and wheels.
uniform float turn_speed = 0.0;

void vertex() {
  // Batched pieces carry their tint in the custom data, alpha is a per-piece random seed.
  float seed = INSTANCE_CUSTOM.a;
  dye = seed > 0.0 ? INSTANCE_CUSTOM.rgb : tint.rgb;
  shade_jitter = seed > 0.0 ? 1.0 + (fract(seed * 7.31) - 0.5) * 0.09 : 1.0;
  grain_position = VERTEX + vec3(seed * 13.7, 0.0, seed * 29.3);
  grain_normal = NORMAL;
  if (turn_speed != 0.0) {
    float a = TIME * turn_speed;
    mat2 turn = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a)));
    VERTEX.xy = turn * VERTEX.xy;
    NORMAL.xy = turn * NORMAL.xy;
  }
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
  EMISSION = paint * glow * glow_energy + flash.rgb * flash.a * 0.4;
}
