shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Painted sea: flat layers like a nautical chart, carved ripples, foam that breathes along the coast.
// Custom data of every tile: R = coast bits / 255, G = 0 shallow, 1 ocean, B = frozen, A = shelf bits / 255.
// Coast bits tell which neighbors are land, shelf bits which ones are water of the other depth.
// Order of the bits: 1 +X, 2 -X, 4 +Z, 8 -Z, 16 +X+Z, 32 -X+Z, 64 +X-Z, 128 -X-Z.

#include "window.gdshaderinc"

uniform vec3 coast_color : source_color = vec3(0.494, 0.812, 0.788);
uniform vec3 shallow_color : source_color = vec3(0.271, 0.647, 0.710);
uniform vec3 ocean_color : source_color = vec3(0.153, 0.396, 0.553);
uniform vec3 abyss_color : source_color = vec3(0.118, 0.318, 0.471);
uniform vec3 foam_color : source_color = vec3(0.965, 0.960, 0.905);
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform float grain_strength : hint_range(0.0, 1.0) = 0.10;
uniform float speed = 1.0;
uniform float varnish : hint_range(0.0, 1.0) = 0.45;

varying flat vec4 info;
varying vec3 local;
varying vec3 world;

float hash(float n) {
  return fract(sin(n * 127.1 + 11.7) * 43758.5453);
}

float land(int bits, int bit) {
  return (bits & bit) != 0 ? 0.0 : 4.0;
}

// Distance to the closest shore, continuous from one tile to the next.
float coast(vec2 p, int bits) {
  float d = 4.0;
  d = min(d, 0.5 - p.x + land(bits, 1));
  d = min(d, 0.5 + p.x + land(bits, 2));
  d = min(d, 0.5 - p.y + land(bits, 4));
  d = min(d, 0.5 + p.y + land(bits, 8));
  d = min(d, length(vec2(0.5, 0.5) - p) + land(bits, 16));
  d = min(d, length(vec2(-0.5, 0.5) - p) + land(bits, 32));
  d = min(d, length(vec2(0.5, -0.5) - p) + land(bits, 64));
  d = min(d, length(vec2(-0.5, -0.5) - p) + land(bits, 128));
  return d;
}

// Rows of short curved strokes that swell, travel and fade.
float ripples(vec2 at, float rows, float reach, float time) {
  float u = (at.x - at.y) * 0.7071;
  float v = (at.x + at.y) * 0.7071 * rows;
  float row = floor(v);
  float along = u * reach + hash(row) * 9.0 + time * 0.035 * (hash(row + 3.0) - 0.5);
  float cell = floor(along);
  float t = fract(along);
  float id = hash(row * 7.3 + cell * 13.1);
  float size = 0.30 + 0.35 * id;
  float x = (t - 0.5) / size;
  float arc = 0.5 + (hash(id * 91.0) - 0.5) * 0.45 + x * x * 0.55;
  float thick = 0.105 * (1.0 - smoothstep(0.30, 0.52, abs(x)));
  float line = 1.0 - smoothstep(thick * 0.55, thick, abs(fract(v) - arc));
  float life = smoothstep(0.15, 0.85, 0.5 + 0.5 * sin(time * 0.55 + id * 40.0));
  return line * step(0.001, thick) * life * step(0.34, id);
}

void vertex() {
  info = INSTANCE_CUSTOM;
  local = VERTEX;
  world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
  float time = TIME * speed;
  int bits = int(round(info.r * 255.0));
  float deep = step(0.5, info.g);
  float stroke = texture(grain, world.xz * vec2(0.55, 0.55)).r - 0.5;

  float d = coast(local.xz, bits);
  float wobble = 0.014 * sin((world.x + world.z) * 8.0 + time * 1.1) + 0.010 * sin((world.x - world.z) * 13.0 - time * 0.8);
  float breath = 0.5 + 0.5 * sin(time * 0.9 + (world.x - world.z) * 0.8);

  vec3 base = mix(shallow_color, ocean_color, deep);
  vec3 low = mix(shallow_color * 0.88, abyss_color, deep);
  float patches = texture(grain, world.zx * 0.045 + 0.3).r;
  base = mix(base, low, smoothstep(0.42, 0.62, patches + 0.06 * sin(world.x * 0.7 - world.z * 0.5)) * 0.55);
  base = mix(coast_color, base, smoothstep(0.10, 0.42, d + wobble));

  // The sea bed goes down in painted bands where the shallows end.
  float brink = coast(local.xz, int(round(info.a * 255.0)));
  float shelf = mix(4.0, brink + wobble * 1.6 + stroke * 0.05, deep);
  vec3 slope = mix(shallow_color, ocean_color, 0.45);
  base = mix(slope, base, smoothstep(0.135, 0.150, shelf) * 0.55 + smoothstep(0.300, 0.318, shelf) * 0.45);
  vec3 bed = base;

  // Ripples keep off the step between two depths: they are drawn on the surface, and would run down its side.
  float crest = ripples(world.xz + 0.02 * vec2(sin(time * 0.6 + world.z * 3.0)), mix(4.2, 3.0, deep), mix(1.25, 0.95, deep), time);
  crest *= smoothstep(0.20, 0.34, d) * smoothstep(0.03, 0.20, brink);
  base = mix(base, mix(base, foam_color, mix(0.50, 0.30, deep)), crest);

  float edge = d + wobble;
  float foam = 1.0 - smoothstep(0.108, 0.122, edge + 0.018 * breath);
  float second = 0.185 + 0.045 * breath;
  foam = max(foam, (1.0 - smoothstep(0.008, 0.017, abs(edge - second))) * (0.75 - 0.55 * breath) * step(d, 1.0));
  foam *= 1.0 - info.b;

  float top = step(-0.004, local.y);
  vec3 side = mix(bed, abyss_color, 0.38);
  side = mix(side, foam_color, (1.0 - smoothstep(0.004, 0.009, abs(local.y + 0.012))) * 0.5);
  vec3 paint = mix(side, mix(base, foam_color, foam), top);
  ALBEDO = paint * (1.0 + stroke * grain_strength * 2.0);

  // A little swell so the varnish catches the light.
  vec2 swell = vec2(cos(world.x * 5.0 + world.z * 2.0 + time * 0.9), cos(world.z * 5.5 - world.x * 2.4 - time * 0.8)) * 0.045;
  vec3 up = normalize(vec3(swell.x, 1.0, swell.y));
  NORMAL = mix(NORMAL, normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz), top * (1.0 - foam));
  ROUGHNESS = mix(0.34, 0.8, foam);
  SPECULAR = varnish;
  EMISSION = ALBEDO * from_window(NORMAL, VIEW_MATRIX);
}
