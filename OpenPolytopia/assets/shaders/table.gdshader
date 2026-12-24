shader_type spatial;
render_mode diffuse_burley, specular_disabled;

// The gaming mat under the board: felt, a printed wind rose and a pool of light that dies towards the edges.

#include "window.gdshaderinc"

uniform vec3 felt_color : source_color = vec3(0.263, 0.416, 0.408);
uniform vec3 print_color : source_color = vec3(0.420, 0.557, 0.525);
uniform vec3 dark_color : source_color = vec3(0.075, 0.125, 0.137);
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

// The light of a flame: strong at its feet, gone after a few hands, and never still.
float flicker(float away) {
  float breath = 1.0 + 0.030 * sin(TIME * 7.3) * sin(TIME * 3.1) + 0.018 * sin(TIME * 13.7 + 1.3);
  return breath / (1.0 + away * away * 0.075) * (1.0 - smoothstep(9.0, 26.0, away));
}

void fragment() {
  vec2 p = world.xz - center;
  float r = length(p);
  float fiber = texture(grain, world.xz * 0.9).r * 0.5 + texture(grain, world.zx * 2.3 + 0.37).r * 0.5 - 0.5;
  // Most of the table has nothing printed on it.
  float printed = r > reach * 1.10 && r < reach * 1.92 ? prints(p, r) : 0.0;

  vec3 cloth = mix(felt_color, print_color, printed * 0.55);
  cloth *= 1.0 + fiber * 0.16;
  // The lamp hangs over the board.
  cloth = mix(cloth, cloth * lamp_color, 1.0 - smoothstep(reach * 0.55, reach * 1.55, r));
  float fade = smoothstep(reach * 0.85, reach * spread, r);
  ALBEDO = mix(cloth, dark_color, fade);
  EMISSION = ALBEDO * from_window(NORMAL, VIEW_MATRIX);
  if (candlelight.r > 0.0) EMISSION += cloth * candlelight * flicker(length(world.xz - candle));
  if (lantern_light.r > 0.0) EMISSION += cloth * lantern_light * flicker(length(world.xz - lantern) * 1.9);
  ROUGHNESS = 1.0;
}
