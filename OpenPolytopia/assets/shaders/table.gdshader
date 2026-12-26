shader_type spatial;
render_mode diffuse_burley, specular_disabled;

// The cloth under the board: felt, what is woven into it, and a pool of light that dies towards the edges.

#include "window.gdshaderinc"

uniform vec3 felt_color : source_color = vec3(0.263, 0.416, 0.408);
uniform vec3 print_color : source_color = vec3(0.420, 0.557, 0.525);
uniform vec3 dark_color : source_color = vec3(0.075, 0.125, 0.137);
// What a cloth of another color does to the dark at the end of the table.
uniform vec3 hue = vec3(1.0);
// How much of its color a warm cloth loses in the light of a flame, which would set it on fire otherwise.
uniform float calm = 0.0;
// A wind rose around the board, nothing at all, checks, stars, waves or diamonds: the same order as in TableLook.
uniform int weave = 0;
uniform vec3 lamp_color = vec3(1.42, 1.28, 1.04);
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
// Set by the game: middle of the board and distance from it to a corner.
uniform vec2 center = vec2(0.0);
uniform float reach = 8.0;
// How far the light of the lamp gets, compared with that.
uniform float spread = 2.7;
// Where the candle stands, and what it does to the cloth around it.
uniform vec2 candle = vec2(0.0);
uniform vec3 candlelight = vec3(0.0);
// The same for a pumpkin with a light in it.
uniform vec2 lantern = vec2(0.0);
uniform vec3 lantern_light = vec3(0.0);

varying vec3 world;

