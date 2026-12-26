namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Kickoo: nobody is in a hurry, not even the bass, which always comes in half a beat later than expected. A steel pan has the
/// tune, a small guitar with four strings has the sun, and from the second half on somebody whistles along from a hammock.
/// </summary>
public static class Kickoo {
  private const string F = "A4 C4 F4 A4", BB = "F4 D4 F4 Bb4", C7 = "G4 C4 E4 Bb4", DM7 = "F4 C4 F4 A4", GM7 = "G4 D4 F4 Bb4", G7 = "G4 D4 F4 B4";
  private const string HIGH_TIDE = "C5*1.5! A4/2 - F4/2 G4/2 | A4/2 C5*1.5 -*2 | D5*1.5! Bb4/2 - G4/2 A4/2 | Bb4/2 D5/2 C5*2 -";
  private const string LOW_STAKES = "C5*1.5! A4/2 - F4/2 G4/2 | A4/2 C5/2 F5*1.5 E5/2 D5 | D5/2 C5/2 Bb4/2 A4/2 G4 E4/2 G4/2 | F4*2 -*2";
  private const string LOW_TIDE = "F5*1.5! D5/2 Bb4*2 | C5*1.5 A4/2 F4*2 | E4/2 G4/2 Bb4/2 D5/2 C5*1.5 Bb4/2 | A4*2.5 -*1.5";
  private const string TURN = "F5*1.5! D5/2 (C5)Bb4*2 | C5*1.5 F5/2 A5*2 | G5/2 F5/2 D5/2 B4/2 G4 A4/2 B4/2 | C5*3 -";
  // The second time around it has seen something on the horizon, and has to tell.
  private const string TIDE_TURNS = "C5 D5/2 C5/2? A4/2 F4/2? F4/2 G4/2 | A4/2 C5! A4/2? G4/2 A4/2 - | D5 E5/2 D5/2? Bb4/2 G4/2? G4/2 A4/2 | Bb4/2 D5/2? C5/2 D5/2? C5*1.5 -/2";
  private const string STAKES_DONT = "C5 D5/2 C5/2? A4/2 F4/2? F4/2 G4/2 | A4/2 C5/2 F5! G5/2 F5/2? E5/2 D5/2 | D5/2 C5/2? Bb4/2 A4/2? G4/2 A4/2 G4/2? E4/2 | F4*2 -*2";
  private const string SWING = "1 . 234 432?^ . 432^ 234? 432?^";
  private const string A_STRUM = $"{F} | {F} | {BB} | {C7} | {F} | {DM7}", B_STRUM = $"{BB} | {F} | {C7} | {F} | {BB} | {F} | {G7} | {C7}";

