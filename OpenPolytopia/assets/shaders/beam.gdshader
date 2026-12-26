shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// The light of a lighthouse: a flat sheet that goes around, and only adds to what is below it. How firm a point of the model is says
// how bright the light is there, so it fades out by itself along the way and towards the sides.

uniform sampler2D palette : source_color, filter_nearest, repeat_disable;
uniform float strength : hint_range(0.0, 1.0) = 0.55;
uniform float turn_speed = 0.42;

void vertex() {
  float a = TIME * turn_speed;
  VERTEX.xz = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * VERTEX.xz;
}

void fragment() {
  ALBEDO = texture(palette, UV).rgb;
  ALPHA = COLOR.a * strength;
}
