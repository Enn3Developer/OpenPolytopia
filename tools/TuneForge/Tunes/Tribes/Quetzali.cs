namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Quetzali: up the stairs of the temple two at a time, one long step and two short ones. A clay ocarina goes first; behind
/// it two pan flutes share the breath, a puff each, and on the terrace a small guitar admires the view. Something green and
/// red flies over now and then. Going down is quicker, and not planned.
/// </summary>
public static class Quetzali {
  private const string UP = "A4/2! C5/4 D5/4 E5 D5/2 E5/4 D5/4 C5 | C5/2! D5/4 E5/4 G5 E5/2 G5/4 E5/4 D5 | D5/2! E5/4 G5/4 A5 G5/2 A5/4 G5/4 E5 | D5/2 E5/4 D5/4 C5/2 D5/4 C5/4 B4*1.5 -/2";
  private const string UP_AGAIN = "A4/2! C5/4 D5/4 E5 A5/2! G5/4 E5/4 D5 | C5/2 D5/4 C5/4 A4 F5/2! E5/4 D5/4 C5 | B4/2 C5/4 D5/4 E5/2 D5/4 C5/4 B4/2 G4/4 A4/4 B4 | (B4)A4*2.5 -*1.5";
  // Halfway up there is a terrace, and a view.
  private const string VIEW = "(D5)E5*1.5! G5/2 A5/2 G5/2? E5/2 G5/2? | (C5)D5*1.5 G4/2? B4/2 D5/2? G5 | E4 G4/2 A4/2 D5*2! | C5*2 A4*1.5 -/2";
  private const string LONG_VIEW = "(D5)E5*1.5! G5/2 C6/2 B5/2? A5/2 G5/2? | (C5)D5*1.5 G4/2? B4/2 D5/2? G5 | E5/2! D5/2? B4/2 G4/2? B4/2 D5/2? E5/2 G5/2? | (B4)A4*1.5 C5/2? A4*1.5 -/2";
  // Once more, taking the last steps two at a time.
  private const string UP_AND_UP = "A4/2! C5/4 D5/4 E5/2 E5/4 G5/4 D5/2 E5/4 D5/4 C5/2 B4/2? | C5/2! D5/4 E5/4 G5/2 G5/4 A5/4 E5/2 G5/4 E5/4 D5 | D5/2! E5/4 G5/4 A5/2 A5/4 C6/4 G5/2 A5/4 G5/4 E5/2 D5/2? | D5/2 E5/4 D5/4 C5/2 D5/4 C5/4 B4*1.5 -/2";
  private const string AM = "A3 C4 E4 A4", C = "G3 C4 E4 G4", G = "G3 B3 D4 G4", EM = "G3 B3 E4 G4", F = "A3 C4 F4 A4";
  private const string STRUM = "12! . 34? 34?^ 12 . 34? 34?^ 12! . 34? 34?^ 12 . 34?^ .";
  private const string STAIRS = $"{AM} | {C} | {G} | {EM} | {AM} | {F} | {EM} | {AM}", TERRACE = $"{C} | {G} | {AM} | {F} | {C} | {G} | {EM} | {AM}";

