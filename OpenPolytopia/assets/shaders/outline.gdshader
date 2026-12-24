shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, shadows_disabled;

// Second pass of the figurines: a line of ink around the whole piece, to tell it from the houses and trees behind it.
// The line lies a little behind the piece, so that its own arms and weapons cover it.

// The first places belong to the instance uniforms of the paint, which is the pass before this one.
instance uniform vec4 ink : source_color, instance_index(4) = vec4(0.16, 0.10, 0.08, 1.0);
// Thickness for a screen 720 pixels high.
instance uniform float line : instance_index(5) = 1.8;
// How far behind the piece it lies. In ink it runs between an arm and what is behind it; a line in gold, or in red, has to go around
// the whole piece and nowhere else, so it lies farther back.
instance uniform float behind : instance_index(6) = 0.08;

// Sharp edges have a normal for every face around them. The second UV of the figurines holds the one in the middle,
// folded into a square, or the line would break at every corner.
vec3 unfold(vec2 square) {
  vec2 at = square * 2.0 - 1.0;
  vec3 normal = vec3(at, 1.0 - abs(at.x) - abs(at.y));
  float over = max(-normal.z, 0.0);
  normal.xy += vec2(normal.x >= 0.0 ? -over : over, normal.y >= 0.0 ? -over : over);
  return normal;
}

void vertex() {
  vec3 normal = UV2 == vec2(0.0) ? NORMAL : unfold(UV2);
  vec4 at = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
  vec2 away = (MODELVIEW_MATRIX * vec4(normal, 0.0)).xy;
  at.z -= behind;
  POSITION = PROJECTION_MATRIX * at;
  POSITION.xy += normalize(away + vec2(0.00001)) * vec2(VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.0) * line * POSITION.w / 360.0;
}

void fragment() {
  ALBEDO = ink.rgb;
  // Whatever has an alpha stays out of the shadow map, where the line would only make shadows fatter.
  ALPHA = 1.0;
}
