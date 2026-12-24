shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled;
stencil_mode write, compare_always, 1;

// The shape of a piece that matters now. Nobody sees it: it's there to keep the line of mark_line.gdshader out of it.

void fragment() {
  ALBEDO = vec3(0.0);
  ALPHA = 0.0;
}
