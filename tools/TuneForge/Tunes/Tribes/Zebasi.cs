namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Zebasi: twelve quick beats in a bar that some count in threes and others in twos, and both are right. Two thumb pianos
/// fill each other's holes, wooden bars call out, and whoever sits in the shade answers with two chords; in the middle a
/// flute has the song that all of this was waiting for. At the end everybody stops together, but for one thumb.
/// </summary>
public static class Zebasi {
  private const string SUNBURN = "D5*2! B4 D5*2 E5 D5*3 B4*2.5 -/2 | A4*2 B4 G4*2.5 -/2 -*6", SEASON = "D5*2! B4 D5*2 E5 G5*3! E5*2.5 -/2 | D5*2 E5 B4*2.5 -/2 -*6";
  private const string STILL_BURNING = "D5*2! B4 D5*2 E5 D5 E5 D5 B4*2.5 -/2 | A4 B4 A4 G4*2.5 -/2 -*6", ALL_SEASON = "D5*2! B4 D5*2 E5 G5*2! E5 G5 A5 G5 | E5 D5 E5 B4*2.5 -/2 -*6";
  private const string G = "G3 B3 D4 G4 B4", C = "G3 C4 E4 G4 A4", D = "F#3 A3 D4 F#4 A4", EM = "G3 B3 E4 G4 B4";
  private const string WATER = "D5*2 E5 D5 B4 A4 G4*3 A4*2.5 -/2 | B4*2 A4 F#4*2.5 -/2 -*6";
  private const string LOW_G = "G2 D3 G3 B3 D4", LOW_C = "C3 G3 C4 E4 G4", LOW_D = "D3 A3 D4 F#4 A4", LOW_EM = "E3 B3 E4 G4 B4";
  private const string LOOP = $"{G} | {G} | {C} | {D}", TURN = $"{EM} | {C} | {G} | {D}";

