// The line around a figurine: the same shape, a little larger on the screen and a little behind it.

// So that arms and weapons cover the line of whatever is behind them.
const float BEHIND = 0.08;

// Sharp edges have a normal for every face around them. The second UV of the figurines holds the one in the middle,
// folded into a square, or the line would break at every corner.
vec3 unfold(vec2 square) {
  vec2 at = square * 2.0 - 1.0;
  vec3 normal = vec3(at, 1.0 - abs(at.x) - abs(at.y));
  float over = max(-normal.z, 0.0);
  normal.xy += vec2(normal.x >= 0.0 ? -over : over, normal.y >= 0.0 ? -over : over);
  return normal;
}

// The thickness is for a screen 720 pixels high.
vec4 around(vec3 vertex, vec3 normal, vec2 square, float thickness, mat4 view, mat4 projection, vec2 screen) {
  vec4 at = view * vec4(vertex, 1.0);
  vec2 away = (view * vec4(square == vec2(0.0) ? normal : unfold(square), 0.0)).xy;
  at.z -= BEHIND;
  vec4 place = projection * at;
  place.xy += normalize(away + vec2(0.00001)) * vec2(screen.y / screen.x, 1.0) * thickness * place.w / 360.0;
  return place;
}
