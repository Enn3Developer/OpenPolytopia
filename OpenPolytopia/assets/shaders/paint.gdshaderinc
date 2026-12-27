// The one look shared by every piece on the table: palette paint, brush grain, baked washes, varnish.
//
// Palette layout (16 x 16 swatches): rows 0-12 are plain paints, rows 13-14 glow, row 15 is the tint row,
// where 50% gray becomes exactly the color the game asks for (player color or biome color). Further to the right in the same row there is
// what pieces stand on, which can be made of another wood: walnut, and the ice below those who come from the cold. At the end of it is the
// same color of the player once more, and there it glows.
// Vertex color: RGB is baked ambient occlusion, A is how still the vertex stands in the wind.

#include "window.gdshaderinc"

uniform sampler2D palette : source_color, filter_nearest, repeat_disable;
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;

group_uniforms finish;
uniform float grain_scale = 1.1;
uniform float grain_strength : hint_range(0.0, 1.0) = 0.22;
uniform vec3 wash_color : source_color = vec3(0.42, 0.27, 0.36);
uniform float varnish : hint_range(0.0, 1.0) = 0.32;
uniform float glow_energy = 0.72;
group_uniforms;

group_uniforms motion;
uniform float wind_strength = 0.022;
group_uniforms;

#ifndef SCENERY
instance uniform vec4 tint : source_color = vec4(0.55, 0.58, 0.62, 1.0);
// 1 = the piece already acted this turn.
instance uniform float spent : hint_range(0.0, 1.0) = 0.0;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);
// 1 = the piece is poisoned.
instance uniform float poison : hint_range(0.0, 1.0) = 0.0;
// What the piece stands on. Without any alpha it's what the model says.
instance uniform vec4 stand : source_color = vec4(0.0);
#else
// The same for everything in a batch, as light and not as sRGB: walnut, unless somebody has chosen another wood for their crest.
uniform vec3 wood = vec3(0.1119, 0.0467, 0.0242);
#endif

const float TINT_ROW = 15.0 / 16.0;
const float GLOW_ROW = 13.0 / 16.0;
// Linear value of sRGB 128.
const float MID_GREY = 0.2159;
const vec3 VENOM = vec3(0.40, 0.72, 0.09);
// Where the stands begin in the tint row, and the ones of ice.
const float STAND_COLUMN = 0.25;
const float ICE_COLUMN = 0.5;
// And where the color of the player glows.
const float NEON_COLUMN = 0.75;
const vec3 WALNUT = vec3(0.1119, 0.0467, 0.0242);
const vec3 ICE = vec3(0.5029, 0.7379, 0.8388);

varying vec3 grain_position;
varying vec3 grain_normal;
// "flat" costs something, but without it dark specks appear on the smallest triangles.
varying flat vec3 dye;
varying flat float shade_jitter;

vec3 swing(vec3 vertex, mat4 model, float still, float time) {
  float sway = 1.0 - still;
  if (sway < 0.004) return vertex;
  vec3 world = (model * vec4(vertex, 1.0)).xyz;
  float gust = sin(time * 1.15 + world.x * 0.9 + world.z * 0.7) + 0.4 * sin(time * 2.7 + world.x * 2.3 - world.z * 1.9);
  vec3 push = vec3(0.8, -0.12 * abs(gust), -0.6) * gust * sway * wind_strength;
  return vertex + (inverse(mat3(model)) * push);
}

vec3 brush(vec2 uv, float occlusion, out float glow, out float stroke) {
  vec3 paint = texture(palette, uv).rgb;
  float tinted = step(TINT_ROW, uv.y);
  glow = step(GLOW_ROW, uv.y) * (1.0 - tinted * step(uv.x, NEON_COLUMN));
  vec3 own = dye;
  if (uv.x > STAND_COLUMN && uv.x < NEON_COLUMN) {
#ifdef SCENERY
    own = uv.x < ICE_COLUMN ? wood : ICE;
#else
    own = mix(uv.x < ICE_COLUMN ? WALNUT : ICE, stand.rgb, step(0.5, stand.a));
#endif
  }
  vec3 dyed = paint.r < MID_GREY ? own * (paint.r / MID_GREY) : mix(own, vec3(1.0), (paint.r - MID_GREY) / (1.0 - MID_GREY));
  paint = mix(paint, dyed, tinted);

  vec3 facing = abs(grain_normal);
  // On something round the grain jumps where the surface begins to look another way. The card would take the pixels on both sides for very
  // far apart, and use the smallest size of the texture there: a row of dots. So it's told how far apart they really are.
  bool lies = facing.y > max(facing.x, facing.z), stands = facing.x > facing.z;
  vec3 aside = dFdx(grain_position), below = dFdy(grain_position);
  vec2 along = lies ? grain_position.xz : stands ? grain_position.zy : grain_position.xy;
  vec2 step_aside = lies ? aside.xz : stands ? aside.zy : aside.xy;
  vec2 step_below = lies ? below.xz : stands ? below.zy : below.xy;
  stroke = (textureGrad(grain, along * grain_scale, step_aside * grain_scale, step_below * grain_scale).r - 0.5) * (1.0 - glow);
  paint *= (1.0 + stroke * grain_strength * 2.0) * shade_jitter;
  paint *= mix(wash_color, vec3(1.0), mix(occlusion, 1.0, glow));

#ifdef SCENERY
  return paint;
#else
  float gray = dot(paint, vec3(0.2126, 0.7152, 0.0722));
  // Faces and metal turn green, the colors of the owner hardly.
  paint = mix(paint, VENOM * (0.16 + gray * 1.35), poison * mix(0.66, 0.20, tinted));
  // Tired, not burnt: everybody still has to tell what it is, and whose.
  paint = mix(paint, mix(vec3(gray), paint, 0.42) * 0.74 + vec3(0.012, 0.012, 0.016), spent);
  glow *= 1.0 - spent;
  return mix(paint, flash.rgb, flash.a);
#endif
}
