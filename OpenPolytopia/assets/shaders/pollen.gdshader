shader_type spatial;
render_mode unshaded, shadows_disabled;

// Grains of light that rise from the gaps around a tile, grow, wander and are gone. How still a grain stands in the wind says when it's its turn.

#define SCENERY
#include "paint.gdshaderinc"

// Seconds from the ground to where they go out, and how high that is.
uniform float life = 5.5;
uniform float rise = 0.62;
uniform float drift = 0.055;
// As large as the forge makes them: they shrink to nothing.
uniform float size = 0.0115;

void vertex() {
  dye = INSTANCE_CUSTOM.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  float turn = 1.0 - COLOR.a;
  float t = fract(TIME / life + turn + fract(MODEL_MATRIX[3].x * 0.37 + MODEL_MATRIX[3].z * 0.61));
  VERTEX -= NORMAL * size * (1.0 - smoothstep(0.0, 0.14, t) * (1.0 - smoothstep(0.55, 1.0, t)));
  VERTEX += vec3(sin(t * 8.0 + turn * 41.0) * drift, rise * t, cos(t * 6.5 + turn * 23.0) * drift) * vec3(t, 1.0, t);
}

void fragment() {
  float glow;
  float stroke;
  ALBEDO = brush(UV, 1.0, glow, stroke) * 1.2;
}
