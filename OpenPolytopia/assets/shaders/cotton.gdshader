shader_type spatial;
render_mode diffuse_burley, specular_disabled;

// Smoke made of cotton wool: tufts that come out small and black, with a glow below them, and get larger and lighter on their way up, until
// there is nothing left of them. In the model all of them lie in the same place, and how still they stand in the wind says whose turn it is.

#define SCENERY
#include "paint.gdshaderinc"

uniform vec3 soot : source_color = vec3(0.20, 0.175, 0.20);
uniform vec3 wool : source_color = vec3(0.70, 0.68, 0.71);
uniform vec3 ember : source_color = vec3(1.0, 0.40, 0.10);
// Seconds from the fire to where they are gone, how high that is, and how large they are on their way.
uniform float life = 6.0;
uniform float height = 1.15;
uniform float size = 0.155;
uniform float drift = 0.10;

varying float up;
varying float below;

void vertex() {
  dye = vec3(1.0);
  shade_jitter = 1.0;
  // The game tells how much of it there is already.
  float share = INSTANCE_CUSTOM.r;
  float turn = 1.0 - COLOR.a;
  float t = fract(TIME / life + turn + INSTANCE_CUSTOM.a * 3.1);
  vec3 out_of_it = normalize(VERTEX);
  float large = mix(0.42, 1.0, smoothstep(0.0, 0.55, t)) * smoothstep(0.0, 0.10, t) * (1.0 - smoothstep(0.66, 1.0, t));
  // Pulled apart by hand, each of them in another way, and never still.
  float tufts = 0.13 * sin(out_of_it.x * 5.0 + turn * 37.0 + TIME * 0.7) + 0.11 * sin(out_of_it.y * 6.0 - turn * 23.0 + TIME * 0.5) + 0.10 * sin(out_of_it.z * 5.5 + turn * 51.0);
  VERTEX = out_of_it * size * large * (1.0 + tufts) * mix(0.55, 1.0, share) * smoothstep(0.0, 0.2, share);
  VERTEX += vec3(sin(t * 5.0 + turn * 40.0) * drift * (0.35 + t), height * t * share + 0.02, cos(t * 4.3 + turn * 29.0) * drift * (0.35 + t));
  // The wind comes from the same side for all of them.
  VERTEX.x += t * t * 0.20 * share;
  up = t;
  below = -out_of_it.y;
  grain_position = out_of_it * 0.5 + vec3(turn * 9.0);
  grain_normal = out_of_it;
}

void fragment() {
  float fiber = texture(grain, grain_position.xz * 1.7 + grain_position.y).r - 0.5;
  vec3 paint = mix(soot, wool, smoothstep(0.08, 0.92, up)) * (1.0 + fiber * 0.34);
  ALBEDO = paint;
  ROUGHNESS = 1.0;
  // The fire lights it from below.
  EMISSION = ember * (1.0 - smoothstep(0.02, 0.42, up)) * (0.10 + 0.90 * smoothstep(-0.25, 0.70, below)) + paint * from_window(NORMAL, VIEW_MATRIX);
}
