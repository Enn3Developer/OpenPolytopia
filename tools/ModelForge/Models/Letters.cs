using ModelForge.Kit;

namespace ModelForge.Models;

/// <summary>
/// "Carved Token", the lettering of titles, buttons and numbers: heavy capitals cut with a knife, so every
/// curve is a chain of facets like the ones of the miniatures. Small letters are small capitals.
/// </summary>
public static class Letters {
  private const double CAP = 700;
  private const double SMALL = 0.79;
  /// <summary>Half thickness of upright and flat strokes.</summary>
  private const double UP = 76, FLAT = 57;
  private const double TOP = CAP - FLAT, LOW = FLAT, MID = 362;

  /// <summary>How a stroke ends; joints are hidden inside another stroke and do not open up.</summary>
  private enum Cut { Square, Level, Plumb, Joint }

  private sealed class Pen(double scale = 1, double weight = 1) {
    public List<(double X, double Y)[]> Contours { get; } = [];

    /// <summary>A line of the knife: spine points with the half thickness at each of them.</summary>
    public Pen Line(Cut from, Cut to, params (double X, double Y, double W)[] spine) {
      var path = spine.Select(Fit).ToList();
      if (from != Cut.Joint) Flare(path, 0, 1);
      if (to != Cut.Joint) Flare(path, path.Count - 1, path.Count - 2);
      var (left, right) = (new List<(double, double)>(), new List<(double, double)>());
      for (var i = 0; i < path.Count; i++) {
        var p = path[i];
        if (i == 0 || i == path.Count - 1) {
          var (dx, dy) = i == 0 ? Direction(p, path[1]) : Direction(path[i - 1], p);
          var cut = i == 0 ? from : to;
          left.Add(Corner(p, dx, dy, p.W, cut));
          right.Add(Corner(p, dx, dy, -p.W, cut));
          continue;
        }
        var (ax, ay) = Direction(path[i - 1], p);
        var (bx, by) = Direction(p, path[i + 1]);
        var (nx, ny) = Miter(ax, ay, bx, by);
        left.Add((p.X + (nx * p.W), p.Y + (ny * p.W)));
        right.Add((p.X - (nx * p.W), p.Y - (ny * p.W)));
      }
      right.Reverse();
      return Fill([.. left, .. right]);
    }

    /// <summary>Small capitals are cut a little heavier; the extra weight must not leave the height of the letter.</summary>
    private (double X, double Y, double W) Fit((double X, double Y, double W) p) => (p.X * scale, Settle(p.Y, p.W) * scale, p.W * scale * weight);
    private double Settle(double y, double w) => y is > 590 and < CAP ? y - (w * (weight - 1)) : y is > 0 and < 110 ? y + (w * (weight - 1)) : y;

    /// <summary>Closed line, like the one of an O.</summary>
    public Pen Ring(params (double X, double Y, double W)[] spine) {
      var path = spine.Select(Fit).ToArray();
      var (left, right) = (new List<(double, double)>(), new List<(double, double)>());
      for (var i = 0; i < path.Length; i++) {
        var p = path[i];
        var (ax, ay) = Direction(path[(i + path.Length - 1) % path.Length], p);
        var (bx, by) = Direction(p, path[(i + 1) % path.Length]);
        var (nx, ny) = Miter(ax, ay, bx, by);
        left.Add((p.X + (nx * p.W), p.Y + (ny * p.W)));
        right.Add((p.X - (nx * p.W), p.Y - (ny * p.W)));
      }
      var (outer, inner) = Math.Abs(Area(left)) > Math.Abs(Area(right)) ? (left, right) : (right, left);
      Fill([.. outer]);
      return Hole([.. inner]);
    }

    public Pen Fill(params (double X, double Y)[] shape) => Push(shape, clockwise: true);
    public Pen Hole(params (double X, double Y)[] shape) => Push(shape, clockwise: false);
    /// <summary>Like <see cref="Fill"/> with points that still have to be scaled.</summary>
    public Pen Block(params (double X, double Y)[] shape) => Fill([.. shape.Select(p => (p.X * scale, p.Y * scale))]);

    private Pen Push((double X, double Y)[] shape, bool clockwise) {
      Contours.Add(Area(shape) < 0 == clockwise ? shape : [.. shape.Reverse()]);
      return this;
    }

