namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// For the days when the fir is on the table: nobody can go home in this weather, and nobody minds. A round dance on a
/// drone, as they were danced around fires when winters were long, until somebody sits down at the piano. Whatever plays is
/// plucked or struck, and most of it is made of wood. It has words too: "Look at it snow, look at it fall, nobody's going
/// anywhere at all". Its first six notes are those of the main theme.
/// </summary>
public static class Snowfall {
  private const string D = "D3 A3 D4 F#4", BM7_D = "D3 A3 B3 F#4", G_D = "D3 G3 B3 D4", A7SUS_D = "D3 G3 A3 E4", BM7 = "B2 F#3 A3 D4", CADD9 = "C3 G3 D4 E4";
  private const string LOOK_WHEEL = $"{D} | {BM7_D} | {G_D} | {A7SUS_D}";
  private const string LOOK_LUTE = "D3 A3 D4 F#4 A4 | B2 F#3 A3 D4 F#4 | G2 D3 G3 B3 D4 | A2 E3 G3 D4 E4";
  // The slide: two chords in each bar, and always one note that goes down by the smallest step there is.
  private const string SLIDE_WHEEL = "D3 G3 B3 D4 | D3 G3 Bb3 D4 | D3 F#3 A3 D4 | D#3 F#3 A3 D#4 | D3 G#3 B3 D4 | C#3 G3 A3 E4";
  private const string SLIDE_LUTE = "G2 D3 B3 D4 | G2 E3 Bb3 D4 | F#2 D3 A3 D4 | B2 A3 D#4 F#4 | E2 D3 G#3 B3 | A2 G3 C#4 E4";

  private const string PATTER = "a..ba...|a..b..b.|a...a.b.|a..b....";

  private const string LOOK_AT_IT_SNOW = "F#4 A4/2? B4/2 E5*2! | D5 B4/2? A4/2 F#4*2 | G4 A4/2? B4/2 D5 B4? | A4*1.5 F#4/2? E4*2";
  // The second voice, a third or so underneath, as people sing in winter.
  private const string LOOK_BELOW = "D4 F#4/2? G4/2 A4*2 | B4 G4/2? F#4/2 D4*2 | E4 F#4/2? G4/2 B4 G4? | E4*1.5 D4/2? B3*2";
  private const string NOBODY_MINDS = "F#4 A4/2? B4/2 E5*2! | F#5 E5/2? D5/2 B4*2 | C5 D5/2? E5/2 D5 C5/2? A4/2 | D5*3 -";
  private const string HAPPILY_SNOWED_IN = "D5/2 C#5/2? B4 D5/2 C5/2? Bb4 | A4*1.5 B4/2? D#5 B4/2 A4/2? | G#4 B4/2 G#4/2? G4 F#4/2? E4/2 | D4*3 -";

