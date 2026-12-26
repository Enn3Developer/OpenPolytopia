namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Oumaji: a caravan that stops at dusk and gets out the dice. A lute with double strings walks up and down a scale with a
/// step missing in it, which is where the sand comes in; it looks at the dunes for a while, in major, together with a reed
/// pipe, and then goes back to the game.
/// </summary>
public static class Oumaji {
  private const string A = "A2 E3 A3 C#4", GM = "G2 D3 G3 Bb3", DM = "D3 A3 D4 F4", BB = "Bb2 F3 Bb3 D4", F = "F2 C3 A3 C4", C = "C3 G3 C4 E4";
  private const string SAND = "A3*1.5! Bb3/2 C#4 D4 | E4*1.25 (F4)E4*0.75? F4/2 E4/2? D4/2 C#4/2? | D4*1.5 E4/2 F4/2 E4/2 D4 | (D4)E4*1.5 D4/2 C#4*1.5 -/2";
  private const string DICE = "F4*1.5! E4/2 D4/2 E4/2 F4/2 G4/2 | (G4)A4*1.5 G4/2 F4 D4 | Bb3/2 C#4/2 D4/2 E4/2 D4/2 C#4/2 Bb3 | (Bb3 C#4)A3*2.5 -*1.5";

  // And once more, for the ones who weren't looking.
  private const string SLEIGHT = "A3 (Bb3)A3/2 Bb3/2? C#4/2 D4/2? C#4/2 D4/2 | E4*1.25 (F4)E4*0.75? F4/2 E4/2? D4/4 E4/4 D4/4? C#4/4 | D4 E4/2 F4/2? G4/2! F4/2 E4/2? D4/2 | (D4 F4)E4*1.5 D4/2? C#4*1.5 -/2";
  private const string OF_HAND = "F4 G4/2! F4/2 E4/2? D4/2 E4/2? F4/2 | (G4 Bb4)A4*1.5! Bb4/2 A4/2 G4/2? F4/2 D4/2? | Bb3/2 C#4/2? D4/2 E4/2 F4/2! E4/2? D4/2 C#4/2? | (Bb3 C#4)A3*2.5 -*1.5";

