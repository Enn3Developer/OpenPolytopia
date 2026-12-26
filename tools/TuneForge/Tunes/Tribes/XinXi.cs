namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Xin-xi: whoever pours the tea takes the swords off the wall only afterwards. A long zither, with a string that is pushed
/// until it sighs, tells the story, and a bow answers it. Halfway through there is a fight, with very good manners, and
/// somebody puts down a cup to say that it's over.
/// </summary>
public static class XinXi {
  private const string SCALE = "A C D E G";
  // The same visit, told by somebody who has had two cups.
  private const string SECOND_CUP = "E5*1.5 (D5)E5/2 G5/2 E5/2 D5/2 C5/2 | A4*1.5 C5/2 D5/2 C5/2 A4/2? G4/2? | C5 D5/2 E5/2 G5/2 A5/2 G5/2 E5/2 | (E5)D5*2.5 A4/2? C5/2? D5/2?";
  private const string AM = "A2 E3 A3 C4 E4", AM7 = "G2 E3 A3 C4 E4", FMAJ7 = "F2 C3 A3 C4 E4", DM7 = "D3 A3 C4 F4 A4", C = "C3 G3 C4 E4 G4";
  private const string G7SUS = "G2 D3 F3 C4 D4", EM7 = "E2 B2 G3 B3 D4", E7SUS = "E2 B2 D3 A3 B3";

  private const string TEA_FIRST = "E5*2 (D5)E5/2 D5/2 C5 | A4*2.5 G4/2? A4 | C5*1.5 D5/2 E5 G5 | (E5)D5*3 -";
  private const string SWORDS_LATER = "E5*2 (D5)E5/2 G5/2 A5 | G5*1.5 E5/2? D5 B4/3>C5*0.6666667 | D5/2 E5/2 D5/2? C5/2 A4 G4 | (G4)A4*3 -";

  public static Tune Write(Band band) {
    var tune = new Tune("Tea Before Swords", 82, 4, 34) { Seed = 101, Echo = 2.1, Loops = false, Tail = 3, Fermata = 1.4, Lilt = 0.02, Sway = 0.03, Even = 0.4, Human = 1.25 }
      .Harmonize("""
        Am | Am |
        Am | Am7 | Fmaj7 | Dm7 | Am | C | G7sus4 | Am |
        Dm7 | Am7 | Fmaj7 | C | Dm7 | Fmaj7 | Em7 | E7sus4 |
        Am | Fmaj7 | Dm7 | Em7 | Am | Fmaj7 | Dm7 | E7sus4 |
        Am | Am7 | Fmaj7 | Dm7 | Am | C | G7sus4 | Am
        """)
      .Breathe(0.10, 3, 11, 19).Breathe(0.06, 7, 15, 31).Breathe(0.35, 27).Settle(32, 0.55)
      .Hurry((18, 1), (19, 1.16), (26, 1.2), (27, 0.98));

    tune.Add(new Part("koto", band.SilkKoto(), 4, new Seat(-0.3, 1.0), -21, 0.3) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.06, Grace = 0.075, Pedal = 0.8 })
      .Play(1, "[A3 E4]*1.5! A5..A3*1.5? - | E5*1.2 E5*0.8? D5*0.6? E5*0.4? D5*0.3? E5*0.2? -/2", 0.85, SCALE)
      .Play(3, TEA_FIRST).Play(7, SWORDS_LATER)
      // While the bow sings it only fills the pauses.
      .Play(12, "-*2 -/2 E4/2? A4/2? C5/2?", 0.8).Play(13, "E4 G4/2 A4/2 D5*2 | C5*2 A4*2", 0.9).Play(16, "-*2 -/2 A4/2? C5/2? E5/2?", 0.85).Play(18, "- B4/2? D5/2? E5/2? D5/2? B4/2? A4/2?", 0.85)
      .Play(19, "A4*1.5! G4/2? E4/2 G4/2? E4/2 D4/2? | E4*1.5! D4/2? C4/2 D4/2? C4/2 A3/2? | D4/2 E4/2? F4/2 A4/2! G4/2 F4/2? E4/2 D4/2? | (F4)E4*2 B3*1.5 -/2")
      .Play(23, "[A3 A4]*1.5! G4/2? E4/2 G4/2? A4/2 C5/2? | [A3 A4]*1.5! G4/2? E4/2 D4/2? C4/2 A3/2? | D4/2 F4/2? [A3 A4]/2! G4/2 F4/2 E4/2? D4/2 C4/2? | [E4 B4 E5]*1.5! E6..E3*1.5? -", 0.95, "E G A B D")
      .Play(27, SECOND_CUP, 0.8).Play(31, "E5*2 (D5)E5/2 G5/2 A5 | G5*1.5 E5/2? D5 B4/3>C5*0.6666667 | D5/2 E5/2 D5/2? C5/2 A4 G4 | (G4)A4*4", 0.9)
      .Swell((1, 0.6), (3, 0.58), (6, 0.66), (8, 0.74), (10, 0.58), (11, 0.5), (18, 0.58), (19, 0.66), (22, 0.62), (23, 0.72), (25, 0.78), (26, 0.76), (27, 0.5), (32, 0.6), (35, 0.42));

