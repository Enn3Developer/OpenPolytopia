shader_type spatial;
render_mode unshaded, shadows_disabled, depth_draw_never;

// The dark around the feet of something, which the game has drawn from its outline. It says how much of it is left while the thing is in the air.

instance uniform float share : hint_range(0.0, 1.0) = 1.0;

uniform sampler2D stain : hint_default_black, filter_linear, repeat_disable;
uniform vec3 color : source_color = vec3(0.055, 0.035, 0.075);
uniform float strength : hint_range(0.0, 1.0) = 0.78;

void fragment() {
  ALBEDO = color;
  ALPHA = texture(stain, UV).r * strength * share;
}