  public static Tune Write(Band band) {
    var tune = new Tune("Sand in the Dice", 100, 4, 39) { Seed = 104, Echo = 1.8, Loops = false, Tail = 2.2, Fermata = 0.8, Lilt = 0.04, Sway = 0.018, Even = 0.35, Human = 1.3 }
      .Harmonize("""
        A | A |
        A | A |
        A A A Dm | A | Gm | A | Dm | Bb | Gm | A |
        A A A Dm | A | Gm | A | Dm | Bb | Gm | A |
        F | F | Gm | C | Dm | Bb | Gm | A |
        A | A | Gm | A | Dm | Bb | Gm | A |
        Gm | A | A
        """)
      .Breathe(0.10, 3, 21).Breathe(0.05, 13, 29).Breathe(0.12, 37).Hurry((1, 0.86), (3, 0.86), (3.01, 1), (28, 1), (29, 1.05), (36, 1.06), (37, 0.95)).Settle(37, 0.3);

    tune.Add(new Part("lute", band.Oud(), 4, new Seat(-0.35, 1.05), -21, 0.26) { Role = Role.Melody, Players = 2, IsWide = true, Freedom = 1.2, Pulse = 0.14, Grace = 0.055 })
      .Play(1, "[A2 A3]*1.5! Bb3/2 (D4)C#4*1.5 -/2 | E4/2 F4/2 E4/2 D4/2 C#4/2 Bb3/2 A3", 0.95)
      .Play(5, SAND).Play(9, DICE)
      .Play(16, "-*2 -/2 A3/2? Bb3/2? C#4/2?", 0.85).Play(20, "-*2 -/2 E4/2? D4/2? C#4/2?", 0.85).Play(21, "(G4)A4*2 Bb4/2 A4/2? G4 | A4*1.5 G4/2? F4*1.5 -/2 | G4*1.5 A4/2 Bb4 D5 | (D5)C5*1.5 Bb4/2? G4*1.5 -/2", 0.95).Play(28, "-*2 E4/2? D4/2? C#4/2? Bb3/2?", 0.9)
      .Play(29, SLEIGHT).Play(33, OF_HAND)
      .Play(37, "Bb3/2 C#4/2 D4/2 E4/2 D4/2 C#4/2 Bb3 | (Bb3 C#4)A3*4 | [A2 E3 A3 C#4]*4?", 0.95)
      .Swell((1, 0.7), (3, 0.6), (5, 0.62), (9, 0.76), (12, 0.6), (16, 0.55), (28, 0.6), (29, 0.66), (33, 0.78), (37, 0.62), (39, 0.55));
    tune.Add(new Part("second lute", band.Oud(), 4, new Seat(0.75, 1.3), -25.5, 0.22) { Pulse = 0.22, Roll = 1.5 })
      .Pick(3, 2, "1 . 3 2 1 . 3 .", $"{A} | {A}")
      .Pick(5, 2, "1 . 34 2 1 . 3 4? | 1 . 34 2 1 3? 4 .", $"{A} | {A} | {GM} | {A} | {DM} | {BB} | {GM} | {A}")
      .Pick(13, 2, "1 . 34 2 1 . 3 4? | 1 . 34 2 1 3? 4 .", $"{A} | {A} | {GM} | {A} | {DM} | {BB} | {GM} | {A}")
      .Pick(21, 2, "1 3 4 3 2 3 4 3? | 1 3 4 2 4 3 2 .", $"{F} | {F} | {GM} | {C} | {DM} | {BB} | {GM} | {A}")
      .Pick(29, 2, "1 . 34 2 1 4? 3 4? | 1 . 34 2 1 3? 4 2?", $"{A} | {A} | {GM} | {A} | {DM} | {BB} | {GM} | {A}").Pick(37, 2, "1 . 34 2 1 . 3 .", GM).Play(38, "[A2 E3 A3]*4", 0.8)
      .Swell((3, 0.5), (5, 0.52), (13, 0.55), (21, 0.6), (25, 0.7), (28, 0.5), (29, 0.6), (35, 0.72), (37, 0.5));

    // The same tune from further up, and with more breath than teeth.
    tune.Add(new Part("reed pipe", band.ReedPipe(), 4, new Seat(0.55, 1.7), -22, 0.42) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.05, Grace = 0.075, Breath = 3.8 })
      .Play(12, "-*3.5 G4/2?", 0.8).Play(13, "G4>A4*1.5 Bb4/2 C#5 D5 | (D5)E5*2 F5/2 E5/2 D5/2 C#5/2 | D5*1.5 E5/2 F5/2 E5/2 D5 | (F5)E5*1.5 D5/2 C#5*1.5 -/2")
      .Play(17, "F5*1.5 E5/2 D5/2 E5/2 F5/2 G5/2 | (F5)G5*1.5 F5/2 E5 D5 | Bb4/2 C#5/2 D5/2 E5/2 D5/2 C#5/2 Bb4 | (Bb4)A4*2.5 -*1.5", 0.95)
      .Play(22, "-*2.5 C5/2? D5/2? F5/2?", 0.8).Play(24, "-*2.5 G4/2? Bb4/2? C5/2?", 0.8)
      .Play(25, "A4 C5/2 D5/2 G5*2 | F5*2 D5*1.5 -/2 | (Bb4)A4*1.5 G4/2 F4/2 E4/2 D4 | (D4)E4*3 -")
      .Play(30, "-*2 -/2 A4/2? G4/2? F4/2?", 0.7).Play(32, "-*2 E4*1.5? -/2", 0.7).Play(33, "D5*2 A4*2 | F5*2 D5*2 | D5*2 G4*2 | A4*3 -", 0.72)
      .Swell((13, 0.58), (17, 0.74), (20, 0.55), (21, 0.55), (23.5, 0.72), (25, 0.6), (26.6, 0.78), (28.5, 0.45), (30, 0.5), (34, 0.62), (36.5, 0.4));

