namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// The third of the calm pieces, and the dreamy one: a marimba that turns in circles of five beats over long chords. The
/// mode is lydian, major with its fourth note raised, which never quite touches the ground; halfway through the water
/// changes color, a minor third higher.
/// </summary>
public static class Lagoon {
  private const string F = "F3 C4 E4 G4 B4", G_F = "F3 D4 G4 A4 B4", AM7 = "A3 E4 G4 A4 C5", G = "G3 D4 G4 A4 B4", DM7 = "D3 A3 F4 A4 C5", EM7 = "E3 B3 D4 G4 B4";
  private const string AB = "Ab3 Eb4 G4 Bb4 C5", BB_AB = "Ab3 F4 Bb4 C5 D5", CM7 = "G3 Eb4 G4 Bb4 C5", FM7 = "F3 C4 Eb4 Ab4 C5", GSUS = "G3 C4 D4 G4 A4";

  public static Tune Write(Band band) {
    var tune = new Tune("The Painted Sea", 92, 5, 32) { Seed = 41, Echo = 2.2, Loops = false, Tail = 5, Fermata = 2 }
      .Harmonize("""
        Fmaj7 | G/F | Fmaj7 | G/F |
        Fmaj7 | G/F | Am7 | G | Fmaj7 | Em7 | Dm7 | G/F |
        Abmaj7 | Bb/Ab | Cm7 | Bb/Ab | Abmaj7 | Bb/Ab | Fm7 | Gsus4 |
        Fmaj7 | G/F | Am7 | G | Fmaj7 | Em7 | Dm7 | G |
        Fmaj7 | G/F | Fmaj7 | Fmaj7#11
        """)
      .Breathe(0.06, 5, 13, 21).Settle(28, 0.45);

    const string circle = "1! 3 4 2! 4 5 1! 4? 2! 3 | 1! 4 3 2! 5 4? 1! 3 2! 5";
    tune.Add(new Part("marimba", band.Marimba(), 5, new Seat(-0.7, 1.3), -25.5, 0.26) { Pulse = 0.05 })
      .Pick(1, 2, "1! . 4 2! . 5 1! . 2! 3?", $"{F} | {G_F}").Pick(3, 2, circle, $"{F} | {G_F}")
      .Pick(5, 2, circle, $"{F} | {G_F} | {AM7} | {G} | {F} | {EM7} | {DM7} | {G_F}")
      .Pick(13, 2, "1! . 4 2! . 5 1! 4? 2! . | 1! . 3 2! 5? . 1! . 2! 4?", $"{AB} | {BB_AB} | {CM7} | {BB_AB} | {AB} | {BB_AB} | {FM7} | {GSUS}")
      .Pick(21, 2, circle, $"{F} | {G_F} | {AM7} | {G} | {F} | {EM7} | {DM7} | {G}")
      .Pick(29, 2, "1! . 4 2! . 5 1! . 2! 3? | 1! . 4 2! . 5 1! . . .", $"{F} | {G_F} | {F}").Play(32, "[F3 C4]*5", 0.8)
      .Swell((1, 0.5), (4, 0.58), (5, 0.54), (12, 0.6), (13, 0.48), (18, 0.56), (21, 0.58), (28, 0.62), (29, 0.52), (33, 0.4));

    tune.Add(new Part("kalimba", band.Kalimba(0.5, Menu.Tines("A4 B4 C5 D5 E5 G5 A5 B5 C6")), 5, new Seat(0.65, 1.2), -23.5, 0.32) { Role = Role.Melody })
      .Play(5, "A4*1.5 C5*1.5 D5 G5 | E5*3 D5/2 B4*1.5 | -/2 C5/2 E5 G5*1.5 B5*1.5 | A5*1.5 G5/2 D5*2 -")
      .Play(9, "- E5 A5*1.5 G5*1.5 | G5*1.5 E5/2 B4*2 - | A4*1.5 C5*1.5 F5 E5 | D5*3 -*2")
      .Play(14, "-*3 F5/2? Bb5/2? D6/2? C6/2?", 0.7).Play(16, "-*3 D5/2? F5/2? Bb5", 0.7).Play(18, "-*3 Bb5/2? C6/2? F5", 0.7).Play(20, "-*3 G5/2? D5/2? C5/2? A4/2?", 0.75)
      .Play(21, "A4*1.5 C5*1.5 D5 G5 | B5*3 A5/2 G5*1.5 | -/2 C5/2 E5 G5*1.5 C6*1.5 | B5*1.5 A5/2 G5*2 D5")
      .Play(25, "E5*2 -*3", 0.85).Play(27, "- A5/2 C6/2 A5*1.5 F5*1.5 | G5*3 -*2", 0.9)
      .Play(29, "A4*1.5 C5*1.5 D5 G5 | -*3 D5/2? G5/2? B5 | -*3 C5/2? E5/2? G5?", 0.75)
      .Swell((5, 0.6), (8, 0.7), (12, 0.55), (14, 0.5), (21, 0.68), (24, 0.8), (28, 0.6), (33, 0.42));

    tune.Add(new Part("flute", band.Flute(), 5, new Seat(0.15, 2.0), -23.5, 0.46) { Role = Role.Melody })
      .Play(13, "C5*3 Eb5*2 | D5*4 -/2 F5/2 | G5*3 Eb5*2 | D5*4 -")
      .Play(17, "C5*3 G5*2 | F5*1.5 D5*1.5 Bb4*2 | C5*1.5 Eb5*1.5 F5*2 | G5*4 -")
      .Play(25, "-*2 E5*1.5 A5*1.5 | B5*3 G5*1.5 -/2 | F5*3 D5*2 | D5*4 -", 0.85)
      .Swell((13, 0.52), (15, 0.68), (16, 0.55), (19, 0.72), (20, 0.6), (25, 0.55), (26, 0.68), (28, 0.45));

    // Only at the ends of the phrases, like light on the water.
    tune.Add(new Part("harp", band.Harp(), 5, new Seat(1.25, 1.7), -28, 0.4))
      .Play(8, "-*3 D4/2? G4/2? B4?").Play(12, "-*2 D4/2 G4/2 A4/2 B4/2 D5").Play(20, "-*2 D4/2 G4/2 C5/2 D5/2 G5").Play(28, "-*2 D4/2 G4/2 B4/2 D5/2 G5")
      .Play(32, "F2/4 C3/4 A3/4 C4/4 E4/4 G4/4 B4/4 E5/4 G5*3", 0.85)
      .Swell((8, 0.5), (20, 0.6), (28, 0.62), (33, 0.45));

    tune.Add(new Part("bass", band.Bass(), 5, new Seat(-0.1, 1.8), -25, 0.08) { Role = Role.Bass })
      .Play(3, "F1*5 | F1*3 G1*2")
      .Play(5, "F1*3 C2*2 | F1*3 G1*2 | A1*3 E2*2 | G1*3 D2*2 | F1*3 C2*2 | E1*3 B1*2 | D2*3 A1*2 | F1*5")
      .Play(13, "Ab1*5 | Ab1*3 Bb1*2 | C2*5 | Ab1*3 F1*2 | Ab1*5 | Ab1*3 Bb1*2 | F1*3 C2*2 | G1*5")
      .Play(21, "F1*3 C2*2 | F1*3 G1*2 | A1*3 E2*2 | G1*3 D2*2 | F1*3 C2*2 | E1*3 B1*2 | D2*3 A1*2 | G1*5")
      .Play(29, "F1*5 | F1*3 G1*2 | F1*5 | F1*5")
      .Swell((3, 0.45), (5, 0.55), (13, 0.5), (19, 0.62), (21, 0.62), (29, 0.5), (33, 0.42));

    tune.Add(new Part("strings", band.Strings(1500), 5, new Seat(1.7, 2.6), -29.5, 0.5) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[A3 C4 E4]*5 | [G3 B3 D4]*5 | [A3 C4 E4]*5 | [G3 B3 D4]*5", 0.9)
      .Play(5, "[A3 C4 E4]*5 | [G3 B3 D4]*5 | [G3 C4 E4]*5 | [G3 B3 D4]*5 | [A3 C4 E4]*5 | [G3 B3 D4]*5 | [A3 C4 F4]*5 | [G3 B3 D4]*5", 0.75)
      .Play(13, "[C4 Eb4 G4]*5 | [Bb3 D4 F4]*5 | [Bb3 Eb4 G4]*5 | [Bb3 D4 F4]*5 | [C4 Eb4 G4]*5 | [Bb3 D4 F4]*5 | [C4 Eb4 Ab4]*5 | [C4 D4 G4]*5")
      .Play(21, "[A3 C4 E4]*5 | [G3 B3 D4]*5 | [G3 C4 E4]*5 | [G3 B3 D4]*5 | [A3 C4 E4]*5 | [G3 B3 D4]*5 | [A3 C4 F4]*5 | [G3 B3 D4]*5", 0.9)
      .Play(29, "[A3 C4 E4]*5 | [G3 B3 D4]*5 | [A3 C4 E4]*5 | [A3 C4 E4 G4]*5", 0.85)
      .Swell((1, 0.55), (5, 0.5), (13, 0.6), (19, 0.76), (21, 0.62), (24, 0.72), (29, 0.55), (33, 0.45));

    tune.Add(new Part("blocks", band.Blocks(), 5, new Seat(1.1, 1.9), -41, 0.36) { Role = Role.Beat })
      .Tap(5, 8, 2, "a..b..a.c.|a..b..a...", ('a', 59, 0.5), ('b', 61, 0.38), ('c', 62, 0.34)).Tap(21, 8, 2, "a..b..a.c.|a..b..a...", ('a', 59, 0.5), ('b', 61, 0.38), ('c', 62, 0.34))
      .Swell((5, 0.45), (9, 0.7), (12, 0.5), (21, 0.6), (25, 0.75), (28, 0.45));
    tune.Add(new Part("shaker", band.Shaker(), 5, new Seat(-1.3, 1.9), -42.5, 0.36) { Role = Role.Beat })
      .Tap(13, 7, 2, "..x..xs.x.", ('x', 82, 0.7), ('s', 82, 0.45)).Tap(21, 8, 2, "..xs.xs.xs", ('x', 82, 0.7), ('s', 82, 0.45))
      .Swell((13, 0.45), (19, 0.7), (21, 0.65), (25, 0.8), (28, 0.45));
    return tune;
  }
}
