shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Flowers with a light in them: the paint of everything on the board, but what glows in it gets brighter and darker, and that goes around the
// tile from one flower to the next.

#define SCENERY
#include "paint.gdshaderinc"

uniform float breath : hint_range(0.0, 1.0) = 0.42;
uniform float pace = 1.5;
// How much of its light can be seen on the outside.
uniform float shine = 1.15;

varying float phase;

void vertex() {
  dye = INSTANCE_CUSTOM.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  vec2 place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
  place -= round(place);
  phase = atan(place.x, place.y);
  VERTEX = swing(VERTEX, MODEL_MATRIX, COLOR.a, TIME);
}

void fragment() {
  float glow;
  float stroke;
  vec3 paint = brush(UV, COLOR.r, glow, stroke);
  ALBEDO = paint * (1.0 - glow * 0.45);
  AO = COLOR.r;
  AO_LIGHT_AFFECT = 0.25;
  ROUGHNESS = clamp(0.62 - stroke * 0.5, 0.3, 1.0);
  SPECULAR = varnish;
  EMISSION = paint * glow * shine * (1.0 - breath * 0.5 + breath * 0.5 * sin(TIME * pace - phase)) + ALBEDO * from_window(NORMAL, VIEW_MATRIX) * mix(1.0, AO, AO_LIGHT_AFFECT);
}