    tune.Add(new Part("bass", band.Bass(), 4, new Seat(0.05, 1.8), -22.5, 0.08) { Role = Role.Bass, Pulse = 0.22 })
      .Play(3, "A1*1.5 A1/2? E2*2 | A1*1.5 A1/2? E2*1.5 G2/2?")
      .Play(5, "A1*1.5 A1/2? E2*2 | A1*1.5 A1/2? E2*1.5 A1/2? | G2*1.5 G2/2? D2*2 | A1*1.5 A1/2? E2*2 | D2*1.5 D2/2? A1*2 | Bb1*1.5 Bb1/2? F2*2 | G2*1.5 G2/2? D2 Bb1 | A1*1.5 E2/2? A1*1.5 -/2")
      .Play(13, "A1*1.5 A1/2? E2*2 | A1*1.5 A1/2? E2*1.5 A1/2? | G2*1.5 G2/2? D2*2 | A1*1.5 A1/2? E2*2 | D2*1.5 D2/2? A1*2 | Bb1*1.5 Bb1/2? F2*2 | G2*1.5 G2/2? D2 Bb1 | A1*1.5 E2/2? A1*1.5 -/2")
      .Play(21, "F2*3 C2 | F2*3 A1 | G2*3 D2 | C2*3 G2 | D2*3 A1 | Bb1*3 F2 | G2*2 D2 Bb1 | A1*2 E2 G2", 0.9)
      .Play(29, "A1*1.5 A1/2? E2*2 | A1*1.5 A1/2? E2*1.5 A1/2? | G2*1.5 G2/2? D2*2 | A1*1.5 A1/2? E2*2 | D2*1.5 D2/2? A1*2 | Bb1*1.5 Bb1/2? F2*2 | G2*1.5 G2/2? D2 Bb1 | A1*1.5 E2/2? A1*1.5 -/2")
      .Play(37, "G2*1.5 G2/2? D2 Bb1 | A1*4 | A1*4?")
      .Swell((3, 0.6), (5, 0.6), (21, 0.55), (28, 0.6), (29, 0.7), (35, 0.76), (37, 0.62), (39, 0.7));

    // Low, high, high, low, high: the drum skips the beat where one would expect it.
    const string skip = "D.t.k.t.D.k.t.kk|D.t.k.tkD.k.t.k.";
    tune.Add(new Part("goblet drum, low", band.Toms(), 4, new Seat(0.2, 1.5), -29, 0.2) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(3, 18, 4, skip, ('D', 42, 0.7)).Tap(21, 7, 4, "D.......D.......", ('D', 42, 0.55)).Tap(29, 9, 4, skip, ('D', 42, 0.76)).Play(38, "F#2 -*3")
      .Swell((3, 0.6), (13, 0.7), (21, 0.5), (29, 0.75), (36, 0.8), (37, 0.6));
    tune.Add(new Part("goblet drum, high", band.Hands(), 4, new Seat(0.2, 1.5), -30.5, 0.24) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(3, 17, 4, skip, ('t', 60, 0.62), ('k', 62, 0.3)).Play(20, "- C4/2 C4/2? - C4/4? C4/4? C4/4 C4/4")
      .Tap(21, 7, 4, "....k...t...k.k.", ('t', 60, 0.42), ('k', 62, 0.26)).Play(28, "- C4/2 C4/2? - C4*1%6").Tap(29, 8, 4, skip, ('t', 60, 0.68), ('k', 62, 0.36)).Play(37, "- C4/2? - C4/2? -")
      .Swell((3, 0.5), (13, 0.62), (20, 0.7), (21, 0.45), (28, 0.65), (29, 0.72), (36, 0.76), (37, 0.5));
    // Sand. And, at the very end, the dice.
    tune.Add(new Part("sand", band.Shaker(), 4, new Seat(-1.3, 1.6), -40.5, 0.24) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(5, 32, 4, "s.x.s.x.s.x.s.xs", ('x', 82, 0.75), ('s', 82, 0.4))
      .Swell((5, 0.4), (13, 0.62), (21, 0.5), (29, 0.75), (36, 0.7), (37, 0.4));
    tune.Add(new Part("dice", band.Hands(), 4, new Seat(0.9, 1.3), -41, 0.4) { Role = Role.Beat, Pulse = 0 })
      .Play(38, "-*2 Eb5/6? Eb5/6? Eb5/6 Eb5/6? Eb5/3? Eb5/2? Eb5/2?", 0.7)
      .Swell((38, 0.8));
    return tune;
  }
}
