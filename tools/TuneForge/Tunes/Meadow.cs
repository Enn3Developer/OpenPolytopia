namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// The first of the calm pieces: a marimba keeps the wheel turning, a thumb piano sings five notes over it, and a harp
/// answers whenever it stops to think.
/// </summary>
public static class Meadow {
  private const string F = "F3 C4 F4 G4", DM7 = "D3 A3 C4 F4", BBMAJ7 = "F3 Bb3 D4 A4", F_A = "A3 C4 F4 G4", GM7 = "G3 Bb3 D4 F4";
  private const string BB = "F3 Bb3 D4 F4", C7SUS = "G3 Bb3 C4 F4", AM7 = "G3 A3 C4 E4", C = "G3 C4 E4 G4";

  public static Tune Write(Band band) {
    var tune = new Tune("One More Turn", 92, 4, 37) { Seed = 23, Echo = 1.7, Loops = false, Tail = 4.8, Fermata = 1.8 }
      .Harmonize("""
        F | F |
        F | Dm7 | Bbmaj7 | F/A | Gm7 | Dm7 | Bb | C7sus4 |
        F | Dm7 | Bbmaj7 | Am7 | Gm7 | F/A | Bb C7sus4 | F |
        Dm7 | Bbmaj7 | F | C | Dm7 | Bbmaj7 | Gm7 | C7sus4 |
        F | Dm7 | Bbmaj7 | F/A | Gm7 | Dm7 | Bb C7sus4 | F |
        Bbmaj7 | C7sus4 | F
        """)
      .Breathe(0.07, 11, 19, 27).Settle(33, 0.55);

    const string wheel = "1 3 2 4 1 3 2 3? | 1 2 3 4 2 3 4? 2 | 1 3 2 4 . 3 2 4? | 1 2 4 3 2 4 3? .";
    const string slow = "1 . 3 . 2 . 4 3? | 1 . 2 3 . 4 . 3?";
    tune.Add(new Part("marimba", band.Marimba(), 4, new Seat(-0.8, 1.2), -24.5, 0.22) { Pulse = 0.16 })
      .Pick(1, 2, "1 . 2 . 3 . 2 . | 1 3 2 4 . 3 2 .", $"{F} | {F}")
      .Pick(3, 2, wheel, $"{F} | {DM7} | {BBMAJ7} | {F_A} | {GM7} | {DM7} | {BB} | {C7SUS}")
      .Pick(11, 2, wheel, $"{F} | {DM7} | {BBMAJ7} | {AM7} | {GM7} | {F_A}").Pick(17, 2, "1 3 2 4", $"{BB} | {C7SUS}").Pick(18, 2, "1 3 2 4 . 3 . 2", F)
      .Pick(19, 2, slow, $"{DM7} | {BBMAJ7} | {F} | {C} | {DM7} | {BBMAJ7} | {GM7} | {C7SUS}")
      .Pick(27, 2, wheel, $"{F} | {DM7} | {BBMAJ7} | {F_A} | {GM7} | {DM7}").Pick(33, 2, "1 3 2 4", $"{BB} | {C7SUS}").Pick(34, 2, "1 3 2 4 . 3 . 2", F)
      .Pick(35, 2, "1 . 3 . 2 . 4 . | 1 . 3 . 2 . 3? .", $"{BBMAJ7} | {C7SUS}").Play(37, "[F3 C4]*4", 0.9)
      .Swell((1, 0.5), (3, 0.56), (11, 0.62), (17, 0.68), (19, 0.48), (26, 0.55), (27, 0.62), (33, 0.62), (35, 0.5), (38, 0.42));

    tune.Add(new Part("kalimba", band.Kalimba(0.6, Menu.Tines("F4 G4 A4 C5 D5 F5 G5 A5")), 4, new Seat(0.55, 1.0), -22.5, 0.27) { Role = Role.Melody })
      .Play(3, "-/2 C5/2 F5 D5*1.5 C5/2 | A4*2 -*2 | -/2 C5/2 F5/2 A5/2 G5*1.5 F5/2 | D5/2 C5*1.5 -*2")
      .Play(7, "-/2 D5/2 G5 F5*1.5 D5/2 | C5*1.5 A4/2 F4*2 | G4/2 A4/2 C5 D5*1.5 C5/2 | G4*3 -")
      .Play(11, "-/2 C5/2 F5/2 G5/2 A5*1.5 G5/2 | F5*2 -*2 | -/2 F5/2 G5/2 F5/2 D5*1.5 C5/2 | C5/2 A4*1.5 -*2")
      .Play(15, "-/2 G4/2 Bb4/2 D5/2 F5*1.5 G5/2 | A5*1.5 G5/2 F5 C5 | D5 F5/2 D5/2 C5 G4 | A4*1.5 G4/2 F4 -")
      .Play(20, "-*2 -/2 F5/2? A5/2? G5/2?", 0.7).Play(22, "-*2 -/2 E5/2? G5/2? C5/2?", 0.7)
      .Play(24, "-*2 -/2 C5/2? D5/2? F5/2?", 0.7).Play(26, "-*2 -/2 G4/2? C5/2? F5/2?", 0.75)
      .Play(27, "A4 C5/2 D5/2 G5*2 | F5*1.5 D5/2 C5*2 | -/2 C5/2 F5 G5*1.5 F5/2 | D5/2 C5*1.5 -*2")
      .Play(31, "G4 Bb4/2 C5/2 F5*2 | D5*1.5 C5/2 A4*2 | -/2 D5/2 F5 D5/2 C5/2 G4 | A4*1.5 G4/2 F4 -")
      .Play(35, "A4 C5/2 D5/2 G5*2 | F5*2 D5 -| [A4 F5]*4", 0.85)
      .Swell((3, 0.6), (9, 0.7), (11, 0.66), (16, 0.8), (18, 0.6), (20, 0.5), (27, 0.68), (31, 0.72), (34, 0.58), (38, 0.5));

    tune.Add(new Part("harp", band.Harp(), 4, new Seat(1.2, 1.6), -26, 0.3))
      .Play(2, "-*3 C5/2? F5/2?", 0.8).Play(4, "-*2 A3/2 C4/2 F4/2 A4/2", 0.9).Play(6, "-*2 F4/2 C4/2 A3/2 F3/2", 0.9).Play(10, "-*2 -/2 G3/2 Bb3/2 C4/2", 0.85)
      .Play(12, "-*2 A3/2 D4/2 F4/2 C5/2").Play(14, "-*2 E4/2 C4/2 A3/2 G3/2").Play(18, "-*2 C4/2 F4/2 A4/2 C5/2", 0.9)
      .Play(19, "[D3 A3 F4]*2 [C4 A4]*2 | [Bb2 F3 D4]*2 [Bb3 F4]*2 | [F3 C4 A4]*2 [C4 F4]*2 | [G2 E3 C4]*2 [G3 E4]*2", 0.8)
      .Play(23, "[D3 A3 F4]*2 [C4 A4]*2 | [Bb2 F3 D4]*2 [Bb3 F4]*2 | [G2 D3 Bb3]*2 [D4 F4]*2 | [G2 C4 F4]*2 [Bb3 F4]*2", 0.85)
      .Play(28, "-*2 -/2 A3/2 C4/2 F4/2").Play(30, "-*2 F4/2 C4/2 A3/2 F3/2").Play(34, "-*2 C4/2 F4/2 A4/2 C5/2", 0.85)
      .Play(36, "-*2 G3/2? Bb3/2? C4/2? F4/2?", 0.8).Play(37, "F2/4 C3/4 F3/4 A3/4 C4/4 F4/4 A4/4 C5/4 F5*2", 0.75)
      .Swell((2, 0.5), (12, 0.65), (19, 0.55), (24, 0.68), (28, 0.6), (38, 0.5));

    tune.Add(new Part("flute", band.Flute(), 4, new Seat(0.2, 2.0), -24.5, 0.46) { Role = Role.Melody })
      .Play(12, "-*2 -/2 F5/2 E5/2 C5/2", 0.7).Play(18, "-*3 C5/2? D5/2?", 0.7)
      .Play(19, "A4*3 C5 | D5*3 -/2 C5/2 | C5*3 A4 | G4*3 -")
      .Play(23, "A4*2 D5*2 | F5*3 D5 | D5*1.5 C5/2 Bb4*2 | C5*3 -")
      .Play(29, "D5*3 F5 | C5*3 -", 0.75).Play(33, "Bb4*2 C5*2 | A4*2.5 -/2 C5/2? D5/2? | D5*3 F5 | C5*2 Bb4*2 | A4*3.5 -/2", 0.72)
      .Swell((12, 0.5), (19, 0.54), (24, 0.76), (26, 0.56), (29, 0.5), (35, 0.5), (38, 0.4));

    tune.Add(new Part("bass", band.Bass(), 4, new Seat(-0.15, 1.8), -24, 0.08) { Role = Role.Bass })
      .Play(2, "F1*4").Play(3, "F1*3 C2 | D2*3 C2 | Bb1*3 F1 | A1*3 C2 | G1*3 Bb1 | D2*2 C2 A1 | Bb1*3 Bb1 | C2*3 -")
      .Play(11, "F1*1.5 C2*1.5 F2 | D2*1.5 A1*1.5 D2 | Bb1*1.5 F1*1.5 Bb1 | A1*1.5 E2*1.5 A1")
      .Play(15, "G1*1.5 D2*1.5 G1 | A1*1.5 C2*1.5 A1 | Bb1*2 C2*2 | F1*3 -")
      .Play(19, "D2*4 | Bb1*3 F1 | F1*4 | C2*3 E1 | D2*4 | Bb1*3 F1 | G1*3 D2 | C2*3 -")
      .Play(27, "F1*1.5 C2*1.5 F2 | D2*1.5 A1*1.5 D2 | Bb1*1.5 F1*1.5 Bb1 | A1*1.5 C2*1.5 A1")
      .Play(31, "G1*1.5 D2*1.5 G1 | D2*3 C2 | Bb1*2 C2*2 | F1*3 - | Bb1*4 | C2*3 C2 | F1*4")
      .Swell((2, 0.5), (11, 0.62), (19, 0.52), (27, 0.64), (34, 0.55), (38, 0.5));

    tune.Add(new Part("strings", band.Strings(), 4, new Seat(1.6, 2.6), -31.5, 0.4) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[A3 C4]*4 | [A3 C4]*4", 0.8).Play(7, "[Bb3 D4]*4 | [A3 C4]*4 | [Bb3 D4]*4 | [Bb3 C4]*4", 0.75)
      .Play(15, "[Bb3 D4]*4 | [A3 C4]*4 | [Bb3 D4]*2 [Bb3 C4]*2 | [A3 C4]*4", 0.8)
      .Play(19, "[A3 C4 F4]*4 | [Bb3 D4 F4]*4 | [A3 C4 F4]*4 | [G3 C4 E4]*4 | [A3 C4 F4]*4 | [Bb3 D4 F4]*4 | [G3 Bb3 D4]*4 | [G3 Bb3 F4]*4")
      .Play(27, "[A3 C4]*4 | [A3 C4]*4 | [Bb3 D4]*4 | [A3 C4]*4 | [Bb3 D4]*4 | [A3 C4]*4 | [Bb3 D4]*2 [Bb3 C4]*2 | [A3 C4]*4 | [Bb3 D4]*4 | [Bb3 C4]*4 | [A3 C4 F4]*4", 0.85)
      .Swell((1, 0.45), (7, 0.5), (19, 0.52), (24, 0.74), (27, 0.6), (35, 0.55), (38, 0.45));

    tune.Add(new Part("hands", band.Hands(), 4, new Seat(0.95, 1.7), -31.5, 0.26) { Role = Role.Beat })
      .Tap(11, 7, 2, "a..b..b.|a..b.cb.", ('a', 64, 0.62), ('b', 63, 0.4), ('c', 62, 0.42)).Tap(18, 1, 2, "a.......", ('a', 64, 0.5))
      .Tap(27, 6, 2, "a..b..b.|a..b.cb.", ('a', 64, 0.62), ('b', 63, 0.4), ('c', 62, 0.42)).Tap(33, 1, 2, "a...b...", ('a', 64, 0.55), ('b', 63, 0.4))
      .Swell((11, 0.6), (16, 0.8), (18, 0.6), (27, 0.7), (31, 0.8), (33, 0.55));
    tune.Add(new Part("shaker", band.Shaker(), 4, new Seat(1.4, 1.7), -40.5, 0.3) { Role = Role.Beat })
      .Tap(11, 7, 2, "s.xss.xs", ('x', 82, 0.8), ('s', 82, 0.45)).Tap(27, 7, 2, "s.xss.xs", ('x', 82, 0.8), ('s', 82, 0.45))
      .Swell((11, 0.5), (13, 0.75), (18, 0.55), (27, 0.6), (30, 0.8), (33, 0.45));
    return tune;
  }
}