    tune.Add(new Part("koto, low strings", band.SilkKoto(), 4, new Seat(0.55, 1.2), -26, 0.26) { Pulse = 0.16, Freedom = 1.25 })
      .Play(2, "A2*4", 0.8)
      .Pick(3, 2, "1 . . 3 2 . 4 . | 1 . . 3 . 2 . 4?", $"{AM} | {AM7} | {FMAJ7} | {DM7} | {AM} | {C} | {G7SUS} | {AM}")
      .Pick(11, 2, "1 3 4 5 4 3 2 3? | 1 3 4 5 4 3 . .", $"{DM7} | {AM7} | F2 C3 F3 A3 C4 | {C} | {DM7} | {FMAJ7} | {EM7} | {E7SUS}")
      .Pick(27, 2, "1 . . 3 2 . 4 . | 1 . . 3 . 2 . 4?", $"{AM} | {AM7} | {FMAJ7} | {DM7} | {AM} | {C} | {G7SUS}").Play(34, "[A2 E3 A3]*4", 0.8)
      .Swell((1, 0.6), (3, 0.5), (8, 0.62), (11, 0.55), (16, 0.68), (18, 0.5), (27, 0.46), (35, 0.42));

    // The bow comes from the other side of the room, and slides into every second note.
    tune.Add(new Part("bow", band.Viola(3800), 4, new Seat(0.6, 1.7), -22.5, 0.44) { Role = Role.Melody, Freedom = 1.6, Grace = 0.08, Pulse = 0.05, Breath = 4 })
      .Play(11, "(C4)D4*2 C4/2 D4/2 F4 | (D4)E4*2.5 D4/2 C4 | A3*1.5 C4/2 F4 E4 | G3*1.5 C4/2 C4/4>D4*1.25 -/2")
      .Play(15, "(D4)F4*2 E4/2 F4/2 A4 | (A4)G4*1.5 F4/2 E4 C4 | (D4)E4*1.5 D4/2 B3 D4 | E4*3 -")
      .Play(19, "A4*4 | C5*2 A4*2 | D5*2 F5*2 | E5*2 B4*1.5 -/2 | A4*2 C5*2 | C5*2 A4*2 | F5*2 D5*2 | E5*1.5 -*2.5", 0.72)
      .Play(27, "E4*2 (D4)E4/2 D4/2 C4 | A3*2.5 G3/2? A3 | C4*1.5 D4/2 E4 G4 | (E4)D4*3 -").Play(31, "E4*2 (D4)E4/2 G4/2 A4 | G4*1.5 E4/2 D4 C4 | D4/2 E4/2 D4/2 C4/2 A3 G3 | (G3)A3*2.5 -*1.5", 0.9)
      .Swell((11, 0.5), (13, 0.6), (15.6, 0.78), (18, 0.55), (19, 0.46), (25, 0.6), (27, 0.56), (31.5, 0.64), (35, 0.42));

    // The swords.
    const string cut = "A3/2! E4/4 E4/4 A3/2 C4/2 D4/2! E4/4? E4/4? C4/2 A3/2";
    tune.Add(new Part("shamisen", band.SilkShamisen(), 4, new Seat(-1.1, 1.4), -27, 0.24) { Role = Role.Bass, Pulse = 0.22 })
      .Play(18, "-*2 E3/2? E3/2 E3/4 E3/4 E3/2", 0.8)
      .Play(19, $"{cut} | F3/2! C4/4 C4/4 F3/2 A3/2 C4/2! D4/4? D4/4? C4/2 A3/2 | D3/2! A3/4 A3/4 D4/2 F4/2 A3/2! D4/4? D4/4? C4/2 A3/2 | E3/2! B3/4 B3/4 E4/2 D4/2 B3/2! D4/4? D4/4? B3/2 G3/2")
      .Play(23, $"{cut} | F3/2! C4/4 C4/4 F3/2 A3/2 C4/2! D4/4? D4/4? C4/2 A3/2 | D3/2! A3/4 A3/4 D4/2 F4/2 A3/2! D4/4? D4/4? C4/2 A3/2 | [E3 B3 E4]*1.5! -*2.5")
      .Swell((18, 0.46), (19, 0.56), (26, 0.7));
    tune.Add(new Part("drum", band.Taiko(), 4, new Seat(0.15, 2.2), -30, 0.36) { Role = Role.Beat, Pulse = 0.1 })
      .Tap(19, 4, 4, "a.....b...a.b...|a.....b.b.a.b.bb", ('a', 48, 0.7), ('b', 55, 0.36)).Tap(23, 3, 4, "a.....b...a.b...|a.....b.b.a.b.bb", ('a', 48, 0.76), ('b', 55, 0.42)).Play(26, "(C3)C3*4")
      .Swell((19, 0.55), (25, 0.85), (26, 0.95));
    tune.Add(new Part("contrabass", band.Contrabass(), 4, new Seat(0.1, 2.0), -25, 0.24) { Role = Role.Bass, Pulse = 0 })
      .Play(11, "D2*4 | A1*4 | F1*4 | C2*4 | D2*4 | F1*4 | E1*4 | E1*4", 0.9).Play(27, "A1*4 | G1*4 | F1*4 | D2*4 | A1*4 | C2*4 | G1*4 | A1*2 -*2", 0.8)
      .Swell((11, 0.55), (16, 0.7), (19, 0.6), (27, 0.5), (35, 0.4));

    // A cup, a lid, a tray. The last word is theirs.
    tune.Add(new Part("blocks", band.Blocks(), 4, new Seat(1.0, 1.5), -37, 0.4) { Role = Role.Beat, Pulse = 0 })
      .Play(1, "Bb3 -*2 -/2 C4/2?").Play(2, "-*3 Bb3").Play(6, "-*3 C4/2? Bb3/2?").Play(10, "-*3 D4/2? C4/2?").Play(14, "-*3 Bb3?").Play(18, "Bb3? -*3")
      .Tap(19, 7, 2, "c..d.c..", ('c', 60, 0.42), ('d', 62, 0.36)).Play(26, "-*3 Bb3!").Play(30, "-*3 C4/2? Bb3/2?").Play(34, "-*1.5 Bb3*2.5")
      .Swell((1, 0.8), (35, 0.8));
    return tune;
  }
}
