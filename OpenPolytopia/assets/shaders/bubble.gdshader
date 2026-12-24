shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled, cull_back;

// The bubble around a mermaid in a hurry: hardly anything in the middle, so that nobody loses sight of the piece, a painted rim,
// and two reflections that stay where the lamp is.

uniform vec3 skin : source_color = vec3(0.46, 0.80, 0.93);
uniform vec3 blush : source_color = vec3(0.95, 0.70, 0.86);
uniform vec3 light : source_color = vec3(1.0, 0.99, 0.95);
uniform float wobble = 0.013;

varying float height;

void vertex() {
  float time = TIME * 2.1 + MODEL_MATRIX[3].x * 1.7 + MODEL_MATRIX[3].z * 2.3;
  height = VERTEX.y;
  VERTEX += NORMAL * wobble * (sin(time + VERTEX.y * 10.0) + 0.7 * sin(time * 1.6 + VERTEX.x * 13.0));
}

void fragment() {
  vec3 normal = normalize(NORMAL);
  float rim = 1.0 - clamp(dot(normal, VIEW), 0.0, 1.0);
  // Two strokes of the brush, the outer one thicker.
  float stroke = smoothstep(0.60, 0.68, rim) * 0.45 + smoothstep(0.80, 0.86, rim) * 0.55;
  vec3 paint = mix(skin, blush, smoothstep(0.30, 0.75, 0.5 + 0.5 * sin(height * 9.0 + normal.x * 3.0 + TIME * 0.8)) * 0.55);

  // The lamp, bent along the skin, and its echo on the other side.
  vec2 at = normal.xy;
  float ring = smoothstep(0.045, 0.02, abs(length(at) - 0.66));
  float side = dot(normalize(at), normalize(vec2(-0.62, 0.78)));
  float shine = ring * smoothstep(0.90, 0.95, side) + ring * smoothstep(0.972, 0.984, -side);
  shine = clamp(shine, 0.0, 1.0);

  ALBEDO = mix(paint, light, shine);
  ALPHA = max(mix(0.09, 0.74, stroke), shine * 0.94);
}