    private static double Area(IReadOnlyList<(double X, double Y)> p) {
      var sum = 0.0;
      for (var i = 0; i < p.Count; i++) sum += (p[i].X * p[(i + 1) % p.Count].Y) - (p[(i + 1) % p.Count].X * p[i].Y);
      return sum / 2;
    }

    /// <summary>Strokes open up a little where they end, as cuts in wood do.</summary>
    private static void Flare(List<(double X, double Y, double W)> path, int end, int next) {
      var (p, q) = (path[end], path[next]);
      var length = Math.Sqrt(((q.X - p.X) * (q.X - p.X)) + ((q.Y - p.Y) * (q.Y - p.Y)));
      if (length < 190) return;
      var t = 120 / length;
      path[end] = (p.X, p.Y, p.W * 1.17);
      path.Insert(end == 0 ? 1 : end, (p.X + ((q.X - p.X) * t), p.Y + ((q.Y - p.Y) * t), p.W + ((q.W - p.W) * t)));
    }

    private static (double, double) Direction((double X, double Y, double W) a, (double X, double Y, double W) b) {
      var (dx, dy) = (b.X - a.X, b.Y - a.Y);
      var length = Math.Sqrt((dx * dx) + (dy * dy));
      return (dx / length, dy / length);
    }

    private static (double, double) Miter(double ax, double ay, double bx, double by) {
      var (nx, ny) = (-ay - by, ax + bx);
      var length = Math.Sqrt((nx * nx) + (ny * ny));
      (nx, ny) = (nx / length, ny / length);
      var reach = Math.Min(1 / Math.Max(0.2, (nx * -ay) + (ny * ax)), 1.8);
      return (nx * reach, ny * reach);
    }

    private static (double, double) Corner((double X, double Y, double W) p, double dx, double dy, double w, Cut cut) {
      var (x, y) = (p.X - (dy * w), p.Y + (dx * w));
      if (cut == Cut.Level && Math.Abs(dy) > .2) { var t = (p.Y - y) / dy; return (x + (dx * t), p.Y); }
      if (cut == Cut.Plumb && Math.Abs(dx) > .2) { var t = (p.X - x) / dx; return (p.X, y + (dy * t)); }
      return (x, y);
    }

    // Common strokes ------------------------------------------------------------------------------------------

    public Pen Stem(double x, double from = 0, double to = CAP, double w = UP) => Line(Cut.Level, Cut.Level, (x, from, w), (x, to, w));
    public Pen Bar(double from, double to, double y, double w = FLAT) => Line(Cut.Plumb, Cut.Plumb, (from, y, w), (to, y, w));
    /// <summary>Arm that starts inside a stem and only flares at its free end.</summary>
    public Pen Arm(double from, double to, double y, double w = FLAT, double up = 1, double down = 1) {
      (y, w) = (Settle(y, w), w * weight);
      return Block((from, y - w), (to - 110, y - w), (to - 6, y - w - (17 * down)), (to + 6, y + w + (17 * up)), (to - 110, y + w), (from, y + w));
    }
    public Pen Slash(double x0, double y0, double x1, double y1, double w) => Line(Cut.Level, Cut.Level, (x0, y0, w), (x1, y1, w));
  }

  /// <summary>Facets of a round letter; upright sides are heavier than top and bottom.</summary>
  private static (double, double, double)[] Round(double cx, double cy, double rx, double ry, double up = UP, double flat = FLAT) {
    var points = new (double, double, double)[12];
    for (var i = 0; i < 12; i++) {
      var a = (15 + (i * 30)) * Math.PI / 180;
      var (c, s) = (Math.Cos(a) / Math.Cos(Math.PI / 12), Math.Sin(a) / Math.Cos(Math.PI / 12));
      points[i] = (cx + (rx * c), cy + (ry * s), flat + ((up - flat) * Math.Min(1, Math.Abs(Math.Cos(a)) * 1.05)));
    }
    return points;
  }

