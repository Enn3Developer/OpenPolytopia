namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Vengir: the villain of the table, who tiptoes in with a bassoon and a tuba and trips over the carpet. There is a bell in
/// it for the great moments, and it has never been on time. Halfway through a small organ says how sorry it is, and the bassoon almost means it; at the end
/// they all wait for the bell, give up, and finish without it. That is when it rings.
/// </summary>
public static class Vengir {
  private const string TIPTOE = "A2/2 -/2 C3/2 -/2 E3 Eb3/2 D3/2 | C3/2 D3/2 C3/2 Bb2/2 A2*1.5 -/2 | D3/2 -/2 F3/2 -/2 A3 Ab3/2 G3/2 | F3/2 G3/2 F3/2 D3/2 E3*1.5 -/2";
  private const string CARPET = "A3/2 -/2 C4/2 -/2 E4! Eb4/2 D4/2 | C4/2 Eb4/2 C4/2 A3/2 F3*1.5 -/2 | F3/2 D3/2 Bb2/2 D3/2 E3/2 G#3/2 B3/2 D4/2 | C4/2 B3/2 C4/2 E3/2 A2*1.5 -/2";
  // They know where the carpet is now, and step on the cat.
  private const string TIPTOE_AGAIN = "A2/2 -/2 C3/2 E3/2? E3 Eb3/2 D3/2? | C3/2 D3/2? C3/2 Bb2/2 A2 G#2/2 A2/2? | D3/2 -/2 F3/2 A3/2? A3 Ab3/2 G3/2? | F3/2 G3/2? F3/2 D3/2 E3 D#3/2 E3/2?";
  private const string THE_CAT = "A3/2 -/2 C4/2 E4/2? E4! Eb4/2 D4/2? | C4/2 Eb4/2? C4/2 A3/2 F3*1.5 E3/2? | F3/2 D3/2? Bb2/2 D3/2 E3/2 G#3/2? B3/2 D4/2 | C4/2 B3/2? C4/2 E3/2 A2*1.5 -/2";
  private const string LIMP = "A1*0.75 -/4 -/2 A1/2? E2*0.75 -/4 E1/2? -/2", LIMP_D = "D2*0.75 -/4 -/2 D2/2? A1*0.75 -/4 F1/2? -/2", LIMP_E = "E2*0.75 -/4 -/2 E2/2? B1*0.75 -/4 E1/2? -/2";
  private const string LIMP_F = "F1*0.75 -/4 -/2 F1/2? C2*0.75 -/4 A1/2? -/2", TURN = "Bb1*0.75 -/4 F1*0.75 -/4 E2*0.75 -/4 E1*0.75 -/4";

  // Two chords for every bar, because from the second one on somebody is singing in the chimney.
  private const string LATER = "E3 A3 C4 | E3 A3 C4 | E3 A3 C4 | F3 A3 C4 | F3 A3 D4 | F3 A3 D4 | E3 G#3 D4 | E3 G#3 D4 | E3 A3 C4 | E3 A3 C4 | Eb3 A3 C4 | Eb3 A3 C4";
  private const string LIMP_ON = "A1*0.75 -/4 -/2 A1/2? F1*0.75 -/4 A1/2? -/2";

