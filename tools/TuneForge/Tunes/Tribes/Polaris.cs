namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Polaris: the ice age, on foot. The step is always the same, up a fifth and down again, and all that changes is where it
/// comes down. Every time around it is closer, and a bit more of the silence between the steps has frozen over. In the end
/// nobody goes home any more: every step begins where the last one landed, a degree higher each, until there is a foot in the
/// air, and it stays there. It's your move. There isn't a single black key in all of this: everything is white.
/// </summary>
public static class Polaris {
  // Three steps, and a look back from higher up. The octaves count from whoever walks.
  private const string AT_HOME = "E0 B0 E0 | E0 B0 F0 | E0 B0 E0 | D1 C1 B0", HOME_AGAIN = "E0 B0 E0 | E0 B0 F0 | E0 B0 E0 | F1 E1 B0";
  // The same steps on the only white key whose fifth comes out too short.
  private const string BENT = "B0 F1 B0 | B0 F1 C1 | B0 F1 B0 | A1 G1 F1";
  // Nobody looks back any more. The eighth step would be the octave.
  private const string ON_AND_ON = "E0 B0 E0 | E0 B0 F0 | F0 C1 G0 | G0 D1 A0 | A0 E1 B0 | B0 F1 C1 | C1 G1 D1 | D1 A1";
  private const string TWICE_THE_FEET = "E0 B0 E0 B0 | E0 B0 F0 C1 | F0 C1 G0 D1 | G0 D1 A0 E1 | A0 E1 B0 F1 | B0 F1 C1 G1 | C1 G1 D1 A1 | D1 A1";