  public static SortedDictionary<int, Glyph> All() {
    var letters = new SortedDictionary<int, Glyph>();
    void Add(int code, double advance, Pen pen) => letters[code] = new Glyph((int)Math.Round(advance), pen.Contours);

    foreach (var (letter, advance, draw) in Alphabet()) {
      Add(letter, advance, draw(new Pen()));
      if (char.IsLetter(letter)) Add(char.ToLowerInvariant(letter), (advance * SMALL) + 6, draw(new Pen(SMALL, 1.13)));
    }
    foreach (var (sign, advance, draw) in Signs()) Add(sign, advance, draw(new Pen()));
    // Accents would need their own cuts: the closest plain letter does the job.
    foreach (var (plain, accented) in ((char, string)[])[('A', "ÀÁÂÃÄÅ"), ('C', "Ç"), ('E', "ÈÉÊË"), ('I', "ÌÍÎÏ"), ('N', "Ñ"), ('O', "ÒÓÔÕÖØ"), ('U', "ÙÚÛÜ"), ('Y', "Ý")]) {
      foreach (var letter in accented) {
        letters[letter] = letters[plain];
        letters[char.ToLowerInvariant(letter)] = letters[char.ToLowerInvariant(plain)];
      }
    }
    return letters;
  }

  private static IEnumerable<(char Letter, double Advance, Func<Pen, Pen> Draw)> Alphabet() {
    yield return ('A', 716, p => p.Slash(72, 0, 330, CAP, 58).Slash(644, 0, 386, CAP, 80).Bar(170, 560, 208, 50));
    yield return ('B', 654, p => p.Stem(136)
      .Line(Cut.Joint, Cut.Joint, (150, TOP, FLAT), (380, TOP, FLAT), (488, 598, 66), (514, 518, UP), (488, 436, 66), (380, 385, 50), (150, 385, 50))
      .Line(Cut.Joint, Cut.Joint, (150, 385, 50), (410, 385, 50), (522, 326, 68), (556, 226, UP + 2), (522, 122, 68), (408, LOW, FLAT), (150, LOW, FLAT)));
    yield return ('C', 652, p => p.Line(Cut.Plumb, Cut.Plumb, (602, 548, 72), (510, 625, 58), (380, 656, FLAT), (244, 622, 64), (148, 512, UP), (118, 350, UP + 2), (148, 188, UP), (244, 78, 64), (380, 44, FLAT), (510, 75, 58), (606, 156, 70)));
    yield return ('D', 716, p => p.Stem(136).Line(Cut.Joint, Cut.Joint, (150, TOP, FLAT), (356, TOP, FLAT), (506, 594, 64), (592, 486, UP), (614, 350, UP + 2), (592, 214, UP), (506, 106, 64), (356, LOW, FLAT), (150, LOW, FLAT)));
    yield return ('E', 606, p => p.Stem(136).Arm(150, 552, TOP, up: 0).Arm(150, 500, MID, 50).Arm(150, 566, LOW, down: 0));
    yield return ('F', 576, p => p.Stem(136).Arm(150, 548, TOP, up: 0).Arm(150, 494, 346, 50));
    yield return ('G', 706, p => p.Line(Cut.Plumb, Cut.Square, (604, 556, 70), (510, 628, 58), (384, 656, FLAT), (246, 622, 64), (148, 512, UP), (118, 350, UP + 2), (148, 188, UP), (246, 78, 64), (384, 44, FLAT), (510, 62, 58), (580, 104, 60))
      .Block((636, 0 + 26), (636, 372), (398, 372), (404, 268), (490, 268), (490, 74)));
    yield return ('H', 726, p => p.Stem(136).Stem(590).Bar(150, 576, MID, 52));
    yield return ('I', 272, p => p.Stem(136));
    yield return ('J', 474, p => p.Line(Cut.Level, Cut.Plumb, (338, CAP, UP), (338, 236, UP), (308, 116, 72), (208, 48, 60), (112, 62, 60), (34, 122, 66)));
    yield return ('K', 684, p => p.Stem(136).Slash(196, 306, 566, CAP, 60).Slash(318, 420, 606, 0, 82));
    yield return ('L', 560, p => p.Stem(136).Arm(150, 536, LOW, down: 0));
    yield return ('M', 866, p => p.Stem(124, w: 62).Stem(738, w: 74).Line(Cut.Level, Cut.Level, (134, CAP, 76), (420, 178, 72)).Line(Cut.Level, Cut.Level, (728, CAP, 58), (442, 178, 54)));
    yield return ('N', 738, p => p.Stem(120, w: 60).Stem(618, w: 60).Slash(130, CAP, 608, 0, 86));
    yield return ('O', 732, p => p.Ring(Round(366, 350, 250, 306)));
    yield return ('P', 626, p => p.Stem(136).Line(Cut.Joint, Cut.Joint, (150, TOP, FLAT), (386, TOP, FLAT), (502, 588, 68), (536, 478, UP + 2), (502, 366, 68), (386, 308, 54), (150, 308, 54)));
    yield return ('Q', 732, p => p.Ring(Round(366, 350, 250, 306)).Line(Cut.Square, Cut.Square, (392, 208, 52), (520, 60, 66), (668, -86, 74)));
    yield return ('R', 666, p => p.Stem(136).Line(Cut.Joint, Cut.Joint, (150, TOP, FLAT), (386, TOP, FLAT), (500, 592, 68), (530, 492, UP), (500, 392, 68), (386, 338, 54), (150, 338, 54)).Slash(362, 350, 596, 0, 84));
    yield return ('S', 590, p => p.Line(Cut.Plumb, Cut.Plumb, (506, 566, 68), (420, 632, 58), (300, 655, FLAT), (180, 622, 64), (128, 530, 74), (170, 440, 74), (296, 378, 72), (424, 312, 74), (464, 200, 76), (412, 90, 66), (290, 45, FLAT), (160, 66, 60), (66, 146, 72)));
    yield return ('T', 632, p => p.Stem(316).Bar(28, 604, TOP));
    yield return ('U', 716, p => p.Line(Cut.Level, Cut.Level, (134, CAP, UP), (134, 262, UP), (170, 128, 72), (264, 56, 62), (358, 42, FLAT + 2), (452, 56, 62), (546, 128, 66), (582, 262, 66), (582, CAP, 66)));
    yield return ('V', 700, p => p.Slash(72, CAP, 336, 0, 80).Slash(628, CAP, 364, 0, 58));
    yield return ('W', 1000, p => p.Slash(72, CAP, 272, 0, 76).Slash(490, CAP, 296, 0, 56).Slash(510, CAP, 704, 0, 76).Slash(928, CAP, 728, 0, 56));
    yield return ('X', 688, p => p.Slash(88, CAP, 604, 0, 84).Slash(598, CAP, 78, 0, 60));
    yield return ('Y', 668, p => p.Stem(334, 0, 330).Line(Cut.Level, Cut.Joint, (72, CAP, 78), (336, 268, 74)).Line(Cut.Level, Cut.Joint, (596, CAP, 58), (332, 268, 58)));
    yield return ('Z', 628, p => p.Bar(56, 566, TOP).Bar(44, 584, LOW).Line(Cut.Joint, Cut.Joint, (508, 650, 70), (118, 50, 70)));

    yield return ('0', 610, p => p.Ring(Round(305, 350, 191, 306)));
    yield return ('1', 610, p => p.Stem(328).Line(Cut.Joint, Cut.Joint, (340, 640, 60), (232, 588, 58), (132, 506, 62)).Bar(136, 520, LOW));
    yield return ('2', 610, p => p.Line(Cut.Plumb, Cut.Square, (84, 540, 72), (160, 624, 60), (290, 655, FLAT), (420, 616, 66), (474, 516, UP), (440, 402, 74), (300, 252, 68), (110, 70, 62)).Bar(62, 544, LOW));
    yield return ('3', 610, p => p.Line(Cut.Plumb, Cut.Square, (86, 584, 66), (180, 640, 58), (302, 655, FLAT), (420, 616, 64), (464, 526, 74), (424, 428, 64), (324, 380, 52), (222, 372, 50))
      .Line(Cut.Square, Cut.Plumb, (222, 372, 50), (340, 366, 52), (462, 308, 68), (498, 210, UP), (448, 96, 66), (304, 45, FLAT), (176, 62, 60), (66, 134, 70)));
    yield return ('4', 610, p => p.Stem(422).Line(Cut.Level, Cut.Square, (392, CAP, 58), (92, 206, 56)).Bar(36, 584, 188, 54));
    yield return ('5', 610, p => p.Arm(150, 512, TOP, up: 0).Line(Cut.Joint, Cut.Joint, (196, 668, 58), (176, 356, 58))
      .Line(Cut.Square, Cut.Plumb, (170, 380, 52), (296, 428, 56), (420, 386, 68), (484, 238, UP), (438, 104, 68), (302, 45, FLAT), (178, 62, 60), (68, 134, 70)));
    yield return ('6', 610, p => p.Ring(Round(312, 226, 184, 180)).Line(Cut.Plumb, Cut.Joint, (516, 586, 66), (426, 642, 58), (312, 648, 60), (194, 566, 70), (132, 420, 76), (122, 236, 74)));
    yield return ('7', 610, p => p.Bar(48, 560, TOP).Line(Cut.Joint, Cut.Level, (490, 648, 74), (372, 400, 78), (252, 0, 84)));
    yield return ('8', 610, p => p.Ring(Round(305, 516, 158, 138, 70, 52)).Ring(Round(305, 216, 190, 170, UP, 56)));
    yield return ('9', 610, p => p.Ring(Round(298, 474, 184, 180)).Line(Cut.Plumb, Cut.Joint, (94, 114, 66), (184, 58, 58), (298, 52, 60), (416, 134, 70), (478, 280, 76), (488, 464, 74)));
  }

