namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Yădakk: one long step and two short ones, from the first bar to the last, because the horse doesn't know about bars. A
/// fiddle with two strings sings over it as slowly as the hills go by; in the middle somebody hums two notes at once. It
/// doesn't arrive anywhere: it rides out of earshot.
/// </summary>
public static class Yadakk {
  private const string THE_ROAD = "(E4)D4*3 E4/2 G4/2 | G4>A4*3 B4/2 A4/2 | G4*1.5 A4/2 G4 E4 | (E4)D4*3.5 -/2 | E4*1.5 G4/2 A4 B4 | B4>D5*3! B4/2 A4/2 | G4/2 A4/2 B4/2 A4/2 G4 E4 | (E4)D4*3.5 -/2";
  private const string THE_HILLS = "D5*2! E5 D5 | (D5)B4*3 A4/2 B4/2 | D5*1.5 B4/2 A4 G4 | G4>A4*3.5 -/2 | B4 D5/2 E5/2 A5*2! | G5*2 E5*2 | A4 B4/2 A4/2 G4 E4 | G4>A4*3.5 -/2";
  // The same road the next morning: more dust, and more to look at.
  private const string NEXT_MORNING = "(E4)D4*2 E4/2 G4/2 A4/2 G4/2 | G4>A4*2.5! B4/2 D5/2 B4/2 | A4/2 G4/2 A4/2 B4/2 G4/2 E4/2 D4/2 E4/2 | (E4)D4*3.5 -/2 | E4 G4/2 A4/2 B4/2 A4/2 B4/2 D5/2 | D5>E5*2.5! D5/2 B4/2 A4/2 | G4/2 A4/2 B4/2 A4/2 G4/2 E4/2 G4/2 E4/2 | (E4)D4*3.5 -/2";
  private const string FIRE = "D4*1.5 E4/2 (G4)A4*2 | G4/2 A4/2 B4/2 A4/2 G4*2 | E4*1.5 G4/2 A4 D5 | (B4)A4*3 - | B4*1.5 D5/2 E5*2 | D5/2 B4/2 A4/2 G4/2 B4*2 | A4 G4/2 E4/2 D4 E4 | (D4)E4*3 -";
  private const string D = "D3 A3 D4", G = "D3 B3 G4", EM = "E3 B3 E4", AM = "A2 A3 E4", C = "C3 G3 E4", BM = "D3 A3 E4";

