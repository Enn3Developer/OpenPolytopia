namespace ModelForge.Kit;

/// <summary>
/// One swatch of the shared palette texture: a color ramp and a step inside it
/// (0 = shade, 1 = base, 2 = light, 3 = edge highlight).
/// </summary>
public readonly record struct Paint(int Ramp, int Step = 1) {
  public const int COLUMNS = 16;
  public const int ROWS = 16;
  public const int STEPS = 4;

  public Paint Shade => this with { Step = 0 };
  public Paint Base => this with { Step = 1 };
  public Paint Light => this with { Step = 2 };
  public Paint Edge => this with { Step = 3 };
  public Paint Up => this with { Step = Math.Min(STEPS - 1, Step + 1) };
  public Paint Down => this with { Step = Math.Max(0, Step - 1) };

  public int Column => (Ramp % STEPS * STEPS) + Step;
  public int Row => Ramp / STEPS;
  public (double U, double V) Uv => ((Column + 0.5) / COLUMNS, (Row + 0.5) / ROWS);
}

/// <summary>
/// The paint box. Every model in the game picks its colors from here, which is what keeps
/// the whole art set coherent. Rows 13-14 glow, row 15 is replaced at runtime by the colors the
/// game passes in (player color for pieces, biome color for terrain, and what the stands are painted with).
/// </summary>
public static class Paints {
  private static readonly List<(string Name, string Hex)> _ramps = [];

  // Woods
  public static readonly Paint Walnut = Mix("walnut", "#5E3D2B");
  public static readonly Paint Oak = Mix("oak", "#9C6C42");
  public static readonly Paint Birch = Mix("birch", "#D6B584");
  public static readonly Paint Cream = Mix("cream", "#F0E2C4");
  // Neutrals
  public static readonly Paint Ink = Mix("ink", "#2E2C38");
  public static readonly Paint Stone = Mix("stone", "#8F8C96");
  public static readonly Paint Granite = Mix("granite", "#B3AB9F");
  public static readonly Paint Slate = Mix("slate", "#66728A");
  public static readonly Paint Snow = Mix("snow", "#EDF2F6");
  public static readonly Paint Basalt = Mix("basalt", "#514759");
  public static readonly Paint Iron = Mix("iron", "#6D7683");
  public static readonly Paint Steel = Mix("steel", "#B4C0CC");
  // Metals and warm paints
  public static readonly Paint Brass = Mix("brass", "#C48F3C");
  public static readonly Paint Gold = Mix("gold", "#EFBB44");
  public static readonly Paint Mustard = Mix("mustard", "#DBA63A");
  public static readonly Paint Straw = Mix("straw", "#E6CB78");
  public static readonly Paint Sand = Mix("sand", "#E3C68D");
  public static readonly Paint Adobe = Mix("adobe", "#D7A06E");
  public static readonly Paint Clay = Mix("clay", "#B67F5C");
  public static readonly Paint Mud = Mix("mud", "#7F5A40");
  public static readonly Paint Brick = Mix("brick", "#B2503A");
  public static readonly Paint Terracotta = Mix("terracotta", "#CD774B");
  public static readonly Paint Crimson = Mix("crimson", "#C13A40");
  public static readonly Paint Pumpkin = Mix("pumpkin", "#DF8338");
  public static readonly Paint Rose = Mix("rose", "#E48A9B");
  public static readonly Paint Blossom = Mix("blossom", "#F2B2C3");
  // Greens
  public static readonly Paint Leaf = Mix("leaf", "#6CA04B");
  public static readonly Paint Moss = Mix("moss", "#8CAB55");
  public static readonly Paint Pine = Mix("pine", "#2F6A53");
  public static readonly Paint Jungle = Mix("jungle", "#2F8957");
  public static readonly Paint Olive = Mix("olive", "#878843");
  public static readonly Paint Lime = Mix("lime", "#B5CC4B");
  public static readonly Paint Mint = Mix("mint", "#8ACBB0");
  // Blues
  public static readonly Paint Teal = Mix("teal", "#2D8989");
  public static readonly Paint Sea = Mix("sea", "#3DA3BC");
  public static readonly Paint Deep = Mix("deep", "#265F8C");
  public static readonly Paint Navy = Mix("navy", "#2F4069");
  public static readonly Paint Sky = Mix("sky", "#8AC3DD");
  public static readonly Paint Ice = Mix("ice", "#BCDFEC");
  // Purples and pinks
  public static readonly Paint Plum = Mix("plum", "#6C3F66");
  public static readonly Paint Lilac = Mix("lilac", "#B497D3");
  public static readonly Paint Violet = Mix("violet", "#7A57A5");
  public static readonly Paint Magenta = Mix("magenta", "#C14E8B");
  public static readonly Paint Coral = Mix("coral", "#E8705F");
  // Skins, one per family of tribes
  public static readonly Paint SkinFair = Mix("skin-fair", "#F0C69D");
  public static readonly Paint SkinTan = Mix("skin-tan", "#D69A6B");
  public static readonly Paint SkinBrown = Mix("skin-brown", "#A36844");
  public static readonly Paint SkinDark = Mix("skin-dark", "#744831");
  public static readonly Paint SkinElf = Mix("skin-elf", "#E6CFE2");
  public static readonly Paint SkinFrost = Mix("skin-frost", "#A6C8E2");
  public static readonly Paint SkinTide = Mix("skin-tide", "#79C0B0");
  public static readonly Paint SkinSpore = Mix("skin-spore", "#9BB568");
  // Rows 13-14: glowing paints
  public static readonly Paint GlowFire = Mix("glow-fire", "#FFB03F");
  public static readonly Paint GlowLava = Mix("glow-lava", "#FF6A2E");
  public static readonly Paint GlowMagic = Mix("glow-magic", "#C98BFF");
  public static readonly Paint GlowSpirit = Mix("glow-spirit", "#6BF0D0");
  public static readonly Paint GlowFrost = Mix("glow-frost", "#9BE6FF");
  public static readonly Paint GlowToxic = Mix("glow-toxic", "#C3F552");
  public static readonly Paint GlowWindow = Mix("glow-window", "#FFD78A");
  public static readonly Paint GlowPearl = Mix("glow-pearl", "#FFF4DC");
  // Row 15: runtime tint. 50% gray is exactly the color the game asks for.
  public static readonly Paint Tint = Mix("tint", "#808080");
  // Next to it, in columns 4-7 and 8-11: the tops of the stands, which can have a color of their own. Unless somebody wants something
  // else they are walnut, and ice for the people of the ice.
  public static readonly Paint Base = Mix("base", "#808080");
  public static readonly Paint IceBase = Mix("ice-base", "#808080");
  /// <summary>The color of the player again, but this one glows.</summary>
  public static readonly Paint Neon = Mix("neon", "#808080");