  public static Tune Write(Band band) {
    var tune = new Tune("Sunburn Season", 306, 12, 38) { Seed = 109, Echo = 1.5, Loops = false, Tail = 1.6, Fermata = 0.3, Lilt = 0, Groups = [3, 3, 3, 3], Sway = 0.012, Even = 0.35, Human = 1.2 }
      .Harmonize("""
        G | G |
        G | G | C | D | G | G | C | D |
        G | G | C | D | G | G | C | D |
        Em | C | G | D | Em | C | G | D |
        G | G | C | D |
        G | G | C | D | G | C D |
        G | G
        """)
      .Breathe(0.03, 11, 19).Breathe(0.05, 31);

    // One plays where the other doesn't.
    const string left = "1! . 4 . 3 . 5 . 3 . 4 . | 1! . 4 . 3 . 5 . 4 3 . .", right = ". 3 . 5 . 4? . 3 . 5 . 4 | . 3 . 5 . 4? . 5 . . 4 3";
    tune.Add(new Part("thumb piano", band.Kalimba(0.5, Menu.Tines("G3 A3 B3 D4 E4 F#4 G4 A4 B4")), 12, new Seat(-0.8, 1.0), -22, 0.2) { Pulse = 0.22 })
      .Pick(1, 1, left, $"{G} | {G}").Pick(3, 1, left, $"{LOOP} | {LOOP} | {LOOP} | {LOOP}").Pick(19, 1, left, $"{TURN} | {TURN}")
      .Pick(27, 1, left, LOOP).Pick(31, 1, left, $"{LOOP} | {G}").Pick(36, 1, "1! . 4 . 3 .", $"{C} | {D}").Play(37, "[G3 G4]*3 -*9")
      .Swell((1, 0.62), (3, 0.56), (11, 0.58), (19, 0.6), (27, 0.68), (31, 0.64), (37, 0.75));
    tune.Add(new Part("second thumb piano", band.Kalimba(0.4, Menu.Tines("G3 A3 B3 D4 E4 F#4 G4 A4 B4 D5")), 12, new Seat(0.8, 1.0), -23, 0.2) { Pulse = 0.16 })
      .Pick(2, 1, right, G).Pick(3, 1, right, $"{LOOP} | {LOOP} | {LOOP} | {LOOP}").Pick(19, 1, right, $"{TURN} | {TURN}")
      .Pick(27, 1, right, LOOP).Pick(31, 1, right, $"{LOOP} | {G}").Pick(36, 1, ". 3 . 5 . 4?", $"{C} | {D}")
      // The thumb that nobody had told.
      .Play(37, "- B4? - D5? - A4? - B4? - D5? - A4? | G4*4 -*8", 0.85)
      .Swell((2, 0.5), (3, 0.55), (19, 0.6), (27, 0.7), (31, 0.64), (37, 0.6), (39, 0.45));

    tune.Add(new Part("wooden bars", band.Marimba(), 12, new Seat(0.15, 1.2), -20.3, 0.24) { Role = Role.Melody, Freedom = 1.15, Pulse = 0.1, Grace = 0.05 })
      .Play(3, SUNBURN).Play(5, SEASON).Play(7, SUNBURN).Play(9, WATER)
      .Play(11, STILL_BURNING).Play(13, SEASON).Play(15, SUNBURN).Play(17, WATER)
      .Play(22, "-*6 A4? B4? D5? E5*2? -", 0.8).Play(26, "-*6 A4 B4 D5 E5*2 -", 0.9)
      // Threes against twos.
      .Play(27, "E5*2! D5*2? B4*2 D5*2! B4*2? A4*2 | B4*2! A4*2? G4*2 A4*3 B4*2.5 -/2 | C5*2! E5*2? D5*2 C5*2! B4*2? A4*2 | B4*2! A4*2? F#4*2 A4? B4 D5 E5*2 -")
      .Play(31, STILL_BURNING).Play(33, ALL_SEASON).Play(35, "D5*2! B4 D5*2 E5 D5*3 B4*2.5 -/2 | A4*2 B4 C5*2 E5 D5*2 C5 B4 A4 F#4").Play(37, "[G4 B4 G5]*3 -*9", 0.95)
      .Swell((3, 0.62), (6, 0.74), (10, 0.62), (11, 0.68), (18, 0.66), (19, 0.72), (26, 0.8), (27, 0.74), (30, 0.86), (31, 0.74), (36, 0.82), (37, 0.72));
    // The same bars again, on a set that has no pipes below them.
    tune.Add(new Part("dry bars", band.Xylophone(2800), 12, new Seat(0.35, 1.5), -29, 0.26) { Role = Role.Melody, Freedom = 0.9, Pulse = 0.12 })
      .Play(11, STILL_BURNING).Play(13, SEASON).Play(15, SUNBURN).Play(17, WATER)
      .Play(27, "E5*2! D5*2? B4*2 D5*2! B4*2? A4*2 | B4*2! A4*2? G4*2 A4*3 B4*2.5 -/2 | C5*2! E5*2? D5*2 C5*2! B4*2? A4*2 | B4*2! A4*2? F#4*2 A4? B4 D5 E5*2 -")
      .Play(31, STILL_BURNING).Play(33, ALL_SEASON)
      .Swell((11, 0.55), (18, 0.55), (27, 0.7), (30, 0.8), (31, 0.66), (35, 0.7));
    // An octave below, two mallets that agree with nobody.
    tune.Add(new Part("low bars", band.Marimba(), 12, new Seat(-0.4, 1.5), -26, 0.22) { Pulse = 0.13 })
      .Pick(11, 1, "1 . . 2 . . 1 . 3 . 2 .", "G2 D3 G3 | G2 D3 G3 | C3 G3 C4 | D3 A3 D4 | G2 D3 G3 | G2 D3 G3 | C3 G3 C4 | D3 A3 D4 | E3 B3 E4 | C3 G3 C4 | G2 D3 G3 | D3 A3 D4 | E3 B3 E4 | C3 G3 C4 | G2 D3 G3 | D3 A3 D4")
      .Pick(27, 1, "1 . 3 . 2 . 1 . 3 . 2 .", "G2 D3 G3 | G2 D3 G3 | C3 G3 C4 | D3 A3 D4").Pick(31, 1, "1 . . 2 . . 1 . 3 . 2 .", "G2 D3 G3 | G2 D3 G3 | C3 G3 C4 | D3 A3 D4 | G2 D3 G3").Pick(36, 1, "1 . . 2 . 3", "C3 G3 C4 | D3 A3 D4").Play(37, "[G2 D3]*3 -*9 | [G2 D3 G3]*3? -*9", 0.9)
      .Swell((11, 0.55), (19, 0.62), (27, 0.72), (31, 0.7), (37, 0.85));

    // Whoever sits in the shade answers with two chords, and doesn't get up for it.
    const string reply = ". . . . . . 345 . . 345? . . | 1? . . 345? . . . . . . . .";
    tune.Add(new Part("answer", band.Guitar(0.45), 12, new Seat(-1.2, 1.5), -25, 0.26) { Roll = 2, Pulse = 0.1 })
      .Pick(11, 1, reply, $"{LOW_G} | {LOW_G} | {LOW_C} | {LOW_D} | {LOW_G} | {LOW_G} | {LOW_C} | {LOW_D}")
      .Pick(19, 1, "1 . . 345? . . 2 . . 345? . .", $"{LOW_EM} | {LOW_C} | {LOW_G} | {LOW_D} | {LOW_EM} | {LOW_C} | {LOW_G} | {LOW_D}")
      .Pick(31, 1, reply, $"{LOW_G} | {LOW_G} | {LOW_C} | {LOW_D} | {LOW_G}").Pick(36, 1, "1 . . 345 . .", $"{LOW_C} | {LOW_D}").Play(37, $"[{LOW_G}]*9 -*3 | [{LOW_G}]*9? -*3")
      .Swell((11, 0.58), (18, 0.6), (19, 0.58), (26, 0.7), (31, 0.64), (36, 0.76), (38, 0.5));
    // The song that all of this was waiting for.
    tune.Add(new Part("flute", band.Flute(), 12, new Seat(0.5, 1.7), -22, 0.42) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.06, Grace = 0.07, Breath = 4 })
      .Play(19, "B4*3 D5*1.5 E5*1.5 A5*5.5 -/2 | G5*6 E5*5 - | D5*3 E5*1.5 D5*1.5 B4*5 - | A4*3 B4*1.5 D5*1.5 A4*5 -")
      .Play(23, "B4*3 D5*1.5 E5*1.5 A5*5.5 -/2 | G5*3 A5*1.5 G5*1.5 E5*5 - | D5*3 B4*1.5 D5*1.5 E5*3 D5*3 | (E5)D5*9 -*3")
      .Play(31, "D5*6 B4*5.5 -/2 | D5*3 E5*1.5 G5*1.5 E5*5 - | E5*3 G5*1.5 A5*1.5 G5*5.5 -/2 | F#5*6 A4*5 - | D5*3 E5*1.5 D5*1.5 B4*5.5 -/2 | C5*3 E5*3 D5*5 - | B4*6 -*6", 0.75)
      .Swell((19, 0.6), (21, 0.7), (23, 0.72), (24.5, 0.82), (26.6, 0.5), (31, 0.52), (35, 0.62), (38, 0.42));
    // Somebody under the tree hums along, now and then.
    tune.Add(new Part("humming", band.Oohs(), 12, new Seat(1.1, 2.4), -32, 0.44) { Role = Role.Melody, Players = 2, Pulse = 0.03 })
      .Play(19, "E4*6 G4*5 - | E4*6 C4*5 - | D4*6 B3*5 - | D4*6 F#4*5 - | G4*6 E4*5 - | E4*6 G4*5 - | D4*6 G4*5 - | F#4*11 -")
      .Play(31, "D4*11 - | D4*6 E4*5 - | E4*11 - | F#4*11 - | D4*6 G4*5 - | G4*5 - F#4*5 - | G4*8 -*4")
      .Swell((19, 0.55), (23, 0.72), (26, 0.6), (31, 0.6), (36, 0.7), (38, 0.4));