  public static Tune Write(Band band) {
    var tune = new Tune("Ice Age, Your Move", 74, 4, 26) { Seed = 115, Echo = 2.8, Loops = false, Tail = 2.6, Fermata = 0, Lilt = 0, Sway = 0.005, Even = 0.2, Light = 1.5, Human = 1.15 }
      .Harmonize("""
        E5 |
        E5 | E5 F5 | E5 | Em7 |
        E5 | Em7b9 F5 | E5 | Em7 |
        Bm7b5 | Bm7b5 C5 | Bm7b5 | Bm7b5 |
        E5 | E5 F5 | E5 | F5 E5 |
        E5 | E5 F5 | F5 G5 | G5 A5 | A5 Bm7b5 | Bm7b5 C5 | C5 D5 | D5 |
        E5
        """);
    // How many beats a foot stays on the ground. Whatever is missing to two is a hole, and the holes get smaller.
    const double far = 1.1, near = 1.3, nearer = 1.5, here = 1.7, everywhere = 1.9;

    // A thread of glass from the beginning to the end. It has the first notes of the main theme, too: one for every time around.
    tune.Add(new Part("glass", band.RubbedGlass(), 4, new Seat(0.6, 1.8), -30, 0.8) { Role = Role.Melody, Players = 2, Freedom = 0, Pulse = 0, Holds = true })
      .Play(1, $"{Still("B5", 5)} | {Still("D6", 4)} | {Still("E6", 4)} | {Still("A6", 4)} | {Still("G6", 7)} | G6*2 E6*2 | _*4")
      .Swell((1, 0.36), (2, 0.54), (6, 0.56), (10, 0.62), (13.8, 0.64), (14, 0.5), (17.8, 0.58), (18, 0.7), (25, 0.95), (25.6, 0.84), (26.2, 0.7), (27, 0.4));
    // The last note is where the foot should have come down.
    tune.Add(new Part("the last step", band.Glass(9), 4, new Seat(0.5, 1.5), -24.5, 0.7) { Role = Role.Melody, Freedom = 0, Pulse = 0 }).Play(25, "-*2 E6*2 | _*4");

    // Far away there is an echo. The closer it comes, the drier it is.
    tune.Add(new Part("horns", band.ColdHorns(), 4, new Seat(-0.8, 2.9), -24, 0.85) { Role = Role.Melody, Pulse = 0.05, Freedom = 1.3 })
      .Play(2, Walk(AT_HOME, far, 3)).Play(6, Walk(AT_HOME, near, 3)).Play(10, Walk(BENT, nearer, 3)).Strides(2, 0.5, 0.56).Strides(6, 0.62, 0.7).Strides(10, 0.78, 0.86);
    tune.Add(new Part("horns, closer", band.ColdHorns(), 4, new Seat(-0.8, 1.9), -18, 0.22) { Role = Role.Melody, Pulse = 0.05, Freedom = 1.3 })
      .Play(14, Walk(HOME_AGAIN, here, 3)).Play(18, Walk(ON_AND_ON, everywhere, 3)).Strides(14, 0.76, 0.82).Strides(18, 0.78, 1.08, 8);
    tune.Add(new Part("bassoons", band.LowReeds(), 4, new Seat(0.7, 1.8), -24.5, 0.25) { Role = Role.Melody, Pulse = 0.05, Freedom = 1.2 })
      .Play(6, Walk(AT_HOME, near, 2)).Play(10, Walk(BENT, nearer, 2)).Play(14, Walk(HOME_AGAIN, here, 1)).Play(18, Walk(ON_AND_ON, everywhere, 1))
      .Strides(6, 0.54, 0.6).Strides(10, 0.66, 0.72).Strides(14, 0.78, 0.84).Strides(18, 0.8, 1, 8);
    tune.Add(new Part("brass", band.Brass(1100), 4, new Seat(0.5, 2.5), -25, 0.35) { Role = Role.Melody, Pulse = 0.05, Freedom = 1.2 }).Play(10, Walk(BENT, nearer, 2)).Strides(10, 0.66, 0.76);
    tune.Add(new Part("brass, closer", band.Brass(2000), 4, new Seat(0.4, 2.0), -19, 0.15) { Role = Role.Melody, Pulse = 0.05, Freedom = 1.2 })
      .Play(14, Walk(HOME_AGAIN, here, 2)).Play(18, Walk(ON_AND_ON, everywhere, 2)).Strides(14, 0.72, 0.8).Strides(18, 0.76, 1.1, 8);
    tune.Add(new Part("violins", band.ColdViolins(), 4, new Seat(1.2, 2.2), -21, 0.22) { Role = Role.Melody, Players = 2, Pulse = 0, Freedom = 1.1 })
      .Play(14, Walk(HOME_AGAIN, here, 4)).Play(18, Walk(ON_AND_ON, everywhere, 4)).Strides(14, 0.62, 0.74).Strides(18, 0.7, 1.08, 8);

    // Somebody out there remembers how the main theme begins. Its only black key is gone.
    tune.Add(new Part("choir", band.Choir(2300), 4, new Seat(0, 3.2), -28, 1) { Role = Role.Melody, Players = 2, Holds = true, Pulse = 0 })
      .Play(7, "F4 A4/2 B4/2 E5*2 | D5*2 B4*1.5 -/2").Swell((7, 0.6), (7.6, 0.82), (8.4, 0.7), (9, 0.4));

    // The weight. It has nothing but the note that everybody stands on, so that the fifth is news every time.
    tune.Add(new Part("low strings", band.LowStrings(1600), 4, new Seat(-0.5, 1.9), -21.5, 0.18) { Players = 2, Holds = true, Pulse = 0 })
      .Play(6, Lean("E1 E2", "F1 F2", "E1 E2", near)).Play(10, Lean("B1", "C2", "B1", nearer)).Play(14, Lean("E1 E2", "F1 F2", "F1 F2, E1 E2", here))
      .Pushes(6, 0.44, 0.52).Pushes(10, 0.62, 0.72).Pushes(14, 0.82, 0.9);
    tune.Add(new Part("low strings, marching", band.LowStrings(2200, 0.5), 4, new Seat(-0.5, 1.9), -20, 0.12) { Role = Role.Melody, Players = 2, Pulse = 0.05 }).Play(18, Walk(TWICE_THE_FEET, 0, 1)).Strides(18, 0.8, 1.06, 8);

    tune.Add(new Part("feet", band.BigDrum(), 4, new Seat(-0.2, 2.2), -31.5, 0.25) { Role = Role.Beat, Pulse = 0.06 })
      .Play(6, string.Join(" | ", Enumerable.Repeat("C2*2 C2*2?", 19))).Play(25, "C2 -*3").Swell((6, 0.3), (14, 0.5), (18, 0.6), (25, 0.9));
    // Never more often than it has to.
    tune.Add(new Part("timpani", band.Timpani(), 4, new Seat(0.5, 3.0), -27.5, 0.4) { Role = Role.Beat, Pulse = 0 })
      .Play(10, "B2? -*3").Play(13, "-*1.5 G2/2? F2 -").Play(14, "E2 -*3 | -*1.5 B2/2? F2 - | -*4 | F2 - E2 -").Play(18, "E2 -*3 | -*2 F2 - | -*2 G2 - | -*2 A2 - | -*1.5 E2/2? B2 - | -*1.5 F2/2? C2 - | -*1.5 G2/2? D2 - | D2 -/2 A2/2 -*2")
      .Swell((10, 0.55), (14, 0.7), (18, 0.7), (25, 1));
    // Something large has broken off. It takes a while to be heard here.
    tune.Add(new Part("far away", band.BigDrum(), 4, new Seat(-1.2, 3.2), -31, 1) { Role = Role.Beat, Pulse = 0 })
      .Play(5, "-*3 -/2 C2/2").Play(9, "-*3 C2").Play(14, "C2 -*3").Play(18, "C2 -*3").Play(25, "C2 -*3").Swell((5, 0.5), (13, 0.6), (18, 0.75), (25, 0.95));
    return tune;
  }

