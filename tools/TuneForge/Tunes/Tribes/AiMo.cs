namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Ai-Mo: mostly air. A bowl is struck and everybody listens until it's over; horns as long as a staircase breathe in, a flute
/// breathes out. The pauses are written as carefully as the notes, and somebody taps on a wooden fish to say that time goes by
/// anyway. The tune climbs in the first half of a phrase and comes down in the other one, as shoulders do.
/// </summary>
public static class AiMo {
  private const string BREATHE_IN = "G4>A4*2 B4 D5 | B4*1.5 A4/2 G4*1.5 -/2 | E4*1.5 G4/2 A4 B4 | (B4)A4*3 -", BREATHE_OUT = "D5*2 E5 D5 | B4*1.5 A4/2 G4*1.5 -/2 | E4/2 G4/2 A4 B4/2 A4/2 E4 | (E4)D4*3 -";
  private const string D = "D3 A3 D4 E4", G_D = "D3 B3 D4 G4", EM7 = "E3 B3 D4 G4", A7SUS = "A2 E3 A3 D4", BM7 = "B2 F#3 A3 D4", G = "G2 D3 B3 D4", CADD9 = "C3 G3 D4 E4", G_B = "B2 G3 B3 D4", AM7 = "A2 E3 G3 C4";

  public static Tune Write(Band band) {
    var tune = new Tune("Breathe In, End Turn", 62, 4, 22) { Seed = 110, Echo = 3.2, Loops = false, Tail = 3.6, Fermata = 1.2, Lilt = 0.01, Sway = 0.045, Light = 2, Even = 0.3, Human = 1.4 }
      .Harmonize("""
        Dsus2 | Dsus2 |
        Dsus2 | G/D | Em7 | A7sus4 | Bm7 | G | Em7 A7sus4 | Dsus2 |
        Dsus2 |
        Cadd9 | G/B | Am7 | A7sus4 |
        Bm7 | G | Em7 A7sus4 | Dsus2 |
        G/D | Dsus2 | Dsus2
        """)
      .Breathe(0.10, 3, 7, 12, 16).Breathe(0.2, 20).Settle(19, 0.35);

    tune.Add(new Part("bowls", new Voice(98, 0, new Bowl()), 4, new Seat(-0.7, 1.2), -23, 0.4) { Pulse = 0, Freedom = 1.5 })
      .Play(1, "D3*4 | -*2 A3*2?").Play(3, "D3*4? | -*4 | -*2 E4*2? | A3*4? | -*4 | G3*4? | -*4 | D3*4 | D3*4?").Play(12, "-*4 | G3*4? | -*4 | A3*4 | -*4 | G3*4? | -*4 | D3*4 | -*4 | D3*4 | -*4")
      .Swell((1, 0.8), (3, 0.5), (10, 0.7), (12, 0.55), (15, 0.66), (19, 0.6), (21, 0.7));

    tune.Add(new Part("bamboo flute", band.Shakuhachi(), 4, new Seat(0.3, 1.5), -21, 0.48) { Role = Role.Melody, Freedom = 2.2, Pulse = 0.03, Grace = 0.09, Breath = 5 })
      .Play(3, BREATHE_IN).Play(7, BREATHE_OUT)
      .Play(13, "-*2 D4/2? G4/2? B4?").Play(15, "-*1.5 E4/2? A4 B4")
      .Play(16, "D5*2 (F#5)E5 D5 | (D5)B4*1.5 A4/2 G4*1.5 -/2 | E4/2 G4/2 A4 B4/2 A4/2 E4 | (E4)D4*3 -").Play(20, "D4 E4 G4>A4*2 | _*2 E4*2 | D4*3 -", 0.8)
      .Swell((3, 0.54), (5, 0.6), (7, 0.68), (8.5, 0.62), (11, 0.48), (13, 0.5), (16, 0.72), (18, 0.6), (20, 0.52), (23, 0.36));
    tune.Add(new Part("cello", band.Cello(), 4, new Seat(-0.4, 1.6), -26.5, 0.42) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.03, Breath = 5 })
      .Play(7, "B2*4 | G2*2 D3*2 | E3*2 A2*2 | D3*3 -", 0.6)
      .Play(12, "C3*4 | B2*4 | A2*4 | D3*3 -", 0.6).Play(16, "F#3*2 B2*2 | D3*2 G2*2 | E3*2 A2*2 | D3*3 -", 0.65)
      .Swell((7, 0.48), (11, 0.42), (12, 0.45), (16, 0.55), (20, 0.42));

