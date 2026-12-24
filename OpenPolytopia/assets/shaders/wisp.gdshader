shader_type spatial;
render_mode diffuse_lambert, specular_disabled, shadows_disabled, depth_draw_never;

// Smoke of a candle and steam of a mug: a ribbon that leaves the table, winds on its way up and is gone. The model is a
// spindle one high and one wide, and the game tells how old it is.

// From 0, when nothing has come out yet, to 1.
instance uniform float age : hint_range(0.0, 1.0) = 0.0;
instance uniform float seed = 0.0;

uniform vec3 color : source_color = vec3(0.93, 0.93, 0.95);
uniform float strength : hint_range(0.0, 1.0) = 0.6;
// Seconds it lives, the same as in the game, and for how many of them something keeps coming out.
uniform float life = 2.6;
uniform float breath = 1.0;
uniform float speed = 0.62;
uniform float width = 0.10;
uniform float winding = 0.10;

varying float fade;

void vertex() {
  float time = age * life;
  // The head goes up at once, the tail when nothing comes out any more.
  float up = mix(speed * max(time - breath, 0.0), speed * time, VERTEX.y);
  float high = up / (speed * life);
  vec2 sway = vec2(sin(up * 7.5 - time * 2.6 + seed * 6.28), cos(up * 5.5 - time * 2.1 + seed * 11.0)) * winding * high;
  VERTEX = vec3(VERTEX.x * width * (0.35 + 1.5 * high) + sway.x, up, VERTEX.z * width * (0.35 + 1.5 * high) + sway.y);
  fade = (1.0 - smoothstep(0.45, 1.0, age)) * (1.0 - 0.65 * high);
}

void fragment() {
  ALBEDO = color;
  // Its edges are as soft as they are thin.
  ALPHA = strength * fade * pow(clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.6);
}