  public static Tune Write(Band band) {
    var tune = new Tune("Happily Snowed In", 104, 4, 39) { Seed = 89, Echo = 1.8, Loops = false, Tail = 4, Fermata = 1.2, Lilt = 0.04, Sway = 0.018, Light = 4 }
      .Harmonize("""
        D | Bm7/D |
        D | Bm7/D | G/D | A7sus4/D | D | Bm7 | Cadd9 | D |
        D | Bm7/D | G/D | A7sus4/D | G Gm6 | D/F# B7 | E7 A7 | D |
        Bm | F#m7 | Gmaj7 | D/F# | Em7 | Bm7 | Cadd9 | A7sus4 |
        D | Bm7/D | G/D | A7sus4/D | G Gm6 | D/F# B7 | E7 A7 | Bm7 |
        G Gm6 | D/F# B7 | Cadd9 | D | D6/9
        """)
      .Breathe(0.05, 3, 7, 15, 23, 31).Breathe(0.07, 11, 35).Breathe(0.12, 19, 27).Settle(36, 0.55);

    const string wheel = "1! . 2 3 1 4? 2 3? | 1! 3 2 . 1 3? 2 4 | 1! . 2 4 1 3? 2 . | 1! 3 2 4? 1 . 2 3?";
    tune.Add(new Part("marimba", band.Marimba(), 4, new Seat(-0.75, 1.2), -24, 0.24) { Pulse = 0.14, Freedom = 1.3 })
      .Pick(1, 2, "1! . 2 3 1 . 2 3? | 1! 3 2 4 1 3 2 3?", $"{D} | {BM7_D}")
      .Pick(3, 2, wheel, $"{LOOK_WHEEL} | {D} | {BM7} | {CADD9} | {D}")
      .Pick(11, 2, wheel, LOOK_WHEEL).Pick(15, 2, "1 . 3? 2 | 1 3? . 4?", SLIDE_WHEEL).Pick(18, 2, "1 3 2 4? 3 2 1? .", D)
      .Pick(19, 2, "1 . . 3? . 2? . . | 1 . . 2? . 3? . 4?", "B2 F#3 B3 D4 | F#2 C#3 A3 C#4 | G2 D3 B3 D4 | F#2 D3 A3 D4 | E2 B2 G3 B3 | B2 F#3 A3 D4 | C3 G3 C4 E4").Pick(26, 2, "1 . 2 . 3? . 2 3?", "A2 G3 D4 E4")
      .Pick(27, 2, wheel, LOOK_WHEEL).Pick(31, 2, "1! 3 2 4? | 1 3 2 3?", SLIDE_WHEEL).Pick(34, 2, "1! 3 2 4 1 3 2 3?", BM7)
      .Pick(35, 2, "1! 3 2 4? | 1 3 2 3?", "D3 G3 B3 D4 | D3 G3 Bb3 D4 | D3 F#3 A3 D4 | D#3 F#3 A3 D#4").Pick(37, 2, "1! 3 2 4 1 3 2 3?", $"{CADD9} | {D}").Play(39, "[D3 A3 D4]*4", 0.95)
      .Swell((1, 0.6), (3, 0.52), (11, 0.5), (15, 0.44), (18, 0.46), (19, 0.38), (26, 0.46), (27, 0.54), (31, 0.6), (34, 0.66), (35, 0.58), (40, 0.5));

    // The same tune on two instruments that are never quite together, as in the main theme.
    tune.Add(new Part("kalimba", band.Kalimba(0.6, Menu.Tines("F#4 A4 B4 C5 D5 E5 F#5")), 4, new Seat(0.6, 1.1), -22, 0.26) { Role = Role.Melody, Freedom = 1.2 })
      .Play(3, LOOK_AT_IT_SNOW).Play(7, NOBODY_MINDS)
      .Play(11, LOOK_AT_IT_SNOW).Play(18, "- A4/2? D5/2? F#5? -", 0.75)
      .Play(27, LOOK_AT_IT_SNOW).Play(34, "- F#4/2? B4/2? D5/2? F#5*1.5?", 0.75).Play(37, "C5 D5/2? E5/2 D5 C5/2? A4/2 | D5*4", 0.9)
      .Swell((3, 0.62), (7, 0.74), (10, 0.6), (11, 0.64), (14.5, 0.58), (18, 0.52), (27, 0.68), (30.5, 0.62), (34, 0.56), (37, 0.62), (40, 0.5));
    tune.Add(new Part("harp tune", band.Harp(), 4, new Seat(0.3, 1.45), -24.5, 0.3) { Role = Role.Melody, Freedom = 1.2 })
      .Play(3, LOOK_AT_IT_SNOW).Play(7, NOBODY_MINDS)
      .Play(11, LOOK_BELOW, 0.9).Play(27, LOOK_BELOW).Play(37, "C5 D5/2? E5/2 D5 C5/2? A4/2 | D5*4", 0.9)
      .Swell((3, 0.62), (7, 0.74), (10, 0.6), (11, 0.6), (15, 0.52), (27, 0.62), (31, 0.52), (37, 0.6), (39, 0.5));
    // A tune that moves by the smallest steps is not for tines and strings, which go on ringing: a second marimba takes it over,
    // together with the piano, and is already there when the time comes.
    tune.Add(new Part("marimba tune", band.Marimba(), 4, new Seat(0.1, 1.25), -22.5, 0.26) { Role = Role.Melody, Pulse = 0.08, Freedom = 1.4 })
      .Play(13, "G4 A4/2? B4/2 D5 B4? | A4*1.5 F#4/2? E4*2", 0.75).Play(15, HAPPILY_SNOWED_IN)
      .Play(29, "G4 A4/2? B4/2 D5 B4? | A4*1.5 F#4/2? E4*2", 0.8).Play(31, HAPPILY_SNOWED_IN)
      .Play(35, "D5/2 C#5/2? B4 D5/2 C5/2? Bb4 | A4*1.5 B4/2? D#5 B4/2 A4/2? | C5 D5/2? E5/2 D5 C5/2? A4/2 | D4*4", 0.9)
      .Swell((13, 0.46), (15, 0.62), (16.6, 0.7), (18, 0.54), (29, 0.5), (31, 0.66), (32.6, 0.76), (34, 0.56), (35, 0.6), (39, 0.5));

    tune.Add(new Part("piano", band.Piano(), 4, new Seat(0.4, 1.35), -22.5, 0.3) { Role = Role.Melody, Players = 2, IsWide = true, Pedal = 0.4, Pulse = 0.08, Freedom = 1.6, Under = 0.7 })
      .Play(12, "-*2 -/2 F#5/2? D5/2? B4/2?", 0.75).Play(13, "G4 A4/2? B4/2 D5 B4? | A4*1.5 F#4/2? E4*2", 0.7).Play(15, HAPPILY_SNOWED_IN)
      // It looks out of the window while the dance stops for a moment.
      .Play(18, "-*3 B4/2? C#5/2?", 0.85).Play(19, "D5*2.5 C#5/2? D5/2 E5/2? | E5*1.5 C#5/2? A4*2 | B4*2.5 A4/2? B4/2 C#5/2? | D5*2.5 -*1.5")
      .Play(23, "G4 B4/2? E5/2 G5*1.5 F#5/2? | F#5*1.5 E5/2? D5 B4? | C5 E5/2? D5/2 C5 B4/2? C5/2 | D5*2 -/2 E4/2? F#4/2? A4/2?", 0.95)
      .Play(28, "-*2 -/2 F#5/2? D5/2? B4/2?", 0.8).Play(29, "G4 A4/2? B4/2 D5 B4? | A4*1.5 F#4/2? E4*2", 0.75).Play(31, HAPPILY_SNOWED_IN)
      .Play(35, "D4/2 C#4/2? B3 D4/2 C4/2? Bb3 | A3*1.5 B3/2? D#4 B3/2 A3/2? | -*2 -/2 E5/2? G5/2? E5/2? | -*2 -/2 A4/2? B4/2? E5/2? | [A4 D5 F#5]*4", 0.8)
      .Swell((12, 0.42), (13, 0.4), (15, 0.48), (16.6, 0.52), (18, 0.44), (19, 0.47), (24.3, 0.5), (26, 0.45), (28, 0.44), (31, 0.48), (32.6, 0.53), (34, 0.46), (40, 0.44));
    tune.Add(new Part("piano, left hand", band.Piano(), 4, new Seat(0.4, 1.35), -29.5, 0.3) { Players = 2, IsWide = true, Pedal = 0.4, Freedom = 1.3 })
      .Play(15, "[G3 B3]*2 [G3 Bb3]*2 | [F#3 A3]*2 [F#3 D#4]*2 | [E3 B3]*2 [G3 C#4]*2 | [F#3 A3]*3 -", 0.9)
      .Play(19, "[F#3 B3]*4 | [E3 A3]*4 | [F#3 B3]*4 | [F#3 A3]*4", 0.7).Play(23, "[G3 B3]*4 | [F#3 A3]*4 | [G3 C4]*4 | [G3 D4]*4", 0.85)
      .Play(31, "[G3 B3]*2 [G3 Bb3]*2 | [F#3 A3]*2 [F#3 D#4]*2 | [E3 B3]*2 [G3 C#4]*2 | [F#3 A3]*4")
      .Play(35, "[G3 B3]*2 [G3 Bb3]*2 | [F#3 A3]*2 [F#3 D#4]*2 | [G3 C4]*4 | [F#3 A3]*4 | [F#3 A3]*4", 0.8)
      .Swell((11, 0.5), (18, 0.48), (23, 0.5), (27, 0.56), (34, 0.5), (40, 0.44));

    tune.Add(new Part("guitar", band.Guitar(0.4), 4, new Seat(-1.15, 1.35), -25.5, 0.22) { Pulse = 0.14, Roll = 2, Freedom = 1.2 })
      .Pick(1, 2, "5! . 4? . 3 . 4? .", "D3 A3 E4 F#4 A4 | D3 B3 D4 F#4 B4")
      .Pick(11, 2, "1 . 345? . 2 . 345? 4? | 1 . 345? . 2 4? 345? .", LOOK_LUTE).Pick(15, 2, "1 . 34? . | 1 . 34? 2?", SLIDE_LUTE).Pick(18, 2, "1 . 345? . 2 3 4? 3?", "D3 A3 D4 F#4 A4")
      .Pick(19, 2, "1 3 4 5 2 4 3? 4 | 1 3 5 4 2 3 4? 3", "B2 F#3 B3 D4 F#4 | F#2 C#3 A3 C#4 E4 | G2 D3 B3 D4 F#4 | F#2 D3 A3 D4 F#4 | E2 B2 G3 B3 E4 | B2 F#3 A3 D4 F#4 | C3 G3 D4 E4 G4").Pick(26, 2, "1 2 3 4 5 4 5 .", "A2 E3 G3 D4 E4")
      .Pick(27, 2, "1 . 345? . 2 . 345? 4? | 1 . 345? . 2 4? 345? .", LOOK_LUTE).Pick(31, 2, "1 . 34? . | 1 . 34? 2?", SLIDE_LUTE).Pick(34, 2, "1 . 345? . 2 . 345? .", "B2 F#3 A3 D4 F#4")
      .Pick(35, 2, "1 . 34? .", "G2 D3 B3 D4 | G2 E3 Bb3 D4 | F#2 D3 A3 D4 | B2 A3 D#4 F#4").Pick(37, 2, "1 . 345? . 2 . 345? .", "C3 G3 D4 E4 G4 | D3 A3 D4 F#4 A4").Play(39, "[D3 A3 D4 F#4 A4]*4", 0.95)
      .Swell((1, 0.62), (3, 0.5), (11, 0.55), (19, 0.58), (24.5, 0.68), (27, 0.6), (34, 0.64), (40, 0.5));
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(-0.1, 1.75), -22.5, 0.08) { Role = Role.Bass, Pulse = 0.14 })
      .Play(1, "D2*1.5 D2/2? A1*2 | D2*1.5 D2/2? A1*2", 0.9)
      .Play(3, "D2*1.5 D2/2? A1*2 | D2*1.5 D2/2? B1*2 | D2*1.5 D2/2? G1*2 | D2*1.5 D2/2? A1*2 | D2*1.5 D2/2? A1*2 | B1*1.5 B1/2? F#2*2 | C2*1.5 C2/2? G1*2 | D2*1.5 A1/2? D2*2")
      .Play(11, "D2*1.5 D2/2? A1*1.5 A1/2? | D2*1.5 D2/2? B1*1.5 B1/2? | D2*1.5 D2/2? G1*1.5 G1/2? | D2*1.5 D2/2? A1*1.5 A1/2? | G1*1.5 G1/2? G1*1.5 G1/2? | F#1*1.5 F#1/2? B1*1.5 B1/2? | E1*1.5 E1/2? A1*1.5 A1/2? | D2*1.5 A1/2? D2 A1?")
      .Play(19, "B1*3 F#1? | F#1*3 A1? | G1*3 D2? | F#1*3 F#1? | E1*3 B1? | B1*3 B1? | C2*3 G1? | A1*3 -", 0.9)
      .Play(27, "D2*1.5 D2/2? A1*1.5 A1/2? | D2*1.5 D2/2? B1*1.5 B1/2? | D2*1.5 D2/2? G1*1.5 G1/2? | D2*1.5 D2/2? A1*1.5 A1/2? | G1*1.5 G1/2? G1*1.5 G1/2? | F#1*1.5 F#1/2? B1*1.5 B1/2? | E1*1.5 E1/2? A1*1.5 A1/2? | B1*1.5 F#1/2? B1*2")
      .Play(35, "G1*2 G1*2 | F#1*2 B1*2 | C2*1.5 C2/2? G1*2 | D2*1.5 A1/2? D2*2 | D2*4", 0.95)
      .Swell((1, 0.6), (3, 0.58), (11, 0.6), (19, 0.54), (24.5, 0.64), (27, 0.66), (34, 0.64), (35, 0.58), (40, 0.5));

    // Snow against the window, when the dance stops for a moment.
    tune.Add(new Part("harp", band.Harp(), 4, new Seat(1.2, 1.6), -28, 0.32) { Freedom = 1.2 })
      .Pick(19, 2, ". . 5 . 4? 3 . 2? | . 5 . 4? . 3 2? .", "B3 D4 F#4 B4 F#5 | A3 C#4 E4 A4 E5 | B3 D4 F#4 B4 F#5 | A3 D4 F#4 A4 D5").Play(26, "-*2 A3/2? D4/2? E4/2? G4/2?", 0.9)
      .Swell((19, 0.55), (23, 0.55), (27, 0.55));
    tune.Add(new Part("hands", band.Hands(), 4, new Seat(0.95, 1.75), -34, 0.3) { Role = Role.Beat })
      .Tap(1, 2, 2, "a..ba.b.", ('a', 64, 0.6), ('b', 63, 0.36)).Tap(3, 8, 2, PATTER, ('a', 64, 0.55), ('b', 63, 0.34))
      .Tap(11, 7, 2, PATTER, ('a', 64, 0.52), ('b', 63, 0.32)).Tap(18, 1, 2, "a..ba...", ('a', 64, 0.55), ('b', 63, 0.36))
      .Tap(26, 1, 2, "....a.bb", ('a', 64, 0.5), ('b', 63, 0.4)).Tap(27, 8, 2, PATTER, ('a', 64, 0.62), ('b', 63, 0.4)).Tap(35, 4, 2, "a..ba.b.|a..b....", ('a', 64, 0.55), ('b', 63, 0.34)).Play(39, "E4 -*3", 0.6)
      .Swell((1, 0.6), (3, 0.54), (11, 0.54), (18, 0.52), (26, 0.55), (27, 0.64), (33, 0.76), (35, 0.6), (40, 0.55));
    // They lead the way in; from there on they only say where a phrase begins, until there is something to celebrate.
    tune.Add(new Part("sleigh bells", band.Hands(), 4, new Seat(-0.4, 2.0), -41, 0.3) { Role = Role.Beat, Pulse = 0 })
      .Tap(1, 2, 2, "x.s.x.ss", ('x', 83, 0.5), ('s', 83, 0.3)).Play(3, "B5 -*3", 0.5).Play(11, "B5 -*3", 0.4)
      .Play(26, "-*3 B5/2? B5/2?", 0.4).Play(27, "B5 -*3", 0.5).Play(29, "B5 -*3", 0.42).Play(31, "B5 - B5? - | B5 - B5? B5/2? B5/2? | B5 - B5? - | B5 -*3", 0.46).Play(37, "B5 -*3", 0.4).Play(39, "B5 -*3", 0.6)
      .Swell((1, 0.74), (3, 0.62), (27, 0.62), (33.8, 0.7), (35, 0.6), (40, 0.6));
    return tune;
  }
}
