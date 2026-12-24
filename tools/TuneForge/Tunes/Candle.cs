namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// For when it's dark outside and there is a candle on the table: a piano, a guitar or two, a cello and a bass, close to
/// each other. It was written on words, and can be sung: "Sleep on it, sleep on it, leave all the pieces just where they
/// are". It's about a hand that hovers over the board: the chord that would be home, E flat, is not heard until the piece
/// is down.
/// </summary>
public static class Candle {
  private const string ABMAJ7 = "Ab2 Eb3 G3 C4 Eb4", FM9 = "F2 Eb3 Ab3 C4 G4", CM7 = "C3 G3 Bb3 Eb4 G4", DBMAJ7 = "Db3 Ab3 C4 Eb4 G4", GM7 = "G2 D3 F3 Bb3 D4", ABM7 = "Ab2 Eb3 Gb3 Cb4 Eb4";
  private const string F = "F2 C3 A3 C4 F4", F9 = "F2 C3 Eb3 A3 C4", BB = "Bb2 F3 Bb3 D4 F4", BB9SUS = "Bb2 F3 Ab3 C4 Eb4", EB = "Eb3 G3 Bb3 Eb4 G4";
  private const string SLEEP_CHORDS = $"{ABMAJ7} | {FM9} | {CM7} | {DBMAJ7} | {ABMAJ7} | {FM9}", MAYBE_CHORDS = $"{CM7} | {F} | {CM7} | {F9} | {ABMAJ7} | {BB} | {GM7} | {DBMAJ7}";
  // Two chords in the same bar.
  private const string TURN = "G2 F3 Bb3 D4 | Ab2 Eb3 G3 C4 | Bb2 F3 Bb3 D4 | C3 G3 Bb3 Eb4";

  // Six eighths in a bar, two beats of three: long and short, and then a note that stays.
  private const string SLEEP_ON_IT = "Bb4/1.5! F4/3? G4 | Ab4/1.5 Eb4/3? F4 | G4/3 F4/3? Eb4/3 C4/3 Eb4/3? F4/3 | G4/1.5 Eb4/3? F4";
  private const string MAYBE_THE_TOWER = "C5/3 D5/3? Eb5/3 D5/1.5 C5/3? | A4/3 Bb4/3? C5/3 A4 | C5/3 D5/3? Eb5/3 F5/1.5! Eb5/3? | D5/3 C5/3? A4/3 C5";
  private const string MAYBE_THE_KNIGHT = "C5/3 D5/3? Eb5/3 G5/1.5 F5/3? | F5/1.5 Eb5/3? D5/1.5 Bb4/3? | Bb4/3 C5/3? D5/3 F5/1.5 D5/3? | Eb5 C5";
  private const string MORNING_WILL_TELL = "Bb4/1.5! F4/3? G4 | C5/1.5! G4/3? Bb4 | Bb4/3 G4/3? F4/3 Eb4/3 F4/3? G4/3 | F4/1.5 D4/3? Eb4";

