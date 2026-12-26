namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Elyrion: seven steps in a bar, and behind the last of them a corner that wasn't there before. The tune always climbs the same
/// two steps, but the third is never the color it was the last time. It sings on small bells, and it's all very graceful,
/// until somebody forgets about their antlers and the door frame.
/// </summary>
public static class Elyrion {
  // Two, two and three.
  private const string RAINBOW = "A4 D5 F#5*2! E5*3 | A4 D5 F5*2! E5*3 | A4 D5 F#5*2! A5*3 | G5*2 F#5 E5 D5*3 | B4 E5 G5*2! F#5*3 | B4 E5 G5*2 E5*3";
  // With a few more colors in it.
  private const string DOUBLE_RAINBOW = "A4 D5 F#5! G5/2? F#5/2 E5 D5? E5 | A4 D5 F5! G5/2? F5/2 E5 D5? E5 | A4 D5 F#5! G5/2? F#5/2 A5*3 | G5 A5/2? G5/2 F#5 E5 D5 E5? F#5 | B4 E5 G5! A5/2? G5/2 F#5 E5? F#5 | B4 E5 G5*2 E5*3";
  private const string TO_BE_CONTINUED = "A4 B4 D5*2! E5*3 | E5*6 -", HOME = "A4 C#5 E5*2! G5*3 | F#5*6 -";
  private const string D = "D3 A3 D4 F#4 A4", BB = "Bb2 F3 D4 F4 A4", G = "G2 D3 G3 B3 D4", EM = "E3 B3 D4 G4 B4", C = "C3 G3 B3 E4 G4", A7SUS = "A2 E3 G3 D4 E4", A7 = "A2 E3 G3 C#4 E4", C_ = "C3 G3 C4 E4 G4", FS = "F#2 D3 A3 D4 F#4";
  // An octave higher, where a music box lives, and out of the way of the tune.
  private const string BELLS = "D4 A4 D5 F#5 A5 | Bb3 F4 A4 D5 A5 | D4 A4 D5 F#5 A5 | G3 D4 G4 B4 D5 | E4 B4 D5 E5 B5 | C4 G4 B4 E5 G5 | A3 E4 G4 C#5 E5 | D4 A4 D5 F#5 A5";
  private const string CORNERS = $"{D} | {BB} | {D} | {G} | {EM} | {C}", GLADE = $"{BB} | {C_} | {D} | {FS} | {BB} | {C_} | {EM} | {A7SUS}";

