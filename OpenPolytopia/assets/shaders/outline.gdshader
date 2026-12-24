shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, shadows_disabled;

// Second pass of the figurines: a line of ink around the whole piece, to tell it from the houses and trees behind it.

#include "outline.gdshaderinc"

uniform vec4 ink : source_color = vec4(0.16, 0.10, 0.08, 1.0);
uniform float line = 1.8;

void vertex() {
  POSITION = around(VERTEX, NORMAL, UV2, line, MODELVIEW_MATRIX, PROJECTION_MATRIX, VIEWPORT_SIZE);
}

void fragment() {
  ALBEDO = ink.rgb;
  // Whatever has an alpha stays out of the shadow map, where the line would only make shadows fatter.
  ALPHA = 1.0;
}
