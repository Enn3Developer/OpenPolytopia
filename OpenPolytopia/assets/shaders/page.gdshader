shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, alpha_to_coverage;

// A sheet of the rulebook on its way from one side to the other. The model is flat, one unit wide and long, with the spine at
// x = 0: here it bends like paper held by its free edge, and gets a page printed on each side. src/Book/Leaf.cs knows the same
// curve, to put the shadow in the right place: change them together.

const int STEPS = 20;

uniform sampler2D front : source_color, filter_linear;
uniform sampler2D back : source_color, filter_linear;
// 0 lies on the right, 1 on the left.
uniform float turn : hint_range(0.0, 1.0) = 0.0;
// 1 when it leaves from the right, 0 from the left: the hand is always on the edge that goes first.
uniform float forward : hint_range(0.0, 1.0) = 1.0;
// How much later the paper next to the spine moves.
uniform float lag = 0.62;
// How much sooner the corner next to the reader does.
uniform float grip = 0.20;

varying float along;
varying float down;
varying float lean_here;

float lean(float s, float t) {
  float here = clamp(t * (1.0 + lag) - lag * mix(s, 1.0 - s, forward), 0.0, 1.0);
  return PI * here * here * (3.0 - 2.0 * here);
}

void vertex() {
  along = VERTEX.x;
  down = VERTEX.z + 0.5;
  float t = turn + grip * (down - 0.5) * 4.0 * turn * (1.0 - turn) * mix(-1.0, 1.0, forward);
  vec2 place = vec2(0.0);
  float piece = along / float(STEPS);
  for (int i = 0; i < STEPS; i++) {
    float a = lean((float(i) + 0.5) * piece, t);
    place += vec2(cos(a), sin(a)) * piece;
  }
  VERTEX = vec3(place.x, place.y, VERTEX.z);
  lean_here = lean(along, t);
}

void fragment() {
  // Which side is up doesn't depend on where the camera is, but on how the paper lies.
  bool face = FRONT_FACING;
  vec4 print = face ? texture(front, vec2(along, down)) : texture(back, vec2(1.0 - along, down));
  vec2 up = vec2(-sin(lean_here), cos(lean_here)) * (face ? 1.0 : -1.0);
  // The lamp is on the left, above the table: a sheet that lies flat is exactly as light as the ones below.
  float light = dot(up, normalize(vec2(-0.62, 1.0))) / normalize(vec2(-0.62, 1.0)).y;
  ALBEDO = print.rgb * mix(1.0, clamp(light, 0.25, 1.12), 0.42);
  ALPHA = print.a;
  ALPHA_SCISSOR_THRESHOLD = 0.5;
  ALPHA_ANTIALIASING_EDGE = 0.3;
  ALPHA_TEXTURE_COORDINATE = vec2(along, down) * vec2(textureSize(front, 0));
}