  public const int GLOW_ROW = 13;
  public const int TINT_ROW = 15;

  private static Paint Mix(string name, string hex) {
    _ramps.Add((name, hex));
    return new Paint(_ramps.Count - 1);
  }

  /// <summary>Paints the palette texture as RGB bytes, <paramref name="cell"/> pixels per swatch.</summary>
  public static byte[] Render(int cell) {
    var side = Paint.COLUMNS * cell;
    var pixels = new byte[side * side * 3];
    for (var ramp = 0; ramp < Paint.ROWS * Paint.COLUMNS / Paint.STEPS; ramp++) {
      var hex = ramp < _ramps.Count ? _ramps[ramp].Hex : "#808080";
      for (var step = 0; step < Paint.STEPS; step++) {
        var paint = new Paint(ramp, step);
        var (r, g, b) = paint.Row != TINT_ROW ? Color.Step(hex, step) : ramp == Base.Ramp ? BaseStep(step) : TintStep(step);
        for (var y = 0; y < cell; y++) {
          for (var x = 0; x < cell; x++) {
            var i = (((paint.Row * cell) + y) * side) + (paint.Column * cell) + x;
            pixels[i * 3] = r;
            pixels[(i * 3) + 1] = g;
            pixels[(i * 3) + 2] = b;
          }
        }
      }
    }
    return pixels;
  }

  private static (byte, byte, byte) TintStep(int step) {
    byte value = step switch { 0 => 98, 1 => 128, 2 => 158, _ => 190 };
    return (value, value, value);
  }

  /// <summary>Less light on the edges than on what the players own: like this, walnut comes out as the walnut that it has always been.</summary>
  private static (byte, byte, byte) BaseStep(int step) {
    byte value = step switch { 0 => 95, 1 => 128, 2 => 139, _ => 157 };
    return (value, value, value);
  }
}

/// <summary>Color maths in OKLab, so every ramp darkens and lightens like real paint.</summary>
public static class Color {
  /// <summary>Derives a ramp step: shades lean cool, lights lean warm, as a miniature painter would do.</summary>
  public static (byte R, byte G, byte B) Step(string hex, int step) {
    var (l, c, h) = ToLch(hex);
    (l, c, h) = step switch {
      0 => (l * 0.80, c * 1.04, Lean(h, 300, 9)),
      1 => (l, c, h),
      2 => (l + Math.Min((1 - l) * 0.20, 0.09), c * 0.98, Lean(h, 90, 5)),
      _ => (l + Math.Min((1 - l) * 0.46, 0.20), c * 0.78, Lean(h, 90, 7)),
    };
    return FromLch(l, c, h);
  }

  private static double Lean(double hue, double target, double degrees) {
    var delta = ((target - hue + 540) % 360) - 180;
    return hue + Math.Clamp(delta, -degrees, degrees);
  }

  private static (double L, double C, double H) ToLch(string hex) {
    var r = Linear(Convert.ToInt32(hex[1..3], 16) / 255.0);
    var g = Linear(Convert.ToInt32(hex[3..5], 16) / 255.0);
    var b = Linear(Convert.ToInt32(hex[5..7], 16) / 255.0);
    var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
    var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
    var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));
    var lightness = (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s);
    var a = (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s);
    var bb = (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s);
    return (lightness, Math.Sqrt((a * a) + (bb * bb)), ((Math.Atan2(bb, a) * 180 / Math.PI) + 360) % 360);
  }

  private static (byte, byte, byte) FromLch(double lightness, double chroma, double hue) {
    var (sin, cos) = Math.SinCos(hue * Math.PI / 180);
    var a = chroma * cos;
    var b = chroma * sin;
    var l = Math.Pow(lightness + (0.3963377774 * a) + (0.2158037573 * b), 3);
    var m = Math.Pow(lightness - (0.1055613458 * a) - (0.0638541728 * b), 3);
    var s = Math.Pow(lightness - (0.0894841775 * a) - (1.2914855480 * b), 3);
    return (
      Encode((4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s)),
      Encode((-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s)),
      Encode((-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s)));
  }

  private static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

  private static byte Encode(double v) {
    v = Math.Clamp(v, 0, 1);
    v = v <= 0.0031308 ? v * 12.92 : (1.055 * Math.Pow(v, 1 / 2.4)) - 0.055;
    return (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
  }
}
