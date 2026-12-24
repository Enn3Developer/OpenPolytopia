shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Land that the sea has come over: the painted wood of the tile lies a finger below the surface, as if somebody had poured
// clear resin on it. Towards the open sea the ground goes down, until the water is the same on both sides.
// Custom data of every tile: the fractions of RGB are the color of the land, and the whole numbers are the bits of the
// neighbors that are open sea, three at a time. The whole number of A are the bits of the ones that are dry, and its fraction
// is how much of the tile the water still has to cover.

#include "water.gdshaderinc"

uniform vec3 coast_color : source_color = vec3(0.494, 0.812, 0.788);
uniform vec3 shallow_color : source_color = vec3(0.271, 0.647, 0.710);
uniform vec3 abyss_color : source_color = vec3(0.118, 0.318, 0.471);
uniform vec3 foam_color : source_color = vec3(0.965, 0.960, 0.905);
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform float speed = 1.0;
uniform float varnish : hint_range(0.0, 1.0) = 0.55;
uniform vec3 flood_color : source_color = vec3(0.408, 0.796, 0.780);
// How much of the wood gets through the water.
uniform float clearness : hint_range(0.0, 1.0) = 0.34;

varying flat vec3 ground;
varying flat vec2 shores;
varying flat float drought;
varying vec3 local;
varying vec3 world;

void vertex() {
  vec3 bits = floor(INSTANCE_CUSTOM.rgb);
  ground = INSTANCE_CUSTOM.rgb - bits;
  shores = vec2(floor(INSTANCE_CUSTOM.a), bits.r + bits.g * 8.0 + bits.b * 64.0);
  drought = fract(INSTANCE_CUSTOM.a);
  local = VERTEX;
  world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
  float time = TIME * speed;
  float land_near = coast(local.xz, int(round(shores.x)));
  float sea_near = coast(local.xz, int(round(shores.y)));
  float stroke = texture(grain, world.xz * vec2(0.55, 0.55)).r - 0.5;
  float wobble = 0.014 * sin((world.x + world.z) * 8.0 + time * 1.1) + 0.010 * sin((world.x - world.z) * 13.0 - time * 0.8);
  float breath = 0.5 + 0.5 * sin(time * 0.9 + (world.x - world.z) * 0.8);

  // The same grain as on dry land, a little out of place where the water moves, and the joints between the tiles.
  vec2 bent = world.xz + 0.012 * vec2(sin(time * 0.9 + world.z * 9.0), cos(time * 0.8 + world.x * 8.0));
  float plank = texture(grain, bent * 1.1).r - 0.5;
  float joint = 0.5 - max(abs(local.x), abs(local.z));
  vec3 wood = ground * (1.0 + plank * 0.60);

  vec3 base = mix(flood_color, wood * mix(vec3(1.0), flood_color * 1.6, 0.6), clearness) * mix(0.72, 1.0, smoothstep(0.006, 0.026, joint));

  // Light that has gone through the waves: a net that never stands still.
  vec2 at = world.xz * 5.2;
  at += 0.62 * sin(at.yx * 1.25 + time * vec2(0.55, -0.42));
  at += 0.38 * sin(at.yx * 2.10 + time * vec2(-0.38, 0.47));
  float net = 1.0 - smoothstep(0.03, 0.20, abs(sin(at.x) + sin(at.y)) * 0.5);
  base = mix(base, foam_color, net * 0.20 * smoothstep(0.10, 0.26, sea_near));
  float slope = sea_near + wobble * 1.5 + stroke * 0.05;
  base = mix(shallow_color, base, smoothstep(0.085, 0.105, slope) * 0.45 + smoothstep(0.235, 0.260, slope) * 0.55);
  vec3 bed = base;

  float crest = ripples(world.xz + 0.02 * vec2(sin(time * 0.6 + world.z * 3.0)), 5.2, 1.7, time) * smoothstep(0.16, 0.28, land_near);
  base = mix(base, foam_color, crest * 0.55);

  float edge = land_near + wobble;
  float foam = 1.0 - smoothstep(0.108, 0.122, edge + 0.018 * breath);
  foam = max(foam, (1.0 - smoothstep(0.008, 0.017, abs(edge - 0.185 - 0.045 * breath))) * (0.75 - 0.55 * breath) * step(land_near, 1.0));

  // While a tile goes under, the water comes in from all sides, with foam in front.
  if (drought > 0.0) {
    vec2 q = local.xz * local.xz;
    float inside = 0.5 - sqrt(sqrt(q.x * q.x + q.y * q.y));
    float front = (1.0 - drought) * 0.62 - 0.06 + wobble * 1.4 + stroke * 0.10;
    float bare = smoothstep(front - 0.006, front + 0.006, inside);
    base = mix(base, ground * (1.0 + plank * 0.44), bare);
    foam = mix(foam, 0.0, bare);
    foam = max(foam, 1.0 - smoothstep(0.012, 0.030, abs(inside - front + 0.016)));
  }

  float top = step(-0.004, local.y);
  vec3 side = mix(bed, abyss_color, 0.38);
  side = mix(side, foam_color, (1.0 - smoothstep(0.004, 0.009, abs(local.y + 0.012))) * 0.5);
  ALBEDO = mix(side, mix(base, foam_color, foam), top) * (1.0 + stroke * 0.10);

  vec2 swell = vec2(cos(world.x * 5.0 + world.z * 2.0 + time * 0.9), cos(world.z * 5.5 - world.x * 2.4 - time * 0.8)) * 0.045;
  vec3 up = normalize(vec3(swell.x, 1.0, swell.y));
  NORMAL = mix(NORMAL, normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz), top * (1.0 - foam));
  ROUGHNESS = mix(0.26, 0.8, foam);
  SPECULAR = varnish;
  EMISSION = ALBEDO * from_window(NORMAL, VIEW_MATRIX);
}