  public static Tune Write(Band band) {
    var tune = new Tune("Sleep on It", 55, 2, 41) { Seed = 71, Echo = 1.9, Loops = false, Tail = 4.2, Fermata = 1.2, Lilt = 0.03, Sway = 0.026, Light = 3 }
      .Harmonize("""
        Dbmaj7 | Bb9sus4 |
        Abmaj7 | Fm9 | Cm7 | Dbmaj7#11 | Abmaj7 | Fm9 | Gm7 Abmaj7 | Bb Cm7 |
        Cm7 | F | Cm7 | F9 | Abmaj7 | Bb | Gm7 | Dbmaj7 |
        Abmaj7 | Fm9 | Cm7 | Dbmaj7#11 | Abmaj7 | Fm9 | Gm7 Abmaj7 | Bb Cm7 |
        Cm7 | F | Cm7 | F9 | Abmaj7 | Bb | Gm7 | Dbmaj7 |
        Abmaj7 | Abm7 | Gm7 | Dbmaj7 | Bb9sus4 | Eb | Eb6/9
        """)
      .Breathe(0.15, 11, 19, 27, 35).Breathe(0.07, 3, 7, 15, 23, 31).Breathe(0.05, 40).Settle(37, 0.4);

    const string flowing = "1 3 4 5 4 3? | 1 2 4 5 4? 3 | 1 3 5 4 3? 4 | 1 2 3 5 4 3?", wandering = "1 3 5 4 3 4? | 1 3 4 5 4 3?";
    tune.Add(new Part("guitar", band.Guitar(0.4), 2, new Seat(-0.7, 1.15), -24, 0.22) { Pulse = 0.15, Roll = 3, Freedom = 1.2 })
      .Pick(1, 3, "1 2 3 4 5 4? | 1 2 3 4 5 .", $"{DBMAJ7} | {BB9SUS}")
      .Pick(3, 3, flowing, SLEEP_CHORDS).Pick(9, 3, "1 3 4?", TURN).Pick(11, 3, wandering, MAYBE_CHORDS)
      .Pick(19, 3, flowing, SLEEP_CHORDS).Pick(25, 3, "1 3 4?", TURN).Pick(27, 3, wandering, MAYBE_CHORDS)
      .Pick(35, 3, "1 3 4 5 4 3?", $"{ABMAJ7} | {ABM7} | {GM7} | {DBMAJ7}").Pick(39, 3, "1 2 3 4 5 4?", BB9SUS).Pick(40, 3, "1 3 4 5 4 3?", EB).Play(41, "[Eb3 Bb3 Eb4 F4]*2", 0.85)
      .Swell((1, 0.64), (3, 0.54), (8, 0.62), (11, 0.58), (16, 0.68), (18.5, 0.54), (19, 0.54), (24, 0.64), (27, 0.58), (32, 0.66), (35, 0.57), (42, 0.46));

    tune.Add(new Part("piano", band.Piano(), 2, new Seat(0.4, 1.25), -20.5, 0.3) { Role = Role.Melody, Players = 2, IsWide = true, Pedal = 0.5, Pulse = 0.06, Freedom = 1.9, Under = 0.6 })
      .Play(1, "[C5 F5]*2? | -/1.5 C5/3? Eb5/3? C5/3? Ab4/3?", 0.85)
      .Play(3, SLEEP_ON_IT).Play(7, MORNING_WILL_TELL)
      .Play(11, MAYBE_THE_TOWER).Play(15, MAYBE_THE_KNIGHT)
      .Play(19, SLEEP_ON_IT).Play(23, MORNING_WILL_TELL)
      // It asks again from further down, and climbs back.
      .Play(27, "C4/3 D4/3? Eb4/3 D4/1.5 C4/3? | A3/3 Bb3/3? C4/3 A3/1.5 C4/3? | C4/3 D4/3? Eb4/3 F4/1.5! Eb4/3? | D4/3 F4/3? A4/3 C5").Play(31, MAYBE_THE_KNIGHT)
      .Play(35, "Bb4/1.5 F4/3? G4 | Bb4/1.5 F4/3? Gb4 | -/1.5 D5/3? Bb4/3? G4/3? F4/3? | -/1.5 C5/3? Eb5/3? G5/3? F5/3? | Ab4 G4/3? F4/3? Ab4/3? | Bb4/1.5 F4/3? Eb4 | _*2", 0.94)
      .Swell((1, 0.42), (3, 0.48), (7, 0.51), (8.3, 0.52), (11, 0.46), (13.5, 0.5), (15.6, 0.5), (18, 0.45), (19, 0.46), (23, 0.48), (24.3, 0.53), (26, 0.46), (27, 0.48), (30, 0.52), (31.6, 0.51), (34, 0.46), (42, 0.42));

    // Another guitar listens, and adds a word when there is room for it.
    tune.Add(new Part("second guitar", band.Guitar(0.55), 2, new Seat(0.8, 1.4), -28, 0.3) { Freedom = 1.6 })
      .Play(12, "- F4/3? A4/3? C5/3?").Play(14, "- A4/3? C5/3? F4/3?").Play(16, "- D5/3? Bb4/3? F4/3?").Play(18, "- Ab4/3? C5/3? Eb5/3?")
      .Play(27, "-*2 | - A4/3? C5/3? F5/3? | - G4/3? C5/3? Eb5/3? | -*2").Play(32, "- D5/3? Bb4/3? F4/3?").Play(34, "- Ab4/3? C5/3? Eb5/3?")
      .Swell((12, 0.5), (18, 0.56), (27, 0.55), (32, 0.6), (35, 0.5));
    // Only on its lower strings: the higher ones were recorded on another day, and they have a cold.
    tune.Add(new Part("cello", band.Cello(), 2, new Seat(-0.25, 1.8), -25.5, 0.4) { Role = Role.Melody, Freedom = 1.5 })
      .Play(11, "Eb3*2 | C3*2 | Eb3*2 | C3*1.5 -/2 | Eb3*2 | D3*2 | D3 Bb2 | Db3*2", 0.8)
      .Play(19, "Eb3 C3 | C3 Ab2 | Bb2 C3 | Db3*1.5 -/2 | Eb3 C3 | C3*2 | D3 Eb3 | D3 C3*0.75 -/4", 0.8)
      .Play(27, "Eb3*2 | C3 A2 | Eb3 C3 | C3 A2*0.75 -/4 | Eb3*2 | D3 Bb2 | D3 Bb2 | Db3*2", 0.9)
      .Play(35, "Eb3*2 | Eb3*2 | D3*2 | Db3*2 | Bb2*2 | Eb3*1.75 -/4", 0.8)
      .Swell((11, 0.54), (16, 0.62), (18, 0.56), (19, 0.56), (24.5, 0.64), (27, 0.56), (31.5, 0.66), (34, 0.56), (35, 0.54), (42, 0.4));

    tune.Add(new Part("bass", band.Bass(), 2, new Seat(0, 1.8), -23, 0.08) { Role = Role.Bass })
      .Play(1, "Db2*2 | Bb1 -", 0.9)
      .Play(3, "Ab1 Eb2/1.5? Ab1/3? | F1 C2/1.5? F1/3? | C2 G1/1.5? C2/3? | Db2 Ab1/1.5? Db2/3? | Ab1 Eb2/1.5? Ab1/3? | F1 C2/1.5? F1/3? | G1 Ab1/1.5 A1/3? | Bb1 C2/1.5 C2/3?", 0.95)
      .Play(11, "C2 G1/1.5? C2/3? | F1 C2/1.5? F1/3? | C2 G1/1.5? C2/3? | F1 C2/1.5? G1/3? | Ab1 Eb2/1.5? Ab1/3? | Bb1 F1/1.5? Bb1/3? | G1 D2/1.5? G1/3? | Db2 Ab1/1.5? Db2/3?")
      .Play(22, "- -/1.5 G1/3?").Play(23, "Ab1 Eb2/1.5? Ab1/3? | F1 C2/1.5? F1/3? | G1 Ab1/1.5 A1/3? | Bb1 C2/1.5 C2/3?")
      .Play(27, "C2 G1/1.5? C2/3? | F1 C2/1.5? F1/3? | C2 G1/1.5? C2/3? | F1 C2/1.5? G1/3? | Ab1 Eb2/1.5? Ab1/3? | Bb1 F1/1.5? Bb1/3? | G1 D2/1.5? G1/3? | Db2 Ab1/1.5? Db2/3?")
      .Play(35, "Ab1 Eb2/1.5? Ab1/3? | Ab1 Eb2/1.5? Ab1/3? | G1 D2/1.5? G1/3? | Db2 Ab1/1.5? Db2/3? | Bb1*2 | Eb2*2 | Eb2*2", 0.9)
      .Swell((1, 0.5), (3, 0.55), (11, 0.58), (16, 0.64), (19, 0.6), (27, 0.58), (32, 0.66), (35, 0.56), (42, 0.44));

    tune.Add(new Part("hands", band.Hands(), 2, new Seat(0.95, 1.8), -35.5, 0.28) { Role = Role.Beat })
      .Tap(11, 8, 3, "a..b.b|a..b..", ('a', 64, 0.5), ('b', 63, 0.32)).Tap(23, 4, 3, "a..b..", ('a', 64, 0.5), ('b', 63, 0.32)).Tap(27, 7, 3, "a..b.b|a..b.c", ('a', 64, 0.55), ('b', 63, 0.34), ('c', 62, 0.34))
      .Swell((11, 0.52), (16, 0.62), (19, 0.5), (27, 0.54), (32, 0.64), (34, 0.48));
    return tune;
  }
}