    // In the middle the zither puts its own question.
    tune.Add(new Part("zither", band.Koto(), 4, new Seat(-0.3, 1.1), -21.5, 0.42) { Role = Role.Melody, Freedom = 2.2, Pulse = 0.06, Grace = 0.09, Pedal = 1 })
      .Play(12, "(E4)G4*2 C5*1.5 D5/2? | (C5)B4*3 A4/2? G4/2? | A4*1.5 G4/2? E4*2 | (E4)D4*1.5 E4/2? G4>A4*1.5 -/2")
      .Swell((12, 0.6), (13.4, 0.72), (16, 0.54));
    // Something to walk to, as slowly as one likes.
    tune.Add(new Part("strings of the temple", band.Koto(), 4, new Seat(-0.3, 1.2), -25, 0.42) { Freedom = 1.9, Pulse = 0.13, Pedal = 1, Roll = 2 })
      .Pick(3, 2, "1 . . 3 . 4 . . | 1 . 3 . . 4 . 2?", $"{D} | {G_D} | {EM7} | {A7SUS}").Play(7, "[B2 F#3 B3] D4/2 E4/2 A4*2 | [G2 D3 G4]*2 E4*2", 1.05).Pick(9, 2, "1 . 3 4?", $"{EM7} | {A7SUS}").Pick(10, 2, "1 . . 3 . 4 . .", D)
      .Play(11, "-*4").Pick(12, 2, "1 . 2 . 3 . 2 . | 1 . 2 . . 3 . .", $"{CADD9} | {G_B} | {AM7} | {A7SUS}")
      .Pick(16, 2, "1 . 3 . 4 . 3 2? | 1 . . 3 . 4 . 2?", $"{BM7} | {G}").Pick(18, 2, "1 . 3 4?", $"{EM7} | {A7SUS}").Pick(19, 2, "1 . . 3 . 4 . .", D).Play(20, "[D3 G3 B3]*4 | [D3 A3 D4 E4]*4 | -*1.5 A3*0.8? D4*1.7?", 0.8)
      .Swell((3, 0.5), (7, 0.58), (11, 0.46), (12, 0.6), (15.5, 0.54), (16, 0.6), (20, 0.48), (23, 0.42));
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(0, 1.8), -24, 0.1) { Role = Role.Bass, Pulse = 0.08, Freedom = 1.4 })
      .Play(5, "E2*4 | A1*3.5 -/2 | B1*4 | G2*4 | E2*2 A1*2 | D2*3.5 -/2").Play(12, "C2*4 | B1*4 | A1*4 | A1*3.5 -/2 | B1*4 | G2*4 | E2*2 A1*2 | D2*3.5 -/2")
      .Swell((5, 0.5), (12, 0.56), (16, 0.6), (20, 0.45));

    // They are too long to be held up: their ends lie on the ground, and one hears it.
    tune.Add(new Part("long horns", band.Tuba(), 4, new Seat(0.9, 2.8), -28, 0.5) { Role = Role.Bass, Players = 2, Pulse = 0, Freedom = 1.5 })
      .Play(1, "-*2 A1>D2*2 | _*2.5 -*1.5", 0.9).Play(20, "-*4 | [D2 A2]*4 | _*2 -*2", 0.9)
      .Swell((1, 0.62), (20, 0.5), (23, 0.36));
    tune.Add(new Part("throats", band.Hum(), 4, new Seat(-1.1, 2.6), -30.5, 0.5) { Players = 2, Pulse = 0, Holds = true })
      .Play(5, "[E3 B3]*4 | [E3 A3]*4 | [F#3 B3]*4 | [D3 B3]*4 | [E3 B3]*2 [E3 A3]*2 | [D3 A3]*3 -").Play(16, "[F#3 B3]*4 | [D3 B3]*4 | [E3 B3]*2 [E3 A3]*2 | [D3 A3]*4 | [D3 B3]*4 | [D3 A3]*3 -")
      .Swell((5, 0.45), (8, 0.62), (11, 0.42), (16, 0.62), (20, 0.5), (22, 0.38));

    // The fish.
    tune.Add(new Part("wooden fish", band.Blocks(), 4, new Seat(1.2, 1.7), -38.5, 0.5) { Role = Role.Beat, Pulse = 0 })
      .Play(2, "- Bb3 -*2").Play(6, "-*3 Bb3").Play(10, "-*3 Bb3 | - Bb3 - Bb3? | -*3 Bb3?").Play(15, "-*3 Bb3").Play(19, "-*3 Bb3").Play(21, "-*3 Bb3?")
      .Swell((2, 0.6), (11, 0.7), (21, 0.55));
    // End turn.
    tune.Add(new Part("small bell", new Voice(9, 0, new Bowl(0.2)), 4, new Seat(0.6, 1.3), -34, 0.5) { Role = Role.Beat, Pulse = 0 })
      .Play(10, "-*2 A5*2?").Play(22, "A5*4?");
    return tune;
  }
}