    tune.Add(new Part("bass", band.Bass(), 12, new Seat(0, 1.8), -21.5, 0.08) { Role = Role.Bass, Pulse = 0.19 })
      .Play(7, "G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 B1*2.5 -/2 | C2*5 -/2 C2/2? G2*3 C2*2.5 -/2 | D2*5 -/2 D2/2? A1*3 D2*2.5 -/2")
      .Play(11, "G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 B1*2.5 -/2 | C2*5 -/2 C2/2? G2*3 C2*2.5 -/2 | D2*5 -/2 D2/2? A1*3 D2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 B1*2.5 -/2 | C2*5 -/2 C2/2? G2*3 C2*2.5 -/2 | D2*5 -/2 D2/2? A1*3 D2*2.5 -/2")
      .Play(19, "E2*5 -/2 E2/2? B1*3 E2*2.5 -/2 | C2*5 -/2 C2/2? G2*3 C2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | D2*5 -/2 D2/2? A1*3 D2*2.5 -/2 | E2*5 -/2 E2/2? B1*3 E2*2.5 -/2 | C2*5 -/2 C2/2? G2*3 C2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | D2*5 - A1*3 D2*2.5 -/2")
      .Play(31, "G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 B1*2.5 -/2 | C2*5 -/2 C2/2? G2*3 C2*2.5 -/2 | D2*5 -/2 D2/2? A1*3 D2*2.5 -/2 | G2*5 -/2 G2/2? D2*3 G2*2.5 -/2 | C2*5 - D2*5 - | G2*9 -*3 | G2*6? -*6")
      .Swell((7, 0.55), (11, 0.62), (19, 0.68), (26, 0.75), (31, 0.72), (37, 0.85));

