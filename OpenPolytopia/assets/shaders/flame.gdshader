shader_type spatial;
render_mode unshaded, shadows_disabled;

// The flame of a candle: it leans, stretches and shivers, the higher the more. The alpha of the model says how much: what is
// firm only gets brighter and darker, like the light in a pumpkin.

#include "paint.gdshaderinc"

uniform float lean = 0.055;
uniform float stretch = 0.16;
uniform float brightness = 1.25;
// How much each part of it, on its own, gets brighter and darker: for small lights that are far from each other.
uniform float twinkle = 0.0;

varying float phase;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  phase = dot(VERTEX, vec3(9.0, 23.0, 13.0));
  float free = 1.0 - COLOR.a;
  float time = TIME + MODEL_MATRIX[3].x * 1.7;
  // A slow draft, and the short shivers that go up along it.
  vec2 draft = vec2(sin(time * 1.3) + 0.5 * sin(time * 3.7 + 1.0), cos(time * 1.1) + 0.5 * sin(time * 4.3));
  vec2 shiver = vec2(sin(time * 9.0 - free * 4.0), cos(time * 11.0 - free * 4.0)) * 0.30;
  VERTEX.xz += (draft + shiver) * free * lean;
  VERTEX.xz *= 1.0 + 0.07 * sin(time * 8.3 - free * 3.0) * min(free * 4.0, 1.0);
  VERTEX.y *= 1.0 + stretch * (0.6 * sin(time * 2.3) * sin(time * 5.1) + 0.4 * sin(time * 7.9)) * free;
}

void fragment() {
  float glow;
  float stroke;
  float breath = 1.0 + 0.07 * sin(TIME * 7.3) * sin(TIME * 3.1) + 0.04 * sin(TIME * 13.7);
  ALBEDO = brush(UV, 1.0, glow, stroke) * brightness * breath * (1.0 + twinkle * sin(TIME * 2.2 + phase));
}