  public static Tune Write(Band band) {
    var tune = new Tune("High Tide, Low Stakes", 114, 4, 42) { Seed = 105, Echo = 1.6, Loops = false, Tail = 2, Fermata = 0.6, Lilt = 0.09, Sway = 0.016, Even = 0.35, Human = 1.35 }
      .Harmonize("""
        F | F | F | C7 |
        F | F | Bb | C7 | F | Dm7 | Gm7 C7 | F |
        Bb | F | C7 | F | Bb | F | G7 | C7 |
        F | F | Bb | C7 | F | Dm7 | Gm7 C7 | F |
        Dm7 | Gm7 | C7 | F | Bb | Gm7 | C7 | C7 |
        F | F | Bb | C7 |
        F Bb | F6
        """)
      .Breathe(0.04, 5, 13, 21).Breathe(0.08, 37).Settle(39, 0.5);

    tune.Add(new Part("steel pan", band.SteelPan(), 4, new Seat(0.35, 1.3), -21.5, 0.3) { Role = Role.Melody, Freedom = 1.2, Pulse = 0.06, Grace = 0.06 })
      .Play(5, HIGH_TIDE).Play(9, LOW_STAKES).Play(13, LOW_TIDE).Play(17, TURN).Play(21, TIDE_TURNS).Play(25, STAKES_DONT)
      .Play(32, "-*2.5 C5/2? F5/2? A5/2?", 0.75).Play(36, "-*2 -/2 G4/2 A4/2 Bb4/2")
      .Play(37, HIGH_TIDE).Play(41, "C5/2 A4/2 F4/2 G4/2 Bb4/2 A4/2 G4/2 E4/2 | F4*1.5 -*2.5", 0.9)
      .Swell((5, 0.6), (10, 0.74), (12, 0.6), (13, 0.68), (18, 0.84), (20, 0.62), (21, 0.68), (26, 0.8), (28, 0.6), (35, 0.6), (37, 0.78), (40, 0.62), (42, 0.5));
    // The second pan player only wakes up when the tune comes back.
    tune.Add(new Part("second pan", band.SteelPan(), 4, new Seat(0.9, 1.4), -27, 0.26) { Role = Role.Melody, Pulse = 0.06 })
      .Play(21, "A4*2 -/2 F4/2? C4/2 E4/2 | F4*2 -*2 | Bb4*2 -/2 G4/2? E4/2 F4/2 | G4*2.5 -*1.5").Play(25, "A4*2 -/2 F4/2? C4/2 E4/2 | F4/2 A4/2 D5*2 A4 | Bb4*2 E4 C4/2 E4/2 | C4*2 -*2")
      .Play(37, "A4*1.5 F4/2 - C4/2 E4/2 | F4/2 A4*1.5 -*2 | Bb4*1.5 G4/2 - E4/2 F4/2 | G4/2 Bb4/2 G4*2 -").Play(41, "A4/2 F4/2 C4/2 E4/2 G4/2 F4/2 E4/2 C4/2 | A3*1.5 -*2.5")
      .Swell((21, 0.6), (28, 0.6), (37, 0.7), (42, 0.5));

    tune.Add(new Part("small guitar", band.Ukulele(3600), 4, new Seat(-0.7, 1.2), -25.5, 0.24) { Roll = 1.3, Pulse = 0.22, Under = 0.94 })
      .Pick(1, 2, $"1 . 234 . . 432?^ 234? . | {SWING} | {SWING} | {SWING}", $"{F} | {F} | {F} | {C7}")
      .Pick(5, 2, SWING, A_STRUM).Pick(11, 2, "1 . 234 432?^", $"{GM7} | {C7}").Pick(12, 2, "1 . 234 432?^ . 432^ 234? .", F)
      .Pick(13, 2, SWING, B_STRUM)
      .Pick(21, 2, SWING, A_STRUM).Pick(27, 2, "1 . 234 432?^", $"{GM7} | {C7}").Pick(28, 2, "1 . 234 432?^ . 432^ 234? .", F)
      .Pick(29, 2, "1 2 3 4 2 3 4 3 | 1 2 3 4 3 2 4 .", $"{DM7} | {GM7} | {C7} | {F} | {BB} | {GM7}").Pick(35, 2, "1 2 3 4 2 3 4 3 | 1 . 234 432?^ . 432^ 234? .", $"{C7} | {C7}")
      .Pick(37, 2, SWING, $"{F} | {F} | {BB} | {C7}").Pick(41, 2, "1 . 234 432?^", $"{F} | {BB}").Play(42, "[D4 F4 A4 C5]*1.5 [C4 F4 A4 F5]*2.5?^")
      .Swell((1, 0.66), (5, 0.54), (13, 0.6), (20, 0.62), (21, 0.58), (29, 0.6), (37, 0.66), (42, 0.55));
    tune.Add(new Part("marimba", band.Marimba(), 4, new Seat(-0.2, 1.4), -27, 0.24) { Pulse = 0.13, Freedom = 0.9 })
      .Pick(13, 2, ". 23 . 23? . 23 1? 23?", "Bb3 D4 F4 | A3 C4 F4 | G3 Bb3 E4 | A3 C4 F4 | Bb3 D4 F4 | A3 C4 F4 | B3 D4 F4 | Bb3 C4 E4")
      .Pick(21, 2, ". 23 . 23? . 23 1? 23?", "A3 C4 F4 | A3 C4 F4 | Bb3 D4 F4 | Bb3 C4 E4 | A3 C4 F4 | A3 C4 D4").Pick(27, 2, ". 23 . 23?", "Bb3 D4 F4 | Bb3 C4 E4").Pick(28, 2, ". 23 . 23? . . . .", "A3 C4 F4")
      .Pick(37, 2, ". 23 . 23? . 23 1? 23?", "A3 C4 F4 | A3 C4 F4 | Bb3 D4 F4 | Bb3 C4 E4").Play(41, "- [A3 C4 F4] - [Bb3 D4 F4] | [A3 C4 D4]*1.5 -*2.5", 0.8)
      .Swell((13, 0.55), (28, 0.6), (37, 0.66), (42, 0.5));
    // In the middle everybody else goes for a swim, and the marimba sits on the beach with a friend.
    tune.Add(new Part("marimba solo", band.Marimba(), 4, new Seat(-0.2, 1.3), -21.5, 0.26) { Role = Role.Melody, Pulse = 0.08, Freedom = 1.25, Grace = 0.06, Under = 0.72 })
      .Play(29, "[F4 A4] [A4 C5]/2 [A4 D5]/2 [D5 G5]*2 | [D5 F5]*2 [Bb4 D5]*2? | [E4 G4] [G4 Bb4]/2 [G4 C5]/2 [C5 E5]*2 | [A4 C5]*2 [F4 A4]*2?")
      .Play(33, "[Bb3 D4]*1.5 [D4 F4]/2 [F4 Bb4]*2 | A4/2? Bb4/2 D5/2 F5/2 [G4 D5]*2 | C5/2 Bb4/2? G4/2 E4/2? C5/2 D5/2? E5/2 G5/2 | [E4 Bb4 E5]*1.5 -*2.5")
      .Swell((29, 0.58), (32, 0.6), (34, 0.74), (36, 0.72), (37, 0.6));

    tune.Add(new Part("whistle", band.Whistle(), 4, new Seat(1.0, 2.4), -29.5, 0.5) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.03, Grace = 0.06 })
      .Play(21, "-*2 -/2 A5/2? G5/2? E5/2? | F5*3 - | -*2 -/2 F5/2? G5/2? A5/2? | G5*3 -").Play(25, "-*2 -/2 A5/2? G5/2? E5/2? | F5*2 A5 F5 | -*2 E5 G5 | E5>F5*2.5 -*1.5")
      .Play(37, "C5*1.5 A5/2 - F5/2 G5/2 | A5/2 G5>A5*2 -*1.5 | D5*1.5 Bb5/2 - G5/2 A5/2 | Bb5/2 A5/2 G5*2 - | -*4 | -/2 E5>F5*2 -*1.5", 0.95)
      .Swell((21, 0.5), (26, 0.66), (28, 0.5), (37, 0.62), (40, 0.6), (42, 0.5));