  public static Tune Write(Band band) {
    var tune = new Tune("The Road Is the Point", 134, 4, 48) { Seed = 112, Echo = 1.9, Loops = false, Tail = 2.4, Fermata = 0.8, Lilt = 0.04, Sway = 0.01, Even = 0.35, Human = 1.25 }
      .Harmonize("""
        D5 | D5 |
        D5 | D5 | G/D | D5 | Em7 | G/D | Am7 | D5 |
        D5 | D5 | G/D | D5 | Em7 | G/D | Am7 | D5 |
        G | Em7 | C6 | Dsus2 | G | C6 | Am7 | A7sus4 |
        D5 | G/D | D5 | D5 | Em7 | G/D | A7sus4 | A7sus4 |
        D5 | D5 | G/D | D5 | Em7 | G/D | Am7 | D5 |
        Em7 | G/D | Am7 | D5 | D5 | D5
        """)
      .Hurry((1, 0.96), (3, 1), (26, 1.03), (27, 0.98), (34, 0.98), (35, 1.05), (44, 1.05), (48, 0.94));

    tune.Add(new Part("horse fiddle", band.Viola(3200, 0.5), 4, new Seat(0.3, 1.3), -21, 0.36) { Role = Role.Melody, Breath = 4.5, Freedom = 1.45, Pulse = 0.06, Grace = 0.06 })
      .Play(3, THE_ROAD).Play(11, "(E4)D4*3 E4/2 G4/2 | G4>A4*2.5 B4/2 D5/2 A4/2 | (A4)G4*1.5 A4/2 G4 E4/2 D4/2 | (E4)D4*3.5 -/2 | E4*1.5 G4/2 A4/2 G4/2 A4/2 B4/2 | B4>D5*3! B4/2 A4/2 | G4/2 A4/2 B4/2 A4/2 G4 E4 | (E4)D4*3.5 -/2").Play(19, THE_HILLS)
      .Play(35, NEXT_MORNING).Play(43, "E4*1.5 G4/2 A4 B4 | B4>D5*3! B4/2 A4/2 | G4/2 A4/2 B4/2 A4/2 G4 E4 | (E4)D4*4 | _*4 | _*3 -")
      .Swell((3, 0.6), (8, 0.78), (10, 0.6), (11, 0.68), (16, 0.84), (18, 0.62), (19, 0.76), (23, 0.92), (26, 0.6), (35, 0.7), (40, 0.86), (44, 0.76), (46, 0.52), (48.5, 0.16));
    // The other string.
    tune.Add(new Part("second fiddle", band.Cello(), 4, new Seat(-0.5, 1.5), -24.5, 0.32) { Role = Role.Melody, Freedom = 1.3, Pulse = 0.06 })
      .Play(11, "D3*3 E3/2 G3/2 | A3*3.5 -/2 | B3*2 G3*2 | A3*3.5 -/2 | G3*2 E3*2 | G3*3 -  | E3*2 E3*2 | D3*3.5 -/2", 0.7)
      .Play(19, "G3*3 B3 | B3*2 G3*2 | G3*2 E3*2 | D3*2 E3*1.5 -/2 | G3*3 B3 | C4*2 G3*2 | E3*3 G3 | E3*3.5 -/2", 0.8)
      .Play(27, "D3*4 | B2*4 | D3*4 | A2*3 - | E3*4 | D3*4 | A2*2 E3*2 | A2*3 -", 0.6).Play(35, "D3*3 E3/2 G3/2 | A3*3 B3/2 A3/2 | G3*1.5 A3/2 G3 E3 | D3*3.5 -/2 | E3*1.5 G3/2 A3 B3 | B3>D4*3! B3/2 A3/2 | G3/2 A3/2 B3/2 A3/2 G3 E3 | D3*3.5 -/2").Play(43, "G3*2 E3*2 | G3*3 - | E3*2 E3*2 | D3*4 | _*4 | _*2 -*2", 0.7)
      .Swell((11, 0.5), (19, 0.62), (23, 0.72), (26, 0.5), (35, 0.7), (40, 0.88), (46, 0.55), (48, 0.3));

    const string gallop = "1! . 2 3 1 . 2 3? 1! . 2 3 1 . 3 2?";
    tune.Add(new Part("horse lute", band.Shamisen(), 4, new Seat(-0.7, 1.2), -25.5, 0.22) { Pulse = 0.26 })
      .Pick(1, 4, gallop, $"{D} | {D}").Pick(3, 4, gallop, $"{D} | {D} | {G} | {D} | {EM} | {G} | {AM} | {D}").Pick(11, 4, gallop, $"{D} | {D} | {G} | {D} | {EM} | {G} | {AM} | {D}")
      .Pick(19, 4, gallop, $"G3 B3 D4 | {EM} | {C} | {BM} | G3 B3 D4 | {C} | {AM} | {BM}").Pick(27, 4, "1 . 2 3? 1 . 2? . 1 . 2 3? 1 . . .", $"{D} | {G} | {D} | {D} | {EM} | {G} | {AM}").Pick(34, 4, "1 . 2 3 1 . 2 3 1! . 2 3 1! . 2 3!", BM)
      .Pick(35, 4, gallop, $"{D} | {D} | {G} | {D} | {EM} | {G} | {AM} | {D} | {EM} | {G} | {AM} | {D} | {D}").Pick(48, 4, gallop, D)
      .Swell((1, 0.7), (3, 0.56), (11, 0.6), (19, 0.68), (26, 0.62), (27, 0.56), (33, 0.6), (35, 0.68), (44, 0.6), (46, 0.42), (48.5, 0.08));
    tune.Add(new Part("dulcimer", band.Dulcimer(4200), 4, new Seat(0.9, 1.3), -26, 0.26) { Pulse = 0.16 })
      .Pick(11, 4, "1! . 3 4 2 . 4 3 1 . 3 4 2 . 4 .", "D4 A4 D5 E5 | D4 A4 D5 E5 | D4 G4 B4 D5 | D4 A4 D5 E5 | E4 G4 B4 D5 | D4 G4 B4 D5 | E4 A4 C5 E5 | D4 A4 D5 E5")
      .Pick(19, 4, "1! . 3 4 2 . 4 3 1 . 3 4 2 3 4 3?", "D4 G4 B4 D5 | E4 G4 B4 D5 | E4 G4 C5 E5 | D4 A4 D5 E5 | D4 G4 B4 D5 | E4 G4 C5 E5 | E4 A4 C5 E5 | E4 A4 D5 E5")
      
      .Pick(35, 4, "1! . 3 4 2 . 4 3 1 . 3 4 2 3 4 3?", "D4 A4 D5 E5 | D4 A4 D5 E5 | D4 G4 B4 D5 | D4 A4 D5 E5 | E4 G4 B4 D5 | D4 G4 B4 D5 | E4 A4 C5 E5 | D4 A4 D5 E5").Pick(43, 4, "1 . 3 4 2 . 4 .", "E4 G4 B4 D5 | E4 G4 B4 D5 | D4 G4 B4 D5 | D4 G4 B4 D5 | E4 A4 C5 E5 | E4 A4 C5 E5")
      .Swell((11, 0.5), (19, 0.64), (26, 0.66), (28, 0.5), (35, 0.72), (44, 0.62), (46, 0.4));
    // At night it has the fire for itself.
    tune.Add(new Part("dulcimer by the fire", band.Dulcimer(3600), 4, new Seat(0.6, 1.1), -21, 0.32) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.08, Grace = 0.05, Pedal = 0.5, Roll = 3 })
      .Play(27, FIRE)      // Whoever stays behind waves once.
      .Play(47, "[D3 A3 D4 A4 D5]*4 | _*4", 0.8).Swell((27, 0.6), (30, 0.66), (32, 0.78), (35, 0.6), (47, 0.5));
    tune.Add(new Part("low string", band.Contrabass(2000), 4, new Seat(0, 1.9), -24, 0.22) { Role = Role.Bass, Pulse = 0.06 })
      .Play(1, "D2*4 | D2*3.5 -/2").Play(3, "D2*4 | D2*4 | D2*4 | D2*4 | E2*4 | D2*4 | A1*4 | D2*3.5 -/2").Play(11, "D2*4 | D2*4 | D2*4 | D2*4 | E2*4 | D2*4 | A1*4 | D2*3.5 -/2")
      .Play(19, "G1*4 | E2*4 | C2*4 | D2*4 | G1*4 | C2*4 | A1*4 | A1*3.5 -/2").Play(27, "D2*4 | D2*4 | D2*4 | D2*4 | E2*4 | D2*4 | A1*4 | A1*3.5 -/2").Play(35, "D2*4 | D2*4 | D2*4 | D2*4 | E2*4 | D2*4 | A1*4 | D2*4 | E2*4 | D2*4 | A1*4 | D2*4 | D2*4 | _*4")
      .Swell((1, 0.6), (19, 0.66), (27, 0.7), (35, 0.72), (44, 0.62), (46, 0.5), (49, 0.3));

