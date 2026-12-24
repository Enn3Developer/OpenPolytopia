// What the sea and the land below it have in common: how far the shores are, and the strokes that move on the water.
// Shores come as bits, one for every neighbor: 1 +X, 2 -X, 4 +Z, 8 -Z, 16 +X+Z, 32 -X+Z, 64 +X-Z, 128 -X-Z.

#include "window.gdshaderinc"

float hash(float n) {
  return fract(sin(n * 127.1 + 11.7) * 43758.5453);
}

float land(int bits, int bit) {
  return (bits & bit) != 0 ? 0.0 : 4.0;
}

// Distance to the closest shore, continuous from one tile to the next.
float coast(vec2 p, int bits) {
  float d = 4.0;
  d = min(d, 0.5 - p.x + land(bits, 1));
  d = min(d, 0.5 + p.x + land(bits, 2));
  d = min(d, 0.5 - p.y + land(bits, 4));
  d = min(d, 0.5 + p.y + land(bits, 8));
  d = min(d, length(vec2(0.5, 0.5) - p) + land(bits, 16));
  d = min(d, length(vec2(-0.5, 0.5) - p) + land(bits, 32));
  d = min(d, length(vec2(0.5, -0.5) - p) + land(bits, 64));
  d = min(d, length(vec2(-0.5, -0.5) - p) + land(bits, 128));
  return d;
}

// Rows of short curved strokes that swell, travel and fade.
float ripples(vec2 at, float rows, float reach, float time) {
  float u = (at.x - at.y) * 0.7071;
  float v = (at.x + at.y) * 0.7071 * rows;
  float row = floor(v);
  float along = u * reach + hash(row) * 9.0 + time * 0.035 * (hash(row + 3.0) - 0.5);
  float cell = floor(along);
  float t = fract(along);
  float id = hash(row * 7.3 + cell * 13.1);
  float size = 0.30 + 0.35 * id;
  float x = (t - 0.5) / size;
  float arc = 0.5 + (hash(id * 91.0) - 0.5) * 0.45 + x * x * 0.55;
  float thick = 0.105 * (1.0 - smoothstep(0.30, 0.52, abs(x)));
  float line = 1.0 - smoothstep(thick * 0.55, thick, abs(fract(v) - arc));
  float life = smoothstep(0.15, 0.85, 0.5 + 0.5 * sin(time * 0.55 + id * 40.0));
  return line * step(0.001, thick) * life * step(0.34, id);
}
