namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// The second of the calm pieces: a guitar, a flute and a cello late in the evening, telling the same story in turns. The
/// mode is dorian, minor with one note that looks up, and that note, C sharp, is where the melody likes to stop.
/// </summary>
public static class Campfire {
  private const string EM7 = "E2 B2 D3 G3 B3 E4", A_E = "E2 A2 E3 A3 C#4 E4", A = "A2 E3 A3 C#4 E4", G = "G2 D3 G3 B3 D4 G4";
  private const string D_FS = "F#2 D3 A3 D4 F#4", BM7 = "B2 F#3 A3 D4 F#4", CMAJ7 = "C3 E3 G3 B3 E4", G_B = "B2 D3 G3 B3 D4";
  private const string A7SUS = "A2 E3 G3 D4 E4", A_CS = "C#3 E3 A3 C#4 E4", AM7 = "A2 E3 G3 C4 E4", B7SUS = "B2 F#3 A3 E4 F#4";

  public static Tune Write(Band band) {
    var tune = new Tune("Firewood", 80, 4, 33) { Seed = 37, Echo = 1.9, Loops = false, Tail = 4.8, Fermata = 1.8 }
      .Harmonize("""
        Em7 | A/E |
        Em7 | A | Em7 | A | G | D/F# | Em7 | Bm7 |
        Em7 | A | G | D/F# | Cmaj7 | G/B | A7sus4 | Em7 |
        G | D/F# | A/C# | Em7 | G/B | Cmaj7 | Am7 | B7sus4 |
        Em7 | A | G | D/F# |
        Em7 | A/E | Em9
        """)
      .Breathe(0.08, 3, 19, 27).Breathe(0.05, 11).Settle(29, 0.55);

    const string walk = "1 4 3 5 2 4 3 5? | 1 3 4 5 2 5 4? 3 | 1 4 3 5 2 3 5 4? | 1 3 5 4 2 4 3 .";
    tune.Add(new Part("guitar", band.Guitar(0.5), 4, new Seat(-0.6, 1.1), -23.5, 0.19) { Pulse = 0.15, Roll = 3 })
      .Pick(1, 2, "1 3 4 5 6 5 4 3? | 1 3 4 5 6 5 4 .", $"{EM7} | {A_E}")
      .Pick(3, 2, walk, $"{EM7} | {A} | {EM7} | {A} | {G} | {D_FS} | {EM7} | {BM7}")
      .Pick(11, 2, walk, $"{EM7} | {A} | {G} | {D_FS} | {CMAJ7} | {G_B} | {A7SUS}").Pick(18, 2, "1 3 4 5 6 . 5 .", EM7)
      .Pick(19, 2, "1 . 3 . 2 . 4 3? | 1 . 3 . 2 . 4 .", $"{G} | {D_FS} | {A_CS} | {EM7} | {G_B} | {CMAJ7} | {AM7} | {B7SUS}", 0.8)
      .Pick(27, 2, walk, $"{EM7} | {A} | {G} | {D_FS}")
      .Pick(31, 2, "1 3 4 5 6 5 4 3? | 1 3 4 5 6 . 5 .", $"{EM7} | {A_E}").Play(33, "[E2 B2 G3 B3 D4 F#4]*4", 0.85)
      .Swell((1, 0.6), (3, 0.58), (11, 0.64), (17, 0.7), (19, 0.52), (27, 0.68), (31, 0.55), (34, 0.5));

    tune.Add(new Part("flute", band.Flute(), 4, new Seat(0.45, 1.8), -24, 0.46) { Role = Role.Melody })
      .Play(3, "- B4 D5 E5 | C#5*2.5 -/2 B4 | - G4 A4 B4 | A4*3 -")
      .Play(7, "- B4 D5 G5 | F#5*1.5 E5/2 D5*2 | E5*1.5 D5/2 B4 A4 | B4*3 -")
      .Play(12, "-*2 -/2 E5/2 C#5 | B4*3 - | -*2 D5 A4 | B4*3 - | -*2 G5/2 F#5/2 D5 | E5*2 D5*2 | B4*3 -", 0.72)
      .Play(22, "-*2 -/2 B4/2 E5 | D5*3 -", 0.65).Play(25, "- A4 C5 E5 | F#5*2 E5*1.5 -/2", 0.7)
      .Play(27, "B4 D5/2 E5/2 A5*2 | G5*1.5 E5/2 C#5*2 | B4 D5/2 E5/2 G5*1.5 F#5/2 | F#5*1.5 E5/2 A4*1.5 -/2")
      .Play(31, "B4*3 - | -*2 C#5/2 E5/2 C#5 | B4*3.5 -/2", 0.72)
      .Swell((3, 0.54), (8, 0.68), (10, 0.52), (12, 0.5), (18, 0.5), (22, 0.5), (26, 0.6), (27, 0.68), (30, 0.58), (31, 0.46), (34, 0.38));

    tune.Add(new Part("cello", band.Cello(), 4, new Seat(-0.25, 1.6), -22.5, 0.32) { Role = Role.Melody })
      .Play(11, "-/2 B3/2 D4 E4*1.5 F#4/2 | C#4*2.5 -/2 D4/2 E4/2 | G4*1.5 F#4/2 E4 D4 | F#4*1.5 E4/2 A3*1.5 -/2")
      .Play(15, "-/2 G3/2 B3 E4*1.5 F#4/2 | G4*1.5 F#4/2 D4*2 | E4*1.5 D4/2 B3 A3 | B3*3 -")
      .Play(19, "G3*3 B3 | A3*3 F#3 | E3*2 A3*2 | G3*3 - | G3*2 D4*2 | E4*3 D4 | C4*2 A3*2 | F#3*2 B3*1.5 -/2", 0.7)
      .Play(27, "E3*2 G3*2 | A3*2 E3*1.5 -/2 | D3*2 G3*2 | F#3*2 D3*1.5 -/2 | E3*3 - | E3*2 A3*2 | G3*3.5 -/2", 0.72)
      .Swell((11, 0.56), (13, 0.7), (16, 0.76), (18, 0.55), (19, 0.5), (24, 0.68), (27, 0.55), (30, 0.6), (34, 0.42));

    tune.Add(new Part("second guitar", band.Guitar(0.35), 4, new Seat(0.7, 1.3), -23, 0.24) { Role = Role.Melody, Pulse = 0.06 })
      .Play(18, "-*3 -/2 D5/2")
      .Play(19, "B4*1.5 D5/2 G5*2 | F#5*1.5 D5/2 A4*2 | C#5*1.5 E5/2 A5*1.5 G5/2 | E5*2 -*2")
      .Play(23, "D5*1.5 G5/2 B5*1.5 A5/2 | G5*1.5 E5/2 B4*2 | C5/2 E5/2 A5 G5*1.5 E5/2 | [B4 F#5]*2 [A4 E5]*2")
      .Swell((18, 0.55), (21, 0.7), (23, 0.72), (26, 0.6));

    tune.Add(new Part("harp", band.Harp(), 4, new Seat(1.25, 1.7), -27.5, 0.32))
      .Play(10, "-*2 F#4/2? A4/2? D5/2? F#5/2?", 0.8).Play(18, "-*2 G3/2? B3/2? D4/2? G4/2?", 0.8)
      .Pick(19, 2, "1 2 3 4 5 4 3 2 | 1 3 2 4 3 5 4 .", "G2 D3 G3 B3 D4 | F#2 D3 A3 D4 F#4 | C#3 E3 A3 C#4 E4 | E2 B2 G3 B3 D4 | B2 D3 G3 B3 D4 | C3 G3 B3 E4 G4 | A2 E3 G3 C4 E4 | B2 F#3 A3 E4 F#4")
      .Play(30, "-*2 A3/2? D4/2? F#4/2? A4/2?", 0.8).Play(33, "E3/4 B3/4 D4/4 F#4/4 G4/4 B4/4 D5/4 F#5*2.25", 0.8)
      .Swell((10, 0.5), (19, 0.52), (24, 0.7), (26, 0.58), (34, 0.48));

    tune.Add(new Part("bass", band.Bass(), 4, new Seat(-0.1, 1.8), -24.5, 0.08) { Role = Role.Bass })
      .Play(3, "E2*4 | A1*4 | E2*4 | A1*3 E2 | G1*3 B1 | F#1*3 A1 | E2*4 | B1*4", 0.85)
      .Play(11, "E2*3 B1 | A1*3 E2 | G1*3 B1 | F#1*3 A1 | C2*3 G1 | B1*3 D2 | A1*2 A1 B1 | E2*4")
      .Play(19, "G1*3 D2 | F#1*3 A1 | C#2*3 A1 | E2*3 E2 | B1*3 D2 | C2*3 G1 | A1*3 E2 | B1*4")
      .Play(27, "E2*3 B1 | A1*3 E2 | G1*3 B1 | F#1*3 A1 | E2*4 | E2*4 | E1*4")
      .Swell((3, 0.5), (11, 0.55), (17, 0.64), (19, 0.55), (25, 0.65), (27, 0.62), (34, 0.45));

    tune.Add(new Part("strings", band.Strings(), 4, new Seat(1.6, 2.6), -32, 0.4) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[E3 B3]*4 | [E3 A3]*4", 0.7)
      .Play(11, "[G3 B3]*4 | [A3 C#4]*4 | [G3 B3]*4 | [A3 D4]*4 | [G3 B3]*4 | [G3 B3 D4]*4 | [G3 D4]*4 | [G3 B3]*4", 0.8)
      .Play(19, "[G3 B3 D4]*4 | [F#3 A3 D4]*4 | [E3 A3 C#4]*4 | [E3 G3 B3]*4 | [D3 G3 B3]*4 | [E3 G3 B3]*4 | [E3 G3 C4]*4 | [F#3 A3 E4]*4")
      .Play(27, "[G3 B3]*4 | [A3 C#4]*4 | [G3 B3]*4 | [F#3 A3]*4 | [G3 B3]*4 | [A3 C#4]*4 | [G3 B3 F#4]*4", 0.85)
      .Swell((1, 0.4), (11, 0.45), (17, 0.55), (19, 0.52), (25, 0.74), (27, 0.6), (31, 0.5), (34, 0.42));

    tune.Add(new Part("hands", band.Hands(), 4, new Seat(0.95, 1.8), -35, 0.28) { Role = Role.Beat })
      .Tap(11, 7, 2, "a.....b.|a..c....", ('a', 64, 0.55), ('b', 63, 0.34), ('c', 62, 0.36))
      .Tap(19, 7, 2, "a.....b.|a..c..b.", ('a', 64, 0.55), ('b', 63, 0.34), ('c', 62, 0.36)).Tap(27, 4, 2, "a.....b.|a..c....", ('a', 64, 0.55), ('b', 63, 0.34), ('c', 62, 0.36))
      .Swell((11, 0.5), (16, 0.7), (19, 0.6), (25, 0.78), (30, 0.5));
    return tune;
  }
}