  public static Tune Write(Band band) {
    var tune = new Tune("No Hard Feelings", 100, 4, 38) { Seed = 108, Echo = 2.2, Loops = false, Tail = 3.4, Fermata = 0.4, Lilt = 0.06, Sway = 0.02, Light = 2, Even = 0.4, Human = 1.3 }
      .Harmonize("""
        Am | Am |
        Am | Am | Dm | E7 | Am | F7 | Bb E7 | Am |
        Am | Am F | Dm | E7 | Am | F7 | Bb E7 | Am |
        F F Bb F | C/E | Dm Dm Gm Dm | Am | Bb | F/A | E7 | Am |
        Am | Am F | Dm | E7 | Am | F7 | Bb E7 | Am |
        Bb E7 | Am | Am | Am
        """)
      .Breathe(0.08, 11, 27).Breathe(0.16, 19).Settle(35, 0.2).Hurry((18, 1), (19, 0.95), (26, 0.95), (27, 1.06), (34, 1.08), (35, 1));

    tune.Add(new Part("bassoon", band.Bassoon(), 4, new Seat(-0.4, 1.3), -20.5, 0.32) { Role = Role.Melody, Breath = 3.5, Freedom = 1.35, Pulse = 0.12, Grace = 0.05 })
      .Play(3, TIPTOE).Play(7, CARPET).Play(11, TIPTOE).Play(15, CARPET)
      .Play(20, "-*2 -/2 G3/2? E3/2? C3/2?", 0.8).Play(22, "-*2 -/2 C4/2? A3/2? E3/2?", 0.8).Play(23, "F3*1.5 G3/2 Bb3*1.5 F3/2? | (D4)C4*2! A3*1.5 -/2 | G#3*1.5 A3/2? B3*1.5 D4/2? | C4/2 B3/2? A3*1.5 E3/2? A3/2? B3/2?", 0.95)
      .Play(27, TIPTOE_AGAIN).Play(31, THE_CAT).Play(35, "F3/2 D3/2 Bb2/2 D3/2 E3/2 G#3/2 B3/2 D4/2 | C4/2 B3/2 C4/2 E3/2 A2*0.75 -*1.25 | -*2 A2*1.5 -/2", 1)
      .Swell((3, 0.6), (7, 0.8), (10, 0.66), (11, 0.66), (15, 0.86), (18, 0.62), (20, 0.5), (23, 0.62), (24.4, 0.78), (26.5, 0.58), (27, 0.7), (31, 0.92), (34, 0.72), (35, 0.76), (37, 0.55));
    tune.Add(new Part("tuba", band.Tuba(), 4, new Seat(0.3, 1.8), -21.5, 0.22) { Role = Role.Bass, Pulse = 0.19 })
      .Play(1, $"{LIMP} | {LIMP}", 0.9)
      .Play(3, $"{LIMP} | {LIMP} | {LIMP_D} | {LIMP_E} | {LIMP} | {LIMP_F} | {TURN} | {LIMP}")
      .Play(11, $"{LIMP} | {LIMP_ON} | {LIMP_D} | {LIMP_E} | {LIMP} | {LIMP_F} | {TURN} | A1*0.75 -/4 E2*0.75 -/4 A1*0.75 -/4 -")
      .Play(19, "F1*0.75 -/4 -/2 C2/2? F1*0.75 -/4 -/2 C2/2? | E1*0.75 -/4 -/2 C2/2? G1*0.75 -/4 -/2 C2/2? | D2*0.75 -/4 -/2 A1/2? D2*0.75 -/4 -/2 A1/2? | A1*0.75 -/4 -/2 E2/2? A1*0.75 -*1.25 | Bb1*0.75 -/4 -/2 F2/2? Bb1*0.75 -/4 -/2 F2/2? | A1*0.75 -/4 -/2 F2/2? A1*0.75 -/4 -/2 C2/2? | E1*0.75 -/4 -/2 B1/2? E2*0.75 -/4 -/2 B1/2? | A1*0.75 -*3.25", 0.8)
      .Play(27, $"{LIMP} | {LIMP_ON} | {LIMP_D} | {LIMP_E} | {LIMP} | {LIMP_F} | {TURN} | {LIMP}").Play(35, $"{TURN} | A1*0.75 -/4 E2*0.75 -/4 A1*0.75 -/4 -").Play(37, "-*2 A1*1.5 -/2")
      .Swell((1, 0.62), (3, 0.6), (15, 0.75), (18, 0.6), (19, 0.5), (27, 0.72), (31, 0.86), (35, 0.76));
    // It slides into everything, and always a little too late.
    tune.Add(new Part("trombone", band.Trombones(1900), 4, new Seat(0.8, 1.9), -25.5, 0.32) { Role = Role.Melody, Breath = 3.5, Freedom = 1.6, Pulse = 0.08 })
      .Play(12, "-*3 -/2 E3/2? | F3*1.5>E3/2 D3 - | -*3 D3/2? E3/2? | B3>C4*2 A3 - | A3*1.5 F3/2 Eb3*1.5 -/2 | D3*2 D3>E3*2 | A2*2 -*2", 0.9)
      .Play(27, "-*2.5 A3/2? G#3/2? G3/2? | F#3>E3*2 -*2 | -*2.5 D4/2? C#4/2? C4/2? | A3>B3*2 -*2 | B3>C4*2 E4 Eb4/2 D4/2 | C4*1.5 A3/2 F3*1.5 -/2 | D3*2 D3>E3*2 | A2*2 -*2")
      .Play(35, "D3*2 D3>E3*2 | A2*0.75 -*3.25 | -*2 [A2 E3]*1.5 -/2")
      .Swell((12, 0.55), (15, 0.72), (18, 0.55), (27, 0.66), (31, 0.9), (34, 0.66), (37, 0.75));

    // It has been in the house for longer than they have.
    tune.Add(new Part("draught", band.Clarinet(), 4, new Seat(1.2, 2.2), -27.5, 0.5) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.05, Grace = 0.08, Breath = 4 })
      .Play(11, "C4 E4/2 F4/2 B4*2 | A4*2 F4*2 | A4*2 Ab4*2 | G#4*3.5 -/2 | E4*3 Eb4 | C4*2 Eb4*2 | D4*2 B4*2 | A4*3 -").Play(27, "C4 E4/2 F4/2 B4*2 | A4*2 F4*2 | A4*2 Ab4*2 | G#4*3.5 -/2 | E5*3 Eb5 | C5*2 Eb5*2 | D5*2 B4*2 | A4*3 -")
      .Swell((11, 0.5), (14, 0.66), (18, 0.45), (27, 0.6), (31, 0.8), (34.5, 0.5));

