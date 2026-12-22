namespace ModelForge.Kit;

/// <summary>Tileable brush-stroke texture: streaks along V, neutral at 50% gray.</summary>
public static class Grain {
  public static byte[] Render(int size) {
    var pixels = new byte[size * size];
    for (var y = 0; y < size; y++) {
      for (var x = 0; x < size; x++) {
        double u = (double)x / size, v = (double)y / size;
        // Strokes wander a little sideways, like bristles following the hand.
        var warp = (Noise(u, v, 6, 5, 11) - 0.5) * 0.030;
        var wide = Noise(u + warp, v, 18, 3, 1);
        var fine = Noise(u + warp, v, 58, 5, 2);
        var hair = Noise(u + warp, v, 128, 8, 3);
        var blotch = Noise(u, v, 5, 5, 4);
        var value = (wide * 0.34) + (fine * 0.34) + (hair * 0.14) + (blotch * 0.18);
        pixels[(y * size) + x] = (byte)Math.Round(Math.Clamp(0.5 + ((value - 0.5) * 1.7), 0, 1) * 255);
      }
    }
    return pixels;
  }

  private static double Noise(double u, double v, int cellsU, int cellsV, int seed) {
    double x = u * cellsU, y = v * cellsV;
    int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
    double fx = x - x0, fy = y - y0;
    fx = fx * fx * (3 - (2 * fx));
    fy = fy * fy * (3 - (2 * fy));
    double Cell(int cx, int cy) {
      cx = ((cx % cellsU) + cellsU) % cellsU;
      cy = ((cy % cellsV) + cellsV) % cellsV;
      unchecked {
        var h = ((uint)cx * 374761393u) + ((uint)cy * 668265263u) + ((uint)seed * 2246822519u);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0;
      }
    }
    var a = Cell(x0, y0) + ((Cell(x0 + 1, y0) - Cell(x0, y0)) * fx);
    var b = Cell(x0, y0 + 1) + ((Cell(x0 + 1, y0 + 1) - Cell(x0, y0 + 1)) * fx);
    return a + ((b - a) * fy);
  }
}