void vertex() {
  world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// How soft an edge has to be not to look jagged. The limit is for the pixels at the end of the print, where the ones next to
// them don't know how far they are.
float softness(float d) {
  return min(fwidth(d), 0.25) + 0.002;
}

float line(float d, float w) {
  float soft = softness(d);
  return 1.0 - smoothstep(w, w + soft, abs(d));
}

float fill(float d) {
  float soft = softness(d);
  return 1.0 - smoothstep(-soft, soft, d);
}

// One long diamond ray of the wind rose; p is already turned so the ray points along +Y.
float ray(vec2 p, float inner, float outer, float half_width) {
  float t = clamp((p.y - inner) / (outer - inner), 0.0, 1.0);
  float w = half_width * (t < 0.22 ? t / 0.22 : (1.0 - t) / 0.78);
  return fill(max(abs(p.x) - w, max(inner - p.y, p.y - outer)));
}

// Rings, ticks and rays around the board.
float prints(vec2 p, float r) {
  float angle = atan(p.x, p.y);
  float ring = max(line(r - reach * 1.16, 0.035), line(r - reach * 1.20, 0.012));
  ring = max(ring, max(line(r - reach * 1.52, 0.018), line(r - reach * 1.56, 0.05)));
  float ticks = line(sin(angle * 36.0) * r / 36.0, 0.022) * step(reach * 1.46, r) * step(r, reach * 1.52);
  float sector = 6.2831853 / 8.0;
  float a = mod(angle + sector * 0.5, sector) - sector * 0.5;
  float which = mod(floor((angle + sector * 0.5) / sector), 2.0);
  vec2 q = vec2(sin(a), cos(a)) * r;
  float rays = ray(q, reach * 1.20, reach * (which > 0.5 ? 1.44 : 1.86), reach * (which > 0.5 ? 0.035 : 0.055));
  return clamp(ring + ticks + rays, 0.0, 1.0);
}

// Whoever sits at the table looks at the board from one of its corners, and the cloth lies straight for them.
vec2 straight(vec2 p) {
  return vec2(p.x - p.y, p.x + p.y) * 0.70710678;
}

// Bands of two colors, 0 and 1, as wide as each other. Where they are too thin to be told apart they are something in between.
vec2 bands(vec2 q, vec2 pixel) {
  vec2 soft = pixel * 2.0 + 0.002;
  vec2 wave = abs(fract(q) - 0.5) * 2.0;
  return mix(smoothstep(vec2(0.5) - soft, vec2(0.5) + soft, wave), vec2(0.5), smoothstep(vec2(0.4), vec2(1.0), soft));
}

// For a picnic.
float checks(vec2 p, float pixel) {
  const float WIDE = 2.1;
  vec2 b = bands(p / WIDE, vec2(pixel / WIDE));
  return (b.x + b.y) * 0.5;
}

float chance(vec2 cell) {
  return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

// Scattered by hand, all different.
float stars(vec2 p, float pixel) {
  const float CELL = 2.3, SECTOR = 1.2566371;
  vec2 cell = floor(p / CELL);
  float luck = chance(cell);
  if (luck < 0.18) return 0.0;
  float turn = chance(cell + 7.7) * SECTOR;
  float size = mix(0.20, 0.46, luck * luck);
  vec2 q = p - (cell + 0.5 + (vec2(chance(cell + 3.1), chance(cell + 5.3)) - 0.5) * 0.5) * CELL;
  float angle = abs(mod(atan(q.x, q.y) + turn, SECTOR) - SECTOR * 0.5);
  q = length(q) * vec2(sin(angle), cos(angle));
  // From the tip of a point to the corner between two of them.
  float d = dot(q - vec2(0.0, size), vec2(0.951, 0.309));
  return 1.0 - smoothstep(-pixel, pixel, d);
}

// Rows of waves, each in front of the one behind it.
float waves(vec2 p, float pixel) {
  const float WIDE = 1.15, THICK = 0.045;
  p /= WIDE;
  float soft = pixel / WIDE;
  float front = floor((p.y + 1.0) * 2.0);
  for (float i = 0.0; i < 5.0; i++) {
    float row = front - i;
    float d = length(vec2(mod(p.x + mod(row, 2.0) + 1.0, 2.0) - 1.0, p.y - row * 0.5));
    if (d > 1.0) continue;
    float ring = abs(fract(d / 0.27 + 0.42) - 0.5) * 0.27;
    float drawn = 1.0 - smoothstep(THICK, THICK + soft * 1.5, ring);
    return mix(drawn, 0.35, smoothstep(0.10, 0.30, soft)) * step(0.10, d);
  }
  return 0.0;
}

// The pattern of old sweaters.
float diamonds(vec2 p, float pixel) {
  const vec2 SIDE = vec2(1.5, 2.2);
  vec2 q = vec2(p.x / SIDE.x + p.y / SIDE.y, p.x / SIDE.x - p.y / SIDE.y) * 0.5;
  vec2 b = bands(q, vec2(pixel * 0.5 * (1.0 / SIDE.x + 1.0 / SIDE.y)));
  float light = b.x * (1.0 - b.y) + b.y * (1.0 - b.x);
  // A thread goes through the middle of them.
  vec2 middle = abs(fract(q * 2.0) - 0.5) * 0.5;
  float thin = 0.013, soft = pixel * 0.45;
  vec2 thread = 1.0 - smoothstep(vec2(thin), vec2(thin + soft), 0.25 - middle);
  float stitches = max(thread.x * step(abs(fract(q.y * 8.0) - 0.5), 0.30), thread.y * step(abs(fract(q.x * 8.0) - 0.5), 0.30));
  return mix(light * 0.62, 1.0, stitches * (1.0 - smoothstep(0.06, 0.20, soft)));
}

// The light of a flame: strong at its feet, gone after a few hands, and never still.
float flicker(float away) {
  float breath = 1.0 + 0.030 * sin(TIME * 7.3) * sin(TIME * 3.1) + 0.018 * sin(TIME * 13.7 + 1.3);
  return breath / (1.0 + away * away * 0.075) * (1.0 - smoothstep(9.0, 26.0, away));
}

void fragment() {
  vec2 p = world.xz - center;
  float r = length(p);
  float fiber = texture(grain, world.xz * 0.9).r * 0.5 + texture(grain, world.zx * 2.3 + 0.37).r * 0.5 - 0.5;
  // Most of the table has nothing printed on it. Whatever covers all of it can't be seen below the board, and in the dark.
  float printed = 0.0;
  float pixel = max(length(dFdx(world.xz)), length(dFdy(world.xz))) * 0.75;
  if (weave == 0) printed = r > reach * 1.10 && r < reach * 1.92 ? prints(p, r) : 0.0;
  else if (weave > 1 && r > reach * 0.70 && r < reach * spread) {
    vec2 q = straight(p);
    printed = weave == 2 ? checks(q, pixel) : weave == 3 ? stars(q, pixel) : weave == 4 ? waves(q, pixel) : diamonds(q, pixel);
  }

  vec3 cloth = mix(felt_color, print_color, printed * 0.55);
  cloth *= 1.0 + fiber * 0.16;
  // The lamp hangs over the board.
  cloth = mix(cloth, cloth * lamp_color, 1.0 - smoothstep(reach * 0.55, reach * 1.55, r));
  float fade = smoothstep(reach * 0.85, reach * spread, r);
  ALBEDO = mix(cloth, dark_color * hue, fade);
  EMISSION = ALBEDO * from_window(NORMAL, VIEW_MATRIX);
  vec3 warm = mix(cloth, vec3(dot(cloth, vec3(0.35, 0.50, 0.15))), calm);
  if (candlelight.r > 0.0) EMISSION += warm * candlelight * flicker(length(world.xz - candle));
  if (lantern_light.r > 0.0) EMISSION += warm * lantern_light * flicker(length(world.xz - lantern) * 1.9);
  ROUGHNESS = 1.0;
}
