// The faint cold light that comes in from the window, on the right of whoever sits at the table. It is too weak to cast a
// shadow, so the shaders paint it themselves: as a lamp of the engine it would cost nearly as much as the one over the board.
// Portraits get some more of it, from the lamp called Window in stage/portrait.tscn.

// Where it comes from.
const vec3 WINDOW = vec3(0.903508, 0.406579, 0.135526);
// #A9C8FF in linear light, at 16% of the strength of a lamp.
const vec3 WINDOW_LIGHT = vec3(0.0636, 0.0924, 0.16);

vec3 from_window(vec3 normal, mat4 view) {
  return WINDOW_LIGHT * max(dot(normal, (view * vec4(WINDOW, 0.0)).xyz), 0.0);
}