    tune.Add(new Part("hand drums", band.Hands(), 12, new Seat(0.5, 1.6), -28.5, 0.2) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(5, 26, 1, "a..b.ca.bb.c|a..b.ca.bbcc", ('a', 64, 0.66), ('b', 63, 0.44), ('c', 62, 0.34)).Tap(31, 6, 1, "a..b.ca.bb.c|a..b.ca.bbcc", ('a', 64, 0.72), ('b', 63, 0.5), ('c', 62, 0.38)).Play(37, "[E4 Eb4] -*11")
      .Swell((5, 0.45), (11, 0.6), (19, 0.66), (27, 0.85), (31, 0.74), (36, 0.86), (37, 0.9));
    // The key to it all: five strokes and two more.
    tune.Add(new Part("rattle", band.Hands(5000), 12, new Seat(-1.4, 1.7), -47, 0.2) { Role = Role.Beat, Pulse = 0 })
      .Tap(3, 34, 1, "x.x.xx.x.x.x", ('x', 69, 0.5)).Play(37, "A4 -*11").Swell((3, 0.45), (11, 0.6), (27, 0.8), (36, 0.75), (37, 0.85));
    tune.Add(new Part("claps", band.Hands(6000), 12, new Seat(1.4, 1.9), -42, 0.3) { Role = Role.Beat, Pulse = 0 })
      .Tap(19, 8, 1, "...x.....x..", ('x', 39, 0.42)).Tap(27, 4, 1, "...x.....x.x", ('x', 39, 0.55)).Tap(31, 6, 1, "...x.....x..", ('x', 39, 0.5)).Swell((19, 0.5), (27, 0.75), (31, 0.65));
    return tune;
  }
}
