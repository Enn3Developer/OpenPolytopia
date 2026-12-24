shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The paint of the scenery, on something that hangs from nowhere: a slow wind takes the clouds around their place.

#define SCENERY
#include "paint.gdshaderinc"

// The board leaves this much room around them, see BoardRenderer.Clouds.cs.
uniform float roam = 0.30;

void vertex() {
  float seed = INSTANCE_CUSTOM.a;
  dye = INSTANCE_CUSTOM.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  // The clouds of a bank share their seed, and so their way.
  float t = TIME * 0.16 + seed * 40.0;
  vec3 drift = vec3(sin(t) * 0.8 + sin(t * 2.3 + 1.7) * 0.2, 0.0, cos(t * 0.73 + seed * 11.0) * 0.8 + sin(t * 1.9) * 0.2) * roam;
  drift.y = sin(t * 3.1) * 0.035;
  VERTEX += inverse(mat3(MODEL_MATRIX)) * drift;
}

void fragment() {
  float glow;
  float stroke;
  vec3 paint = brush(UV, COLOR.r, glow, stroke);
  ALBEDO = paint;
  AO = COLOR.r;
  AO_LIGHT_AFFECT = 0.25;
  ROUGHNESS = 0.85;
  SPECULAR = varnish * 0.4;
  EMISSION = ALBEDO * from_window(NORMAL, VIEW_MATRIX) * mix(1.0, AO, AO_LIGHT_AFFECT);
}
