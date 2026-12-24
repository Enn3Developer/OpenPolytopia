shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, shadows_disabled;
stencil_mode read, compare_not_equal, 1;

// A colored line around a piece that matters now: gold, or red. Unlike the one in ink it goes around all of it, and never between
// an arm and what is behind it.

#include "outline.gdshaderinc"

// The first places belong to the instance uniforms of the paint, which is on the same piece.
instance uniform vec4 mark : source_color, instance_index(4) = vec4(0.95, 0.75, 0.29, 1.0);
instance uniform float width : instance_index(5) = 4.0;

void vertex() {
  POSITION = around(VERTEX, NORMAL, UV2, width, MODELVIEW_MATRIX, PROJECTION_MATRIX, VIEWPORT_SIZE);
}

void fragment() {
  ALBEDO = mark.rgb;
  ALPHA = 1.0;
}
