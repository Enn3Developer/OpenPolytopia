shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

// How much is left of a wounded piece, on the band around the front of its stand: ivory set in dark wood, from left to right, with a
// notch for every five points. When not much is left the ivory turns red.

/** What is left, and what was left a moment ago: the difference stays there for a while, and then goes. */
instance uniform float health : hint_range(0.0, 1.0) = 1.0;
instance uniform float before : hint_range(0.0, 1.0) = 1.0;
/** How many notches would fit on the whole of it. */
instance uniform float notches = 2.0;

uniform vec3 ivory : source_color = vec3(0.98, 0.93, 0.80);
uniform vec3 alarm : source_color = vec3(0.90, 0.24, 0.17);
uniform vec3 groove : source_color = vec3(0.17, 0.11, 0.10);
uniform vec3 lost : source_color = vec3(0.93, 0.62, 0.22);
/** Below this somebody should do something about it. */
uniform float low = 0.34;
/** The band as it was carved: half of its angle, and how far its edges are from the middle. */
uniform float half_angle = 1.665;
uniform vec2 edges = vec2(0.184, 0.250);
/** How much closer to whoever looks at it it is than it seems, so that grass and trees never cover it. */
uniform float closer = 0.42;

varying vec3 place;

void vertex() {
  place = VERTEX;
  // The camera has no perspective: what comes closer stays where it is.
  VERTEX += inverse(mat3(MODEL_MATRIX)) * INV_VIEW_MATRIX[2].xyz * closer;
}

void fragment() {
  float around = (atan(place.x, place.z) - PI * 0.25) / half_angle * 0.5 + 0.5;
  float across = (length(place.xz) - edges.x) / (edges.y - edges.x);
  vec2 soft = fwidth(vec2(around, across));

  // The groove has a rim on all sides, and the ivory lies in it.
  float rim = 0.17;
  float inside = smoothstep(rim - soft.y, rim + soft.y, across) * smoothstep(rim - soft.y, rim + soft.y, 1.0 - across);
  float ends = 0.018;
  float along = (around - ends) / (1.0 - 2.0 * ends);
  float reach = max(health, 0.045);
  float full = 1.0 - smoothstep(reach - soft.x, reach + soft.x, along);
  float gone = 1.0 - smoothstep(before - soft.x, before + soft.x, along);
  inside *= smoothstep(-soft.x, soft.x, along) * smoothstep(-soft.x, soft.x, 1.0 - along);

  float mark = abs(fract(along * notches + 0.5) - 0.5) / max(notches, 0.001);
  float cut = (1.0 - smoothstep(0.004, 0.004 + soft.x * 1.4, mark)) * step(0.5 / notches, along) * step(along, 1.0 - 0.5 / notches);

  vec3 filling = mix(ivory, alarm, step(health, low));
  vec3 paint = mix(groove, lost, gone * inside);
  paint = mix(paint, filling, full * inside);
  ALBEDO = mix(paint, groove, cut * inside * 0.85);
}
