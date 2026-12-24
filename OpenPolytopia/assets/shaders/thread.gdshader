shader_type spatial;
render_mode unshaded, shadows_disabled;

// The thread of wool between a unit and the city that it comes from. It's sewn one stitch at a time, and like the dials it keeps its
// colors at night, when it's needed as much as by day.

#include "paint.gdshaderinc"

/** How far the needle has got, from 0 to 1. */
instance uniform float sewn : hint_range(0.0, 1.0) = 1.0;
/** How much closer to whoever looks at it it is than it seems, so that trees and hills never cover it. */
uniform float closer = 0.40;
/** How many stitches come out of the board at the same time, as a part of all of them. */
uniform float haste = 0.12;

void vertex() {
  dye = tint.rgb;
  shade_jitter = 1.0;
  grain_position = VERTEX;
  grain_normal = NORMAL;
  // Every stitch knows when its turn comes, from 0 to 1. It's pulled a little too much, and then it lies down.
  float age = clamp((sewn * (1.0 + haste) - INSTANCE_CUSTOM.x) / haste, 0.0, 1.0);
  VERTEX *= age * (1.0 + 0.7 * sin(age * PI));
  // The camera has no perspective: what comes closer stays where it is.
  VERTEX += inverse(mat3(MODEL_MATRIX)) * INV_VIEW_MATRIX[2].xyz * closer;
}

void fragment() {
  float glow;
  float stroke;
  ALBEDO = brush(UV, COLOR.r, glow, stroke);
}
