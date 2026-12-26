shader_type spatial;
render_mode unshaded, shadows_disabled, blend_add, depth_draw_never;

// Light that finds its way out through the gaps around a tile that lies face down: strongest at the edge, gone after a few fingers, and never the
// same all the way around.

uniform vec3 one : source_color = vec3(0.42, 0.94, 0.82);
uniform vec3 other : source_color = vec3(0.79, 0.55, 1.0);
uniform float strength = 0.75;
// Flowers take their time, embers don't.
uniform float pace = 1.0;

// The game tells how much of it is there already.
varying float share;
varying vec2 place;

void vertex() {
  share = INSTANCE_CUSTOM.r;
  place = VERTEX.xz;
}

void fragment() {
  vec2 left = vec2(0.4925) - abs(place);
  float away = min(left.x, left.y);
  float around = atan(place.x, place.y);
  float strong = exp(-away * 46.0) + exp(-away * 11.0) * 0.40;
  // It wanders slowly from one side to the other, and breathes with the flowers.
  float time = TIME * pace;
  float wander = 0.62 + 0.38 * sin(around * 2.0 + time * 0.55) * sin(around * 3.0 - time * 0.31 + 1.7);
  float breath = 0.84 + 0.16 * sin(time * 1.5 - around);
  ALBEDO = mix(one, other, 0.5 + 0.5 * sin(around * 1.0 + time * 0.4));
  ALPHA = clamp(strong * wander * breath * strength, 0.0, 1.0) * share;
}
