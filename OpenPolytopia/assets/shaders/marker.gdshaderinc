// Tokens that talk to the player pulse and turn, and glow a little so no terrain can swallow them.

uniform float pulse = 0.0;
uniform float spin = 0.0;
uniform float bob = 0.0;

vec3 pose(vec3 vertex, float time) {
  float k = 1.0 + pulse * sin(time * 4.2);
  float a = spin * time;
  vec2 turned = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * vertex.xz * k;
  return vec3(turned.x, vertex.y + bob * (0.5 + 0.5 * sin(time * 3.4)), turned.y);
}
