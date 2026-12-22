namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// The main theme, a slow waltz around the table. Its first six notes, <c>F# A B E D B</c>, come back in the rest of the
/// music: stretched on the calm days, bent out of shape in war, out loud after a victory.
/// </summary>
public static class Menu {
  private const string D = "D3 A3 D4 F#4 A4", BM7 = "B2 F#3 A3 D4 F#4", GMAJ7 = "G2 D3 B3 D4 F#4", A = "A2 E3 A3 C#4 E4", D_FS = "F#2 D3 A3 D4 F#4";
  private const string EM7 = "E2 D3 G3 B3 E4", A7 = "A2 E3 G3 C#4 E4", FSM7 = "F#2 E3 A3 C#4 E4", E7 = "E2 D3 G#3 B3 E4", A7SUS = "A2 E3 G3 D4 E4";
  private const string A_CS = "C#3 A3 C#4 E4 A4", GM6 = "G2 D3 Bb3 D4 E4", EM9 = "E2 D3 G3 B3 F#4", DADD9 = "D3 A3 E4 F#4 A4";

  public static Tune Write(Band band) {
    var tune = new Tune("Opening the Box", 100, 3, 44) { Seed = 11, Echo = 1.8 }
      .Harmonize("""
        D | Gmaj7 | D | A7sus4 |
        D | Bm7 | Gmaj7 | A | D/F# | Gmaj7 | Em7 A7 | D |
        D | F#m7 | Bm7 | E7 | Gmaj7 | D/F# | Em7 A7sus4 | D |
        Bm7 | F#m7 | Gmaj7 | D/F# | Bbmaj7 | F/A | Cadd9/G | A7sus4 |
        D | Bm7 | Gmaj7 | A/C# | Bm7 | Gmaj7 | Em7 A7 | D |
        Gmaj7 | Gm6 | D/F# | Bm7 | Em9 | A7sus4 | Dadd9 | A7sus4
        """)
      .Breathe(0.08, 5, 21, 29, 37).Breathe(0.05, 13, 33, 41).Breathe(0.07, 1);

    // The guitar is the table everything else is put on.
    const string calm = "1 3 4 5 4 3 | 1 2 4 5 4 3 | 1 3 5 4 5 3? | 1 2 3 4 5 4";
    tune.Add(new Part("guitar", band.Guitar(0.55), 3, new Seat(-0.75, 1.3), -24.5, 0.19))
      .Pick(1, 2, "1 3 4 5 4 3 | 1 3 4 5 4 3 | 1 2 4 5 4 3 | 1 3 5 4 3 .", $"{D} | {GMAJ7} | {D} | {A7SUS}")
      .Pick(5, 2, calm, $"{D} | {BM7} | {GMAJ7} | {A} | {D_FS} | {GMAJ7}").Pick(11, 2, "1 3 5", $"{EM7} | {A7}").Pick(12, 2, "1 3 4 5 4 2", D)
      .Pick(13, 2, calm, $"{D} | {FSM7} | {BM7} | {E7} | {GMAJ7} | {D_FS}").Pick(19, 2, "1 3 5", $"{EM7} | {A7SUS}").Pick(20, 2, "1 3 4 5 . .", D)
      .Pick(29, 2, calm, $"{D} | {BM7} | {GMAJ7} | {A_CS} | {BM7} | {GMAJ7}").Pick(35, 2, "1 3 5", $"{EM7} | {A7}").Pick(36, 2, "1 3 4 5 4 2", D)
      .Pick(37, 2, "1 3 4 5 4 3 | 1 2 4 5 4 3", $"{GMAJ7} | {GM6} | {D_FS} | {BM7} | {EM9} | {A7SUS} | {DADD9}").Pick(44, 2, "1 3 4 5 4~ 3~", A7SUS)
      .Swell((1, 0.58), (5, 0.56), (13, 0.62), (20, 0.52), (29, 0.68), (36, 0.62), (41, 0.55), (44, 0.52), (45, 0.58));

    tune.Add(new Part("kalimba", band.Kalimba(0.55, Tines("F#4 A4 B4 C#5 D5 E5 F#5 A5")), 3, new Seat(0.65, 1.1), -23.5, 0.26) { Role = Role.Melody })
      .Play(5, "F#4 A4/2 B4/2 E5 | D5*2 B4 | A4*1.5 F#4/2 A4 | E4*2 -")
      .Play(9, "F#4 A4/2 B4/2 E5 | D5 F#5*2 | E5 D5/2 B4/2 C#5 | D5*2 -")
      .Play(14, "- -/2 E5/2? F#5/2? C#5/2?", 0.8).Play(16, "- -/2 B4/2? E5/2? G#5/2?", 0.8).Play(18, "-*2 F#5/2? D5/2?", 0.75).Play(20, "- F#5/2? E5/2? D5/2? A4/2?", 0.8)
      .Play(29, "F#4 A4/2 B4/2 E5 | D5*2 B4").Play(33, "F#5 E5/2 D5/2 B4 | D5*2 F#5 | E5 D5/2 B4/2 C#5 | D5*2 -")
      .Play(39, "- F#5/2? E5/2? A4? | - - B4/2? D5/2?", 0.75).Play(41, "F#4 A4/2 B4/2 E5 | D5*2 -", 0.8).Play(43, "- F#5/2? A5/2? E5? | - - E4/2? A4/2?", 0.75)
      .Swell((5, 0.6), (10, 0.72), (12, 0.6), (29, 0.68), (35, 0.76), (37, 0.6), (44, 0.5));

    // The first time around the harp sings along: the same tune on two instruments that are never quite together.
    tune.Add(new Part("harp tune", band.Harp(), 3, new Seat(0.35, 1.5), -25, 0.32) { Role = Role.Melody })
      .Play(5, "F#4 A4/2 B4/2 E5 | D5*2 B4 | A4*1.5 F#4/2 A4 | E4*2 -").Play(9, "F#4 A4/2 B4/2 E5 | D5 F#5*2 | E5 D5/2 B4/2 C#5 | D5*2 -")
      .Swell((5, 0.62), (10, 0.74), (12, 0.6));

    // What the harp says is what the kalimba leaves unsaid; in the middle part it takes the place of the guitar.
    const string wave = "1 2 3 4 5 4 | 1 3 2 4 5 3";
    tune.Add(new Part("harp", band.Harp(), 3, new Seat(1.2, 1.6), -27, 0.3))
      .Play(1, "- - A4/2? D5/2? | -*3 | - - F#5/2? A5/2? | -*3", 0.8)
      .Play(8, "- C#4/2? E4/2? A4/2? C#5/2?", 0.8).Play(12, "- A3/2? D4/2? F#4/2? A4/2?", 0.8)
      .Pick(21, 2, wave, "B2 F#3 A3 D4 F#4 | F#2 C#3 A3 E4 A4 | G2 D3 B3 D4 F#4 | F#2 D3 A3 D4 F#4")
      .Pick(25, 2, wave, "Bb2 F3 A3 D4 F4 | A2 F3 A3 C4 F4 | G2 E3 C4 D4 G4 | A2 E3 G3 D4 E4")
      .Play(32, "- C#4/2? E4/2? A4/2? E5/2?", 0.85).Play(36, "- A3/2? D4/2? F#4/2? A4/2?", 0.85).Play(43, "- E4/2? F#4/2? A4/2? D5/2?", 0.8)
      .Swell((1, 0.5), (21, 0.58), (25, 0.7), (28, 0.55), (32, 0.6), (44, 0.45));

    tune.Add(new Part("flute", band.Flute(), 3, new Seat(0.25, 2.0), -24.5, 0.46) { Role = Role.Melody })
      .Play(13, "F#4 A4/2 B4/2 E5 | C#5*2 A4 | B4 A4/2 B4/2 D5 | E5*2.5 -/2")
      .Play(17, "B4 D5/2 E5/2 F#5 | A5*2 F#5 | E5 D5/2 E5/2 B4 | D5*2 -")
      .Play(25, "D5*3 | C5*2.5 -/2 | D5*1.5 E5*1.5 | E5*2.5 -/2", 0.7)
      .Play(31, "A4 B4/2 D5/2 F#5 | E5*2 C#5*0.75 -/4").Play(35, "G5 F#5/2 D5/2 E5 | F#5*2.5 -/2", 0.85)
      .Play(37, "- B4 D5 | E5*2 D5 | A4*2.5 -/2", 0.8).Play(42, "- G4 B4 | A4*2.5 -/2", 0.7)
      .Swell((13, 0.55), (18, 0.74), (20, 0.55), (25, 0.45), (28, 0.55), (31, 0.62), (36, 0.62), (43, 0.45));

    tune.Add(new Part("cello", band.Cello(), 3, new Seat(-0.35, 1.7), -23, 0.32) { Role = Role.Melody })
      .Play(21, "- D4 F#4 | E4*1.5 C#4/2 A3 | - B3 D4 | C#4*1.5 A3/2 F#3*0.75 -/4")
      .Play(25, "D4*2 F4 | E4*1.5 D4/2 C4 | D4*1.5 C4/2 G3 | A3*2.5 -/2")
      .Play(33, "D3*2 F#3 | G3*3 | B3*1.5 A3*1.5 | A3*2.5 -/2", 0.6)
      .Swell((21, 0.55), (26, 0.76), (28, 0.55), (33, 0.5), (36, 0.45));

    tune.Add(new Part("bass", band.Bass(), 3, new Seat(-0.15, 1.8), -24, 0.08) { Role = Role.Bass })
      .Play(1, "D2*3 | G1*3 | D2*3 | A1*3", 0.8)
      .Play(5, "D2*3 | B1*2 F#2 | G1*2 B1 | A1*3 | F#1*2 A1 | G1*3 | E2*1.5 A1*1.5 | D2*2 A1")
      .Play(13, "D2*2 F#2 | F#1*2 C#2 | B1*2 F#2 | E2*2 B1 | G1*2 D2 | F#1*2 A1 | E2*1.5 A1*1.5 | D2*3")
      .Play(21, "B1*3 | F#1*3 | G1*3 | F#1*2 F#2 | Bb1*3 | A1*3 | G1*2 C2 | A1*3")
      .Play(29, "D2*2 A1 | B1*2 F#2 | G1*2 D2 | C#2*2 E2 | B1*2 F#2 | G1*2 B1 | E2*1.5 A1*1.5 | D2*2 D2")
      .Play(37, "G1*3 | G1*3 | F#1*3 | B1*3 | E1*3 | A1*3 | D2*3 | A1*2 A1", 0.85)
      .Swell((1, 0.55), (13, 0.62), (21, 0.52), (26, 0.62), (29, 0.68), (37, 0.55), (45, 0.55));

    // Bows from far away, only where the music looks out of the window.
    tune.Add(new Part("strings", band.Strings(), 3, new Seat(1.6, 2.6), -31.5, 0.4) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[F#3 D4]*3 | [F#3 B3]*3 | [F#3 D4]*3 | [G3 D4]*3", 0.8)
      .Play(9, "[A3 D4]*3 | [B3 D4]*3 | [G3 B3]*1.5 [G3 C#4]*1.5 | [F#3 D4]*3", 0.7)
      .Play(21, "[A3 D4]*3 | [A3 C#4]*3 | [B3 D4 F#4]*3 | [A3 F#4]*3 | [A3 D4 F4]*3 | [A3 C4]*3 | [G3 C4 E4]*3 | [G3 D4 E4]*3")
      .Play(29, "[F#3 D4]*3 | [F#3 D4]*3 | [F#3 B3]*3 | [E3 C#4]*3 | [F#3 D4]*3 | [B3 D4 F#4]*3 | [G3 B3]*1.5 [G3 C#4]*1.5 | [F#3 A3 D4]*3", 0.9)
      .Play(37, "[F#3 B3]*3 | [G3 Bb3 E4]*3 | [F#3 D4]*3 | [F#3 A3]*3 | [G3 B3]*3 | [G3 D4]*3 | [F#3 A3 E4]*3 | [G3 D4]*3", 0.8)
      .Swell((1, 0.5), (9, 0.5), (21, 0.5), (26, 0.72), (29, 0.62), (35, 0.72), (38, 0.6), (45, 0.5));

    tune.Add(new Part("shaker", band.Shaker(), 3, new Seat(1.3, 1.7), -40, 0.3) { Role = Role.Beat })
      .Tap(13, 8, 2, "..x.xs|..x.x.", ('x', 82, 0.8), ('s', 82, 0.45)).Tap(29, 8, 2, "..x.xs|..x.x.", ('x', 82, 0.8), ('s', 82, 0.45))
      .Swell((13, 0.5), (16, 0.75), (20, 0.5), (29, 0.6), (33, 0.8), (36, 0.5));
    return tune;
  }

  internal static int[] Tines(string notes) => [.. notes.Split(' ').Select(Notation.Pitch)];
}