  private static Pen Star(Pen p, double cx, double cy, double outer, double inner, int tips) => p.Fill(Tips(cx, cy, outer, inner, tips));

  private static (double, double)[] Tips(double cx, double cy, double outer, double inner, int tips) =>
    [.. Enumerable.Range(0, tips * 2).Select(i => { var (a, r) = ((90 + (i * 180.0 / tips)) * Math.PI / 180, i % 2 == 0 ? outer : inner); return (cx + (Math.Cos(a) * r), cy + (Math.Sin(a) * r)); })];

  private static Pen Dot(Pen p, double cx, double cy, double r) =>
    p.Fill([.. Enumerable.Range(0, 8).Select(i => { var a = (22.5 + (i * 45)) * Math.PI / 180; return (cx + (Math.Cos(a) * r), cy + (Math.Sin(a) * r)); })]);

  private static IEnumerable<(char Sign, double Advance, Func<Pen, Pen> Draw)> Signs() {
    yield return (' ', 250, p => p);
    yield return ('\u00A0', 250, p => p);
    yield return ('.', 250, p => Dot(p, 125, 78, 88));
    yield return (',', 250, p => Dot(p, 125, 78, 88).Fill((150, 90), (206, 70), (110, -122), (58, -96)));
    yield return (':', 270, p => Dot(Dot(p, 135, 110, 86), 135, 462, 86));
    yield return (';', 270, p => Dot(Dot(p, 135, 110, 86), 135, 462, 86).Fill((160, 120), (216, 100), (120, -92), (68, -66)));
    yield return ('!', 280, p => Dot(p.Fill((52, 700), (228, 700), (184, 236), (96, 236)), 140, 80, 88));
    yield return ('?', 540, p => Dot(p.Line(Cut.Plumb, Cut.Level, (62, 560, 70), (140, 632, 58), (262, 655, FLAT), (386, 614, 64), (432, 520, UP), (390, 420, 72), (286, 346, 66), (262, 226, 64)), 262, 80, 88));
    yield return ('\'', 230, p => p.Fill((44, 712), (186, 712), (148, 440), (82, 440)));
    yield return ('’', 230, p => p.Fill((44, 712), (186, 712), (126, 440), (70, 456)));
    yield return ('"', 400, p => p.Fill((44, 712), (180, 712), (146, 440), (80, 440)).Fill((222, 712), (358, 712), (322, 440), (256, 440)));
    yield return ('-', 380, p => p.Fill((48, 262), (332, 270), (336, 384), (44, 376)));
    yield return ('–', 560, p => p.Fill((48, 262), (512, 270), (516, 380), (44, 372)));
    yield return ('—', 820, p => p.Fill((48, 262), (772, 270), (776, 380), (44, 372)));
    yield return ('_', 560, p => p.Fill((20, -90), (540, -90), (540, 0), (20, 0)));
    yield return ('+', 560, p => p.Fill((224, 90), (336, 90), (336, 560), (224, 560)).Fill((46, 270), (514, 270), (514, 380), (46, 380)));
    yield return ('=', 560, p => p.Fill((52, 164), (508, 164), (508, 272), (52, 272)).Fill((52, 384), (508, 384), (508, 492), (52, 492)));
    yield return ('×', 520, p => p.Line(Cut.Square, Cut.Square, (92, 162, 58), (428, 498, 58)).Line(Cut.Square, Cut.Square, (92, 498, 58), (428, 162, 58)));
    yield return ('✕', 560, p => p.Line(Cut.Square, Cut.Square, (86, 130, 66), (474, 560, 66)).Line(Cut.Square, Cut.Square, (86, 560, 66), (474, 130, 66)));
    yield return ('*', 440, p => p.Line(Cut.Square, Cut.Square, (220, 370, 44), (220, 690, 44)).Line(Cut.Square, Cut.Square, (82, 450, 44), (358, 610, 44)).Line(Cut.Square, Cut.Square, (82, 610, 44), (358, 450, 44)));
    yield return ('/', 460, p => p.Slash(66, -60, 394, 750, 54));
    yield return ('\\', 460, p => p.Slash(394, -60, 66, 750, 54));
    yield return ('|', 240, p => p.Fill((68, -100), (172, -100), (172, 780), (68, 780)));
    yield return ('(', 360, p => p.Line(Cut.Level, Cut.Level, (286, 770, 58), (170, 600, 66), (134, 340, 70), (170, 80, 66), (286, -90, 58)));
    yield return (')', 360, p => p.Line(Cut.Level, Cut.Level, (74, 770, 58), (190, 600, 66), (226, 340, 70), (190, 80, 66), (74, -90, 58)));
    yield return ('[', 350, p => p.Fill((74, -90), (314, -90), (314, 12), (204, 12), (204, 668), (314, 668), (314, 770), (74, 770)));
    yield return (']', 350, p => p.Fill((276, -90), (36, -90), (36, 12), (146, 12), (146, 668), (36, 668), (36, 770), (276, 770)));
    yield return ('<', 520, p => p.Line(Cut.Plumb, Cut.Plumb, (450, 560, 60), (120, 325, 62), (450, 90, 60)));
    yield return ('>', 520, p => p.Line(Cut.Plumb, Cut.Plumb, (70, 560, 60), (400, 325, 62), (70, 90, 60)));
    yield return ('%', 860, p => p.Ring(Round(210, 520, 118, 128, 54, 44)).Ring(Round(650, 180, 118, 128, 54, 44)).Slash(230, 0, 630, CAP, 48));
    yield return ('&', 730, p => p.Ring(Round(300, 536, 118, 116, 64, 48))
      .Line(Cut.Joint, Cut.Level, (232, 452, 60), (430, 214, 74), (636, 0, 84))
      .Line(Cut.Joint, Cut.Level, (262, 420, 56), (150, 318, 68), (124, 200, 76), (178, 92, 66), (300, 45, FLAT), (440, 84, 60), (544, 196, 58), (584, 352, 60)));
    yield return ('#', 700, p => p.Slash(210, 0, 290, CAP, 48).Slash(420, 0, 500, CAP, 48).Bar(60, 650, 470, 46).Bar(50, 640, 230, 46));
    yield return ('@', 840, p => p.Ring(Round(420, 300, 330, 330, 52, 46)).Ring(Round(410, 300, 118, 128, 54, 46)).Line(Cut.Square, Cut.Square, (560, 440, 46), (560, 240, 48), (640, 180, 46)));
    yield return ('•', 330, p => Dot(p, 165, 325, 92));
    yield return ('·', 250, p => Dot(p, 125, 340, 74));
    yield return ('…', 760, p => Dot(Dot(Dot(p, 125, 78, 86), 380, 78, 86), 635, 78, 86));
    yield return ('→', 820, p => p.Block((60, 266), (460, 266), (460, 120), (770, 325), (460, 530), (460, 384), (60, 384)));
    yield return ('←', 820, p => p.Block((760, 266), (360, 266), (360, 120), (50, 325), (360, 530), (360, 384), (760, 384)));
    yield return ('▶', 640, p => p.Fill((84, 20), (580, 335), (84, 650)));
    yield return ('✓', 700, p => p.Line(Cut.Square, Cut.Square, (92, 330, 66), (272, 130, 70), (610, 590, 62)));
    yield return ('★', 800, p => Star(p, 400, 322, 392, 186, 5));
    // The coin of the game, for prices in the middle of a sentence.
    yield return ('✪', 820, p => p.Fill(Tips(410, 330, 372, 372, 7)).Hole(Tips(410, 322, 268, 124, 5)));
    yield return ('✦', 700, p => Star(p, 350, 335, 370, 118, 4));
    yield return ('✨', 820, p => Star(Star(Star(p, 340, 290, 320, 100, 4), 660, 590, 160, 52, 4), 690, 130, 118, 40, 4));
    yield return ('♥', 780, p => p.Fill((390, -10), (120, 250), (60, 400), (84, 540), (190, 630), (300, 620), (390, 530), (480, 620), (590, 630), (696, 540), (720, 400), (660, 250)));
    yield return ('⚡', 560, p => p.Fill((330, 730), (70, 290), (256, 300), (170, -50), (500, 430), (300, 420), (430, 730)));
    yield return ('❄', 800, p => {
      for (var i = 0; i < 3; i++) {
        var (c, s) = (Math.Cos((90 + (i * 60)) * Math.PI / 180), Math.Sin((90 + (i * 60)) * Math.PI / 180));
        (double, double, double) At(double along, double side, double w) => (400 + (c * along) - (s * side), 335 + (s * along) + (c * side), w);
        p.Line(Cut.Square, Cut.Square, At(-380, 0, 34), At(380, 0, 34));
        foreach (var way in (int[])[-1, 1]) {
          p.Line(Cut.Square, Cut.Square, At(way * 190, 0, 28), At(way * 320, 118, 28));
          p.Line(Cut.Square, Cut.Square, At(way * 190, 0, 28), At(way * 320, -118, 28));
        }
      }
      return p;
    }
    );
    yield return ('☣', 800, p => {
      Dot(p, 400, 340, 78);
      foreach (var a in (double[])[90, 210, 330]) {
        var (c, s) = (Math.Cos(a * Math.PI / 180), Math.Sin(a * Math.PI / 180));
        p.Line(Cut.Square, Cut.Square, [.. new (double X, double Y)[] { (238, 168), (330, 190), (376, 96), (376, -96), (330, -190), (238, -168) }.Select(q => (400 + (c * q.X) - (s * q.Y), 320 + (s * q.X) + (c * q.Y), 42.0))]);
        p.Line(Cut.Square, Cut.Square, (400 + (c * 60), 340 + (s * 60), 34), (400 + (c * 200), 330 + (s * 200), 40));
      }
      return p;
    }
    );
    yield return ('⚔', 860, p => {
      foreach (var way in (int[])[-1, 1]) {
        (double, double) M(double x, double y) => (430 + (way * x), y);
        p.Fill(M(330, 700), M(200, 640), M(-250, 180), M(-170, 100), M(300, 560));
        p.Fill(M(-310, 270), M(-90, 50), M(-30, 110), M(-250, 330));
        p.Fill(M(-250, 130), M(-190, 70), M(-300, -50), M(-370, 20));
      }
      return p;
    }
    );
    yield return ('⚓', 780, p => p.Ring(Round(390, 600, 74, 74, 40, 40)).Stem(390, 0, 560, 46).Bar(230, 550, 430, 42)
      .Line(Cut.Square, Cut.Square, (70, 250, 50), (130, 90, 54), (290, -6, 54), (490, -6, 54), (650, 90, 54), (710, 250, 50)));
  }

  /// <summary>Pairs that would leave a hole between them.</summary>
  public static Dictionary<(char, char), int> Kerning() {
    var pairs = new Dictionary<(char, char), int>();
    foreach (var (left, right, value) in ((string, string, int)[])[
      ("A", "VWYT", -78), ("VWYT", "A", -78), ("L", "TVWY", -92), ("P", "A", -84), ("F", "A", -70), ("R", "VWYT", -26), ("K", "OCGQ", -26), ("O", "AVWYX", -22), ("DQ", "AVWYX", -22), ("T", "OCGQ", -20), ("Y", "OCGQ", -34), ("VW", "OCG", -14), ("A", "OCGQU", -14),
    ]) {
      foreach (var a in left) {
        foreach (var b in right) {
          pairs[(a, b)] = value;
          pairs[(char.ToLowerInvariant(a), char.ToLowerInvariant(b))] = (int)(value * SMALL);
        }
      }
    }
    // A capital followed by small letters.
    foreach (var a in "TVWYPF") {
      foreach (var b in "aegoqcsurnmxzvwy") pairs[(a, b)] = a is 'T' or 'Y' ? -46 : a is 'P' or 'F' ? (b == 'a' ? -60 : -10) : -30;
    }
    return pairs;
  }
}
