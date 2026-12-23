shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, shadows_disabled;

// Bubbles of poison that swell at the feet of a piece, come up and burst. The model has one in the middle of every sixth
// of a circle, and each of them keeps its own time.

#include "paint.gdshaderinc"

const float COUNT = 6.0;

uniform float distance_out = 0.235;
uniform float start_height = 0.07;
uniform float rise = 0.42;
uniform float speed = 0.42;
uniform float shine = 0.45;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;

  float slice = floor((atan(VERTEX.x, VERTEX.z) / TAU + 1.0) * COUNT);
  float angle = (slice + 0.5) / COUNT * TAU;
  vec3 middle = vec3(sin(angle) * distance_out, start_height, cos(angle) * distance_out);
  float life = fract(TIME * speed + fract(sin(mod(slice, COUNT) * 12.9898 + 4.1) * 43758.5453));
  // It grows, drifts inwards while it goes up, and is gone in a blink.
  float size = smoothstep(0.0, 0.25, life) * (1.0 - smoothstep(0.90, 1.0, life));
  vec3 sway = vec3(sin(life * 9.0 + slice), 0.0, cos(life * 7.0 + slice * 2.0)) * 0.018;
  VERTEX = middle * vec3(1.0 - life * 0.25, 1.0, 1.0 - life * 0.25) + vec3(0.0, life * rise, 0.0) + sway + (VERTEX - middle) * size;
}

void fragment() {
  float glow;
  float stroke;
  vec3 paint = brush(UV, COLOR.r, glow, stroke);
  ALBEDO = paint;
  ROUGHNESS = 0.35;
  SPECULAR = 0.6;
  EMISSION = paint * shine + ALBEDO * from_window(NORMAL, VIEW_MATRIX);
}
