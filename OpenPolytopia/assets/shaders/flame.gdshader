shader_type spatial;
render_mode unshaded, shadows_disabled;

// The flame of a candle: it leans, stretches and shivers, the higher the more. The alpha of the model says how much.

#include "paint.gdshaderinc"

uniform float lean = 0.055;
uniform float stretch = 0.16;
uniform float brightness = 1.25;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  float free = 1.0 - COLOR.a;
  float time = TIME + MODEL_MATRIX[3].x * 1.7;
  // A slow draft, and the short shivers that go up along it.
  vec2 draft = vec2(sin(time * 1.3) + 0.5 * sin(time * 3.7 + 1.0), cos(time * 1.1) + 0.5 * sin(time * 4.3));
  vec2 shiver = vec2(sin(time * 9.0 - free * 4.0), cos(time * 11.0 - free * 4.0)) * 0.30;
  VERTEX.xz += (draft + shiver) * free * lean;
  VERTEX.xz *= 1.0 + 0.07 * sin(time * 8.3 - free * 3.0);
  VERTEX.y *= 1.0 + stretch * (0.6 * sin(time * 2.3) * sin(time * 5.1) + 0.4 * sin(time * 7.9)) * free;
}

void fragment() {
  float glow;
  float stroke;
  ALBEDO = brush(UV, 1.0, glow, stroke) * brightness;
}