  public static Tune Write(Band band) {
    var tune = new Tune("Feathers on the Stairs", 104, 4, 37) { Seed = 111, Echo = 1.9, Loops = false, Tail = 1.8, Fermata = 0.5, Lilt = 0.03, Sway = 0.014, Even = 0.35, Human = 1.25 }
      .Harmonize("""
        Am | Am |
        Am | C | G | Em7 | Am | Fmaj7 | Em7 | Am |
        C | G | Am | Fmaj7 | C | G | Em7 | Am |
        Am | C | G | Em7 | Am | Fmaj7 | Em7 | Am |
        Fmaj7 | C | G | Am |
        Am | Fmaj7 | Em7 | Am |
        Am | Am | Am
        """)
      .Breathe(0.04, 3, 11, 19).Breathe(0.08, 27).Breathe(0.10, 31).Settle(35, 0.3);

    tune.Add(new Part("ocarina", band.Ocarina(), 4, new Seat(0.3, 1.4), -21.5, 0.4) { Role = Role.Melody, Breath = 3.6, Freedom = 1.25, Pulse = 0.12, Grace = 0.05 })
      .Play(3, UP).Play(7, UP_AGAIN)
      .Play(14, "-*2 -/2 C5/2? D5/2? F5/2?", 0.75).Play(18, "-*2 -/2 E5/4? D5/4? C5/2? B4/2?", 0.75)
      .Play(19, UP_AND_UP).Play(23, UP_AGAIN).Play(27, "A4*1.5 C5/2 F5*1.5 E5/2 | G5*1.5 E5/2 C5*1.5 -/2 | B4*1.5 D5/2 G5*1.5 F5/2 | E5*3 -", 0.85)
      .Play(31, UP_AGAIN).Play(35, "-*4 | -*4 | (B4)A4*2 -*2", 0.8)
      .Swell((3, 0.6), (5, 0.76), (6, 0.62), (7, 0.72), (10, 0.58), (14, 0.5), (19, 0.68), (21, 0.84), (23, 0.78), (26, 0.6), (27, 0.56), (29.5, 0.76), (31, 0.8), (34, 0.62), (36, 0.5), (38, 0.42));
    tune.Add(new Part("charango", band.Mandolin(), 4, new Seat(-0.2, 1.1), -21, 0.28) { Role = Role.Melody, Freedom = 1.25, Pulse = 0.14, Grace = 0.05, Pedal = 0.4 })
      .Play(11, VIEW).Play(15, LONG_VIEW).Swell((11, 0.62), (14, 0.7), (15, 0.7), (17, 0.76), (19, 0.6));
    // Left, right, left, right.
    tune.Add(new Part("pan flute", band.PanFlute(), 4, new Seat(-1.2, 1.5), -23, 0.4) { Role = Role.Melody, Pulse = 0.08, Freedom = 1.1 })
      .Play(11, Puff("E5 D5 C5 C5 E5 D5 B4 C5", isLate: false), 0.8).Play(23, Puff("E5 C5 B4 C5", isLate: false), 0.8).Play(27, Puff("C5 E5 D5 C5", isLate: false), 0.8)
      .Swell((11, 0.62), (14, 0.7), (15, 0.7), (18, 0.6), (23, 0.6), (27, 0.55), (30, 0.6));
    tune.Add(new Part("other pan flute", band.PanFlute(), 4, new Seat(1.2, 1.5), -23, 0.4) { Role = Role.Melody, Pulse = 0.08, Freedom = 1.1 })
      .Play(11, Puff("G4 B4 A4 A4 G4 B4 G4 A4", isLate: true), 0.8).Play(23, Puff("C5 A4 G4 A4", isLate: true), 0.8).Play(27, Puff("A4 G4 B4 A4", isLate: true), 0.8)
      .Swell((11, 0.62), (14, 0.7), (15, 0.7), (18, 0.6), (23, 0.6), (27, 0.55), (30, 0.6));

    const string bounce = "1! . 3 4 . 3 2 . 3 4 . 3 1 . 4 . | 1! . 3 4 . 3 2 . 3 4 . 2 3 . 4 .";
    tune.Add(new Part("marimba", band.Marimba(), 4, new Seat(-0.55, 1.3), -25, 0.26) { Pulse = 0.19 })
      .Pick(1, 4, bounce, $"{AM} | {AM}").Pick(3, 4, bounce, STAIRS).Pick(11, 4, "1! . . 3 . . 4 . 2 . . 3 . . 4 .", TERRACE)
      .Pick(19, 4, bounce, STAIRS).Pick(27, 4, "1 . 3 . 4 . 3 . 2 . 3 . 4 . 3 .", $"{F} | {C} | {G} | {AM}").Pick(31, 4, bounce, $"{AM} | {F} | {EM} | {AM}")
      // Down.
      .Play(35, "E5/3 D5/3? C5/3? D5/3 C5/3? A4/3? C5/3 A4/3? G4/3? A4/3 G4/3? E4/3? | G4/3 E4/3? D4/3? E4/3 C4/3? A3/3? [E3 A3] -/2 [E3 G3]/2? | [A2 E3 A3]*2 -*2", 0.85)
      .Swell((1, 0.62), (3, 0.54), (11, 0.6), (19, 0.6), (26, 0.62), (27, 0.5), (31, 0.68), (35, 0.62), (37, 0.6));
    tune.Add(new Part("small guitar", band.Ukulele(), 4, new Seat(0.95, 1.3), -27.5, 0.22) { Roll = 0.8, Pulse = 0.13 })
      .Pick(7, 2, ". . 234 234^? . . 234 234^?", $"{AM} | {F} | {EM} | {AM}")
      .Pick(11, 4, STRUM, TERRACE)
      .Pick(19, 4, STRUM, STAIRS)
      .Play(27, "[A3 C4 F4 A4]*4 | [G3 C4 E4 G4]*4 | [G3 B3 D4 G4]*4 | [A3 C4 E4 A4]*3 -", 0.8).Pick(31, 4, STRUM, $"{AM} | {F} | {EM} | {AM}").Play(35, "[A3 C4 E4 A4]*2? [G3 C4 E4 G4]*2? | [G3 B3 E4 G4]*1.5? -*2.5 | [A3 C4 E4 A4]*2 -*2", 0.8)
      .Swell((7, 0.5), (11, 0.6), (19, 0.66), (26, 0.6), (27, 0.55), (31, 0.72), (37, 0.6));
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(0, 1.8), -21.5, 0.08) { Role = Role.Bass, Pulse = 0.19 })
      .Play(3, "A1*1.5 E2/2 A1*1.5 -/2 | C2*1.5 G2/2 C2*1.5 -/2 | G2*1.5 D2/2 G2*1.5 -/2 | E2*1.5 B1/2 E2*1.5 -/2 | A1*1.5 E2/2 A1*1.5 -/2 | F2*1.5 C2/2 F2*1.5 -/2 | E2*1.5 B1/2 E2*1.5 -/2 | A1*1.5 E2/2 A1*1.5 -/2")
      .Play(11, "C2*1.5 G2/2 C2 G2 | G2*1.5 D2/2 G2 B1 | A1*1.5 E2/2 A1 G2 | F2*1.5 C2/2 F2 A1 | C2*1.5 G2/2 C2 G2 | G2*1.5 D2/2 G2 B1 | E2*1.5 B1/2 E2 E2 | A1*1.5 E2/2 A1*1.5 -/2")
      .Play(19, "A1*1.5 E2/2 A1*1.5 -/2 | C2*1.5 G2/2 C2*1.5 -/2 | G2*1.5 D2/2 G2*1.5 -/2 | E2*1.5 B1/2 E2*1.5 -/2 | A1*1.5 E2/2 A1*1.5 -/2 | F2*1.5 C2/2 F2*1.5 -/2 | E2*1.5 B1/2 E2*1.5 -/2 | A1*1.5 E2/2 A1*1.5 -/2")
      .Play(27, "F2*4 | C2*4 | G2*4 | A1*3 -", 0.8).Play(31, "A1*1.5 E2/2 A1*1.5 -/2 | F2*1.5 C2/2 F2*1.5 -/2 | E2*1.5 B1/2 E2*1.5 -/2 | A1*1.5 E2/2 A1*1.5 -/2").Play(35, "A1*4 | -*2 E2 G2/2? -/2 | A1*2 -*2")
      .Swell((3, 0.56), (11, 0.62), (19, 0.68), (27, 0.5), (31, 0.72), (35, 0.6), (37, 0.6));

    // Hollow trunks, from the largest to the smallest.
    tune.Add(new Part("log drums", band.Toms(), 4, new Seat(0.4, 1.8), -28, 0.3) { Role = Role.Beat, Pulse = 0.13 })
      .Tap(1, 26, 4, "a...c.b.a..dc.b.|a...c.b.a.d.c.bd", ('a', 45, 0.66), ('b', 57, 0.4), ('c', 52, 0.46), ('d', 60, 0.34)).Play(30, "-*2 A2/2 E3/4 E3/4 A3/4 A3/4 C4/4 C4/4").Tap(31, 4, 4, "a...c.b.a..dc.b.|a...c.b.a.d.c.bd", ('a', 45, 0.72), ('b', 57, 0.46), ('c', 52, 0.5), ('d', 60, 0.4)).Play(37, "A2 -*3", 0.8)
      .Swell((1, 0.6), (3, 0.5), (11, 0.62), (19, 0.68), (26, 0.6), (30, 0.6), (31, 0.76), (37, 0.55));
    tune.Add(new Part("seeds", band.Hands(5000), 4, new Seat(-1.4, 1.8), -47, 0.24) { Role = Role.Beat, Pulse = 0.06 })
      .Tap(3, 24, 4, "x.ssx.ssx.ssx.ss", ('x', 70, 0.55), ('s', 70, 0.3)).Tap(31, 4, 4, "x.ssx.ssx.ssx.ss", ('x', 70, 0.6), ('s', 70, 0.34)).Swell((3, 0.45), (11, 0.6), (19, 0.7), (26, 0.5), (31, 0.75));
    // Whoever owns the feathers.
    tune.Add(new Part("birds", band.Whistle(), 4, new Seat(1.6, 3.2), -39, 0.8) { Role = Role.Beat, Pulse = 0 })
      .Play(2, "-*2 E6>A5/3? E6>A5/3? -/3 -").Play(10, "-*2.5 C6>E6/4? D6>G5/4? -").Play(20, "-*3 D6>B5/4? E6>C6/4? -/2").Play(29, "-*2.5 E6>G5/3? -*1.1666667").Play(33, "-*2.75 C6>D6/4? E6>A5/4? -*0.75")
      .Swell((2, 0.7), (10, 0.55), (36, 0.6));
    return tune;
  }

  /// <summary>Two short breaths on the same note in every bar. Whoever is late answers right after the other one.</summary>
  private static string Puff(string notes, bool isLate) =>
    string.Join(" | ", notes.Split(' ').Select(note => isLate ? $"-*1.5 {note}/2? - {note}/2? -/2" : $"- {note}/2? - {note}/2? -"));
}