  public static Tune Write(Band band) {
    var tune = new Tune("Antlers in the Way", 226, 7, 48) { Seed = 114, Echo = 2.6, Loops = false, Tail = 2.8, Fermata = 1, Lilt = 0, Groups = [2, 2, 3], Sway = 0.018, Even = 0.4, Human = 1.25 }
      .Harmonize("""
        D | Bbmaj7 |
        D | Bbmaj7 | D | G | Em7 | Cmaj7 | A7sus4 | A7sus4 |
        D | Bbmaj7 | D | G | Em7 | Cmaj7 | A7 | D |
        Bbmaj7 | C | D | D/F# | Bbmaj7 | C | Em7 | A7sus4 |
        Bbmaj7 | C | A7sus4 | A7sus4 | Bbmaj7 | C | A7sus4 | A7sus4 |
        D | Bbmaj7 | D | G | Em7 | Cmaj7 | A7 | D |
        Bbmaj7 | C | D | Bbmaj7 | A7sus4 | D
        """)
      .Breathe(0.05, 11, 19).Breathe(0.10, 27).Breathe(0.25, 35).Breathe(0.10, 43).Settle(45, 0.5);

    tune.Add(new Part("celesta", band.Celesta(), 7, new Seat(0.3, 1.1), -21, 0.36) { Role = Role.Melody, Freedom = 1.25, Pulse = 0.08, Grace = 0.05 })
      .Play(3, RAINBOW).Play(9, TO_BE_CONTINUED).Play(11, RAINBOW).Play(17, HOME)
      .Play(19, "D5*2 F5*2 A5*3 | G5*2 E5*2 C5*3 | F#5*2 A5*2 D6*3 | A5*2 F#5*2 D5*3 | D5*2 F5*2 A5*3 | G5*2 E5*2 C5*3 | B4*2 D5*2 G5*3 | (F#5)E5*4 D5*2.5 -/2", 0.85)
      // First try. Second try, with the head down.
      .Play(27, "D5*2 F5*2 A5 Bb5 A5 | G5*2 C6*2 B5 A5 G5 | -*2 E5? D5? A4*2.5? -/2 | A4? B4? D5*2? E5*2.5? -/2 | D5*2 F5*2 A5 Bb5 A5 | G5*2 E5*2 C5 D5 E5 | G4*2? A4*2? D5*2? - | A4 B4 C#5 D5 E5 F#5 G5")
      .Play(35, DOUBLE_RAINBOW).Play(41, HOME)
      .Play(43, "D5*2 F5*2 A5*3 | G5*2 E5*2 C5*3 | D5*2 E5 F#5 A5*3 | F5*2 D5 Bb4 A4*3 | A4 B4 D5 E5 D5*2 - | [D5 F#5 A5]*7", 0.85)
      .Swell((3, 0.6), (8, 0.74), (10, 0.58), (11, 0.66), (16, 0.8), (18, 0.6), (19, 0.62), (25, 0.72), (27, 0.72), (28.6, 0.92), (31, 0.6), (33, 0.5), (34.8, 0.75), (35, 0.78), (40, 0.92), (43, 0.66), (49, 0.5));
    tune.Add(new Part("music box", band.MusicBox(), 7, new Seat(-0.8, 1.2), -25.5, 0.36) { Pulse = 0.06, Freedom = 1.1 })
      .Pick(1, 1, "3 5 4 5 3 4 5", "D4 A4 D5 F#5 A5 | Bb3 F4 A4 D5 A5").Pick(11, 1, "3 5 4 5 3 4 5 | 4 5 3 5 4 5 3", BELLS)
      .Play(29, "A5*3? E5*2? D5*2? | -*3 A5? E5? D5*2?", 0.9).Pick(43, 1, "3 5 4 5 3 4 5", "Bb3 F4 A4 D5 A5 | C4 G4 C5 E5 G5 | D4 A4 D5 F#5 A5 | Bb3 F4 A4 D5 A5")
      .Swell((1, 0.66), (3, 0.5), (11, 0.55), (18, 0.55), (35, 0.62), (42, 0.6), (47, 0.42));

    tune.Add(new Part("harp", band.Harp(), 7, new Seat(0.95, 1.4), -26, 0.34) { Pulse = 0.16, Freedom = 1.1, Roll = 2 })
      .Pick(3, 1, "1 3 4 3 2 4 5 | 1 3 4 5 4 3 4", $"{CORNERS} | {A7SUS} | {A7SUS}").Pick(11, 1, "1 3 4 3 2 4 5 | 1 3 4 5 4 3 4", $"{CORNERS} | {A7} | {D}")
      .Pick(19, 1, "1 2 3 4 5 4 3", GLADE).Pick(27, 1, "1 2 3 4 5 4 3", $"{BB} | {C_}").Pick(31, 1, "1 2 3 4 5 4 3", $"{BB} | {C_}").Play(34, "A2 E3 G3 C#4 E4 G4 A4", 0.9)
      .Pick(35, 1, "1 3 4 3 2 4 5 | 1 3 4 5 4 3 4", $"{CORNERS} | {A7} | {D}").Pick(43, 1, "1 2 3 4 5 4 3", $"{BB} | {C_} | {D} | {BB}").Play(47, "[A2 E3 G3 D4 E4]*7 | [D3 A3 D4 F#4 A4 D5]*7", 0.85)
      .Swell((3, 0.5), (11, 0.55), (19, 0.62), (28, 0.8), (31, 0.6), (35, 0.66), (40, 0.74), (43, 0.56), (49, 0.45));
    // Wood under all that glass.
    tune.Add(new Part("guitar", band.Guitar(0.5), 7, new Seat(-0.5, 1.2), -24, 0.22) { Pulse = 0.22, Roll = 2.4 })
      .Pick(11, 1, "1 . 345? . 2 . 345?", $"{CORNERS} | {A7} | {D}").Pick(19, 1, "1 3 4 5 2 4 3", GLADE).Pick(27, 1, "1 3 4 5 2 4 3", $"{BB} | {C_}").Pick(29, 1, "1 . 345? . 2 . 345? | 1 . 345? . 2 3 4", $"{A7SUS} | {A7SUS}").Pick(31, 1, "1 3 4 5 2 4 3", $"{BB} | {C_} | {A7SUS} | {A7}")
      .Pick(35, 1, "1 . 345? 45? 2 . 345?", $"{CORNERS} | {A7} | {D}").Pick(43, 1, "1 3 4 5 2 4 3", $"{BB} | {C_} | {D} | {BB} | {A7SUS}").Play(48, "[D3 A3 D4 F#4 A4]*7", 0.85)
      .Swell((11, 0.56), (16, 0.66), (19, 0.58), (28, 0.72), (31, 0.54), (35, 0.66), (40, 0.74), (43, 0.56), (49, 0.45));
    tune.Add(new Part("choir", band.Choir(2400), 7, new Seat(-1.2, 2.7), -31, 0.52) { Players = 2, Pulse = 0, Holds = true })
      .Play(9, "[G3 D4 E4]*7 | [G3 D4 E4]*6 -", 0.7).Play(11, "[A3 D4 F#4]*7 | [A3 D4 F4]*7 | [A3 D4 F#4]*7 | [G3 B3 D4]*7 | [G3 B3 E4]*7 | [G3 B3 E4]*7 | [G3 A3 C#4]*7 | [F#3 A3 D4]*6 -", 0.7)
      .Play(23, "[Bb3 D4 F4]*7 | [C4 E4 G4]*7 | [B3 D4 G4]*7 | [A3 D4 E4]*6 - | [Bb3 D4 F4]*7 | [C4 E4 G4]*6 -", 0.9)
      .Play(35, "[A3 D4 F#4]*7 | [A3 D4 F4]*7 | [A3 D4 F#4]*7 | [G3 B3 D4]*7 | [G3 B3 E4]*7 | [G3 B3 E4]*7 | [G3 A3 C#4]*7 | [F#3 A3 D4]*6 -", 0.85).Play(43, "[Bb3 D4 F4]*7 | [C4 E4 G4]*7 | [A3 D4 F#4]*7 | [Bb3 D4 F4]*7 | [G3 D4 E4]*6 -", 0.8)
      .Swell((9, 0.4), (11, 0.42), (16, 0.55), (18, 0.42), (23, 0.4), (26, 0.55), (29, 0.72), (35, 0.6), (40, 0.74), (43, 0.55), (49, 0.38));
    tune.Add(new Part("flute", band.Flute(), 7, new Seat(0.6, 2.0), -25, 0.46) { Role = Role.Melody, Freedom = 1.2, Pulse = 0.04 })
      .Play(19, "-*7 | -*4 C5 D5 E5 | D5*7 | F#5*4 D5*2 - | -*7 | -*4 C5 D5 E5 | G5*4 E5*3 | D5*6 -", 0.8).Play(37, "F#4*2 A4 B4 E5*3 | D5*4 B4*3 | B4*4 E5*3 | G5*4 E5*3 | E5*4 C#5*3 | D5*6 -", 0.75)
      .Swell((19, 0.5), (25, 0.68), (27, 0.5), (29, 0.56), (37, 0.6), (40, 0.74), (43, 0.5));
    tune.Add(new Part("bass", band.Bass(), 7, new Seat(0, 1.8), -22, 0.08) { Role = Role.Bass, Pulse = 0.16 })
      .Play(11, "D2*4 A1*3 | Bb1*4 F2*3 | D2*4 F#2*3 | G2*4 D2*3 | E2*4 B1*3 | C2*4 G2*3 | A1*4 E2*3 | D2*6 -")
      .Play(19, "Bb1*7 | C2*7 | D2*7 | F#2*7 | Bb1*7 | C2*7 | E2*7 | A1*4 A1*3 | Bb1*4 F2*3 | C2*4 G2*2 - | A1*6 - | A1*4 E2*2 -").Play(31, "Bb1*7 | C2*7 | A1*7 | A1*6 -", 0.7)
      .Play(35, "D2*4 A1*3 | Bb1*4 F2*3 | D2*4 F#2*3 | G2*4 D2*3 | E2*4 B1*3 | C2*4 G2*3 | A1*4 E2*3 | D2*6 - | Bb1*7 | C2*7 | D2*7 | Bb1*7 | A1*7 | D2*7")
      .Swell((11, 0.55), (19, 0.6), (28, 0.8), (31, 0.55), (35, 0.7), (43, 0.6), (49, 0.45));

    // Bonk.
    tune.Add(new Part("door frame", band.Blocks(), 7, new Seat(-0.3, 1.2), -30, 0.36) { Role = Role.Beat, Pulse = 0 })
      .Play(28, "-*6 Bb3!").Play(47, "-*6 Bb3?").Swell((28, 0.95), (47, 0.6));
    tune.Add(new Part("dust", band.Hands(), 7, new Seat(0.9, 2.0), -38, 0.5) { Role = Role.Beat, Pulse = 0 })
      .Play(2, "-*4 C6*3?").Play(19, "C6*7?").Play(35, "C6*7?").Play(48, "C6*7?").Swell((2, 0.5), (29, 0.7), (48, 0.5));
    return tune;
  }
}