    const string lazy = "*1.5 -/2";
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(0.05, 1.7), -21, 0.08) { Role = Role.Bass, Pulse = 0.19 })
      .Play(3, $"F2{lazy} -/2 C2/2 F2 | C2{lazy} -/2 G2/2 C2")
      .Play(5, $"F2{lazy} -/2 C2/2 A1 | F2{lazy} -/2 C2/2 F2 | Bb1{lazy} -/2 F2/2 Bb1 | C2{lazy} -/2 G2/2 C2 | F2{lazy} -/2 C2/2 A1 | D2{lazy} -/2 A1/2 D2 | G2*1.5 D2/2 C2 E2 | F2 C2/2 F2*1.5 -")
      .Play(13, $"Bb1{lazy} -/2 F2/2 Bb1 | F2{lazy} -/2 C2/2 A1 | C2{lazy} -/2 G2/2 C2 | F2{lazy} -/2 A1/2 F2 | Bb1{lazy} -/2 F2/2 Bb1 | A1{lazy} -/2 E2/2 A1 | G2{lazy} -/2 D2/2 B1 | C2{lazy} -/2 G2/2 E2")
      .Play(21, $"F2{lazy} -/2 C2/2 A1 | F2{lazy} -/2 C2/2 F2 | Bb1{lazy} -/2 F2/2 Bb1 | C2{lazy} -/2 G2/2 C2 | F2{lazy} -/2 C2/2 A1 | D2{lazy} -/2 A1/2 D2 | G2*1.5 D2/2 C2 E2 | F2 C2/2 F2*1.5 -")
      .Play(29, $"D2{lazy} -/2 A1/2? D2? | G2{lazy} -/2 D2/2? G2? | C2{lazy} -/2 G2/2? C2? | F2{lazy} -/2 C2/2? F2? | Bb1{lazy} -/2 F2/2? Bb1? | G2{lazy} -/2 D2/2? G2? | C2*1.5 G2/2? C2 G2 | C2*2 -*2", 0.9)
      .Play(37, $"F2{lazy} -/2 C2/2 A1 | F2{lazy} -/2 C2/2 F2 | Bb1{lazy} -/2 F2/2 Bb1 | C2{lazy} -/2 G2/2 C2 | F2*1.5 A1/2 Bb1 C2 | F2*1.5 -*2.5")
      .Swell((3, 0.6), (13, 0.66), (21, 0.64), (29, 0.5), (36, 0.66), (37, 0.72), (42, 0.55));

    tune.Add(new Part("shaker", band.Shaker(), 4, new Seat(1.3, 1.6), -39, 0.2) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(2, 33, 4, "s.x.S.xss.x.S.xs", ('S', 82, 0.85), ('x', 82, 0.6), ('s', 82, 0.36)).Tap(35, 7, 4, "s.x.S.xss.x.S.xs", ('S', 82, 0.85), ('x', 82, 0.6), ('s', 82, 0.36))
      .Swell((2, 0.45), (5, 0.55), (13, 0.7), (21, 0.68), (28, 0.45), (29, 0.36), (35, 0.5), (37, 0.72), (41, 0.55));
    tune.Add(new Part("hands", band.Hands(), 4, new Seat(-1.2, 1.7), -33, 0.24) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(3, 25, 2, "..b...aa|..b..caa", ('a', 64, 0.6), ('b', 62, 0.42), ('c', 63, 0.42)).Play(28, "- D4? -*2").Tap(29, 7, 2, "..b...a.", ('a', 64, 0.42), ('b', 62, 0.3)).Play(36, "-*2 E4/2? E4/2? Eb4/2 Eb4/2").Tap(37, 4, 2, "..b...aa|..b..caa", ('a', 64, 0.66), ('b', 62, 0.46), ('c', 63, 0.46))
      .Swell((3, 0.5), (13, 0.66), (28, 0.5), (36, 0.6), (37, 0.75), (41, 0.6));
    tune.Add(new Part("sticks", band.Hands(), 4, new Seat(0.7, 1.9), -40, 0.3) { Role = Role.Beat, Pulse = 0 })
      .Tap(13, 15, 2, "..x.x...|x..x..x.", ('x', 75, 0.5)).Tap(37, 4, 2, "..x.x...|x..x..x.", ('x', 75, 0.5)).Swell((13, 0.5), (18, 0.7), (28, 0.5), (37, 0.7));
    return tune;
  }
}