  private static string Still(string note, int bars) => string.Join(" | ", Enumerable.Repeat($"{note}*4", bars));

  /// <summary>Down, up, down, always in the same time. How long the foot stays there is another matter, and no two steps in a row are the same.</summary>
  /// <param name="steps">Where each of them begins, how far up it goes and where it lands: one that doesn't say so never lands, and with four notes there are two of them.</param>
  /// <param name="stays">Beats that a foot stays on the ground.</param>
  /// <param name="octaves">Who walks: a bass on 1, a horn on 3, both together on 1 and 3.</param>
  private static string Walk(string steps, double stays, params int[] octaves) => string.Join(" | ", steps.Split(" | ").Select((step, i) => {
    var notes = step.Split(' ').Select(note => $"[{string.Join(' ', octaves.Select(octave => note[..^1] + (note[^1] - '0' + octave)))}]").ToArray();
    var ground = Math.Min(1.95, stays * (i % 4) switch { 0 => 0.94, 1 => 1.1, 2 => 0.88, _ => 1.18 });
    return $"{notes[0]}*1.5 {notes[1]}/2! " + (notes.Length switch { 2 => "-*2", 3 => $"{notes[2]}*{ground} -*{2 - ground}", _ => $"{notes[2]}*1.5 {notes[3]}/2!" });
  }));

  /// <summary>Four bars for whoever only pushes: home, a hair further, home, and what comes after it.</summary>
  private static string Lean(string home, string further, string last, double stays) {
    string Whole(string notes) => $"[{notes}]*{2 + stays} -*{2 - stays}";
    string Halves(string first, string second) => $"[{first}]*2 [{second}]*{stays} -*{2 - stays}";
    return $"{Whole(home)} | {Halves(home, further)} | {Whole(home)} | {(last.Split(", ") is [var one, var other] ? Halves(one, other) : Whole(last))}";
  }

  /// <summary>How strong the steps are from one bar to another; in a round of four the second and the last one are heavier.</summary>
  private static Part Strides(this Part part, int bar, double from, double to, int bars = 4) {
    double[] heavy = [0.95, 1.05, 0.92, 1.1];
    for (var i = 0; i < bars; i++) {
      var force = (from + ((to - from) * i / (bars - 1))) * (bars == 4 ? heavy[i] : 1);
      part.Swell((bar + i, force), (bar + i + 0.96, force));
    }
    return part;
  }

  /// <summary>Pushes once in every bar, the most when the foot comes down.</summary>
  private static Part Pushes(this Part part, int bar, double from, double to) {
    for (var i = 0; i < 4; i++) {
      var force = from + ((to - from) * i / 3);
      part.Swell((bar + i, force * 0.5), (bar + i + 0.35, force * 0.82), (bar + i + 0.55, force * 1.08), (bar + i + 0.75, force * 0.9), (bar + i + 0.95, force * 0.55));
    }
    return part;
  }
}