    // One throat, two notes: the one it sings, and a whistle that lives inside of it.
    tune.Add(new Part("throat", band.Hum(), 4, new Seat(-0.9, 1.9), -29.5, 0.44) { Players = 2, Pulse = 0, Holds = true })
      .Play(27, "[D3 A3]*4 | [D3 G3]*4 | [D3 A3]*4 | [D3 A3]*4 | [E3 B3]*4 | [D3 G3 B3]*4 | [E3 A3]*4 | [E3 A3]*3.5 -/2").Swell((27, 0.62), (32, 0.8), (35, 0.5));
    tune.Add(new Part("throat, above", band.Whistle(), 4, new Seat(-0.9, 1.9), -29, 0.55) { Role = Role.Melody, Freedom = 1.6, Pulse = 0 })
      .Play(27, "A5*3 B5 | A5*1.5>G5*2 -/2 | D5*2 A5*2 | B5>A5*3 - | B5*3 A5 | G5*2 D5*2 | E5*4 | _*3 -").Swell((27, 0.5), (29.5, 0.7), (32, 0.66), (35, 0.4));

    // Four feet.
    tune.Add(new Part("hooves", band.Hands(), 4, new Seat(0.2, 1.8), -38.5, 0.34) { Role = Role.Beat, Pulse = 0.16, Freedom = 1.6 })
      .Tap(1, 26, 4, "a.bab.aba.bab.ab", ('a', 77, 0.6), ('b', 76, 0.38)).Tap(27, 7, 4, "a.....b.a.......", ('a', 77, 0.4), ('b', 76, 0.28)).Tap(34, 1, 4, "a.bab.aba.bab.ab", ('a', 77, 0.5), ('b', 76, 0.34))
      .Tap(35, 14, 4, "a.bab.aba.bab.ab", ('a', 77, 0.66), ('b', 76, 0.42))
      .Swell((1, 0.76), (3, 0.56), (19, 0.66), (27, 0.5), (35, 0.76), (44, 0.62), (46, 0.48), (48.5, 0.1));
    tune.Add(new Part("drum", band.Taiko(), 4, new Seat(-0.1, 2.1), -29, 0.32) { Role = Role.Beat, Pulse = 0.13 })
      .Tap(3, 24, 4, "a.....b.a..b..b.", ('a', 45, 0.62), ('b', 52, 0.36)).Tap(27, 7, 4, "a...............", ('a', 45, 0.42)).Tap(34, 1, 4, "a...b...a.b.b.bb", ('a', 45, 0.6), ('b', 52, 0.46)).Tap(35, 11, 4, "a.....b.a..b..b.", ('a', 45, 0.72), ('b', 52, 0.44)).Play(46, "A2 -*3")
      .Swell((3, 0.5), (11, 0.6), (19, 0.72), (27, 0.5), (34, 0.7), (35, 0.84), (46, 0.66));
    return tune;
  }
}