    tune.Add(new Part("small organ", band.ReedOrgan(), 4, new Seat(-1.0, 1.7), -28, 0.42) { Pulse = 0.06, Roll = 0.8, Freedom = 1.3 })
      .Pick(1, 2, ". . 123? . . . 123? .", "E3 A3 C4 | E3 A3 C4")
      .Pick(3, 2, ". . 123? . . . 123? .", "E3 A3 C4 | E3 A3 C4 | F3 A3 D4 | E3 G#3 D4 | E3 A3 C4 | Eb3 A3 C4").Play(9, "- [F3 Bb3 D4]/2? -/2 - [E3 G#3 D4]/2? -/2 | - [E3 A3 C4]/2? -/2 -*2")
      .Pick(11, 2, ". . 123? .", LATER).Play(17, "- [F3 Bb3 D4]/2? -/2 - [E3 G#3 D4]/2? -/2 | - [E3 A3 C4]/2? -/2 -*2")
      .Pick(27, 2, ". . 123? .", LATER).Play(33, "- [F3 Bb3 D4]/2? -/2 - [E3 G#3 D4]/2? -/2 | - [E3 A3 C4]/2? -/2 -*2 | - [F3 Bb3 D4]/2? -/2 - [E3 G#3 D4]/2? -/2 | - [E3 A3 C4]/2? -/2 -*2 | -*2 [E3 A3 C4]*1.5 -/2")
      .Swell((1, 0.5), (3, 0.48), (15, 0.6), (19, 0.5), (27, 0.6), (31, 0.72), (37, 0.8));
    // "We are all deeply sorry."
    tune.Add(new Part("small organ, sorry", band.ReedOrgan(3600), 4, new Seat(-1.0, 1.7), -25, 0.46) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.05, Under = 0.75, Roll = 1.6 })
      .Play(19, "[C4 F4 A4]*2 [D4 F4 Bb4]? [C4 F4 A4]? | [C4 E4 G4]*2 (A4)G4? F4/2? E4/2? | [A3 D4 F4]*2 [Bb3 D4 G4]? [A3 D4 F4]? | [A3 C4 E4]*2 (F4)E4? D4/2? E4/2? | [Bb3 D4 F4]*4? | [C4 F4 A4]*4? | [B3 D4 G#4]*4? | [C4 E4 A4]*3? -")
      .Swell((19, 0.52), (23, 0.62), (25.5, 0.72), (27, 0.5));
    tune.Add(new Part("mourners", band.Oohs(), 4, new Seat(1.3, 2.4), -27.5, 0.5) { Role = Role.Melody, Freedom = 1.3, Pulse = 0.02 })
      .Play(19, "A4*2 Bb4 A4 | G4*3 - | F4*2 G4 F4 | E4*3 - | D4*4 | F4*4 | E4*4 | E4*3 -")
      .Swell((19, 0.5), (25, 0.7), (27, 0.45));

    tune.Add(new Part("plucked strings", band.Pizzicato(), 4, new Seat(1.4, 2.1), -28.5, 0.34) { Players = 2, Pulse = 0.08 })
      .Play(11, "- [C4 E4]/2? -/2 - [C4 E4]/2? [C4 E4]/2? | - [C4 E4]/2? -/2 - A3/2? B3/2? | - [D4 F4]/2? -/2 - [D4 F4]/2? [D4 F4]/2? | - [D4 G#4]/2? -/2 - B3/2? D4/2? | - [C4 E4]/2? -/2 - [C4 E4]/2? [C4 E4]/2? | - [C4 Eb4]/2? -/2 - A3/2? C4/2? | - [D4 F4]/2? -/2 - [D4 G#4]/2? -/2 | - [C4 E4]/2? -/2 -*2")
      .Play(19, "- [C4 F4]/2? -/2 - [C4 F4]/2? -/2 | - [C4 E4]/2? -/2 - [C4 E4]/2? -/2 | - [A3 D4]/2? -/2 - [A3 D4]/2? -/2 | - [A3 C4]/2? -/2 -*2 | - [Bb3 D4]/2? -/2 - [Bb3 D4]/2? -/2 | - [A3 C4]/2? -/2 - [A3 C4]/2? -/2 | - [B3 D4]/2? -/2 - [B3 D4]/2? -/2 | [A3 C4]/2? -*3.5")
      .Play(27, "- [C4 E4]/2? -/2 - [C4 E4]/2? [C4 E4]/2? | - [C4 E4]/2? -/2 - A3/2? B3/2? | - [D4 F4]/2? -/2 - [D4 F4]/2? [D4 F4]/2? | - [D4 G#4]/2? -/2 - B3/2? D4/2? | - [C4 E4]/2? -/2 - [C4 E4]/2? [C4 E4]/2? | - [C4 Eb4]/2? -/2 - A3/2? C4/2? | - [D4 F4]/2? -/2 - [D4 G#4]/2? -/2 | - [C4 E4]/2? -/2 -*2")
      .Play(37, "-*2 [A3 C4 E4]*1.5 -/2")
      .Swell((11, 0.55), (15, 0.7), (19, 0.5), (27, 0.66), (31, 0.8), (37, 0.6));
    tune.Add(new Part("brushes", band.Brushes(), 4, new Seat(0.6, 2.0), -38, 0.26) { Role = Role.Beat, Pulse = 0.06 })
      .Tap(3, 15, 2, "..b..bb.|..b..b.b", ('b', 38, 0.42)).Tap(19, 8, 2, "..b...b.", ('b', 38, 0.34)).Tap(27, 9, 2, "..b..bb.|..b.bbbb", ('b', 38, 0.5)).Play(37, "-*2 D2 -")
      .Swell((3, 0.5), (11, 0.65), (17, 0.5), (27, 0.68), (31, 0.8), (37, 0.55));

    // Early, late, twice, not at all.
    tune.Add(new Part("bell", band.ChurchBell(), 4, new Seat(-1.5, 3.2), -31, 0.6) { Role = Role.Beat, Pulse = 0 })
      .Play(2, "-*2.5 A4*1.5").Play(6, "-*3.5 A4/2").Play(10, "-*2.5 E4*1.5?").Play(14, "- A4*3").Play(18, "-*2.5 A4/2 A4?").Play(22, "-*3.5 A4/2?").Play(26, "-*1.5 E4*2.5?").Play(30, "-*2.5 A4*1.5").Play(34, "-*3.5 A4/2").Play(38, "-*0.5 A4*3.5")
      .Swell((2, 0.6), (18, 0.66), (26, 0.5), (30, 0.7), (38, 0.8));
    return tune;
  }
}
