namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Luxidoor: a waltz that would rather lie down. An oboe complains over a harp, more and more cushions are brought in, and
/// nobody asks what they cost until the end, which is grand twice; the third time the harp gets only halfway, because the
/// money is finished. It has words too: "Purple is expensive, velvet is even more, cushions and curtains and a carpet for the
/// door".
/// </summary>
public static class Luxidoor {
  private const string GOLD = "F G A C D", VELVET = "Db Eb F Ab Bb", WINE = "C D E G Bb";
  private const string PURPLE = "E5*1.5! D5/2 C5/2 D5/2 | F5*2 E5 | D5*1.5! C5/2 A4/2 C5/2 | E5*2 D5 | C5*1.5! Bb4/2 A4/2 Bb4/2 | D5*1.5 C5/2 A4 | G4*1.5 A4/2 Bb4/2 D5/2 | (D5)C5*2.5 -/2";
  private const string AND_VELVET = "E5*1.5! D5/2 C5/2 D5/2 | F5*2 A5 | G5*1.5! F5/2 D5/2 F5/2 | (Bb5)Ab5*2 G5 | F5*1.5! E5/2 D5/2 E5/2 | C5*1.5 Bb4/2 Db5 | (D5)C5*1.5 A4/2 G4 | F4*2.5 -/2";
  // With tassels.
  private const string AND_TASSELS = "E5 F5/4 E5/4 D5/2 C5/2 D5/2 | F5*1.5 E5/2 A5 | G5 A5/4 G5/4 F5/2 D5/2 F5/2 | (Bb5)Ab5*1.5 Bb5/4 Ab5/4 G5 | F5 G5/4 F5/4 E5/2 D5/2 E5/2 | C5*1.5 Bb4/2 Db5 | (D5)C5*1.5 A4/2 G4 | F4*2.5 -/2";
  private const string FMAJ7 = "F2 C3 A3 C4 E4", DM7 = "D3 A3 C4 F4 A4", BBMAJ7 = "Bb2 F3 A3 D4 F4", GM6 = "G2 D3 Bb3 D4 E4", AM7 = "A2 E3 G3 C4 E4", D7 = "D3 A3 C4 F#4 A4", GM7 = "G2 D3 Bb3 D4 F4", C9 = "C3 G3 Bb3 D4 E4";
  private const string DBMAJ7 = "Db3 Ab3 C4 F4 Ab4", BBM6 = "Bb2 F3 G3 Db4 F4", ABMAJ7 = "Ab2 Eb3 G3 C4 Eb4", C9SUS = "C3 G3 Bb3 D4 F4", GDIM = "G2 F3 Bb3 Db4 F4";
  private const string FIRST = $"{FMAJ7} | {DM7} | {BBMAJ7} | {GM6} | {AM7} | {D7} | {GM7} | {C9}", SECOND = $"{FMAJ7} | {DM7} | {GM7} | {DBMAJ7} | {BBMAJ7} | {BBM6}";
  private const string PAH_PAH = "C4 E4 | C4 F4 | Bb3 D4 | C4 F4 | D4 F4 | Db4 F4";

  public static Tune Write(Band band) {
    var tune = new Tune("Purple Is Expensive", 94, 3, 42) { Seed = 107, Echo = 2.1, Loops = false, Tail = 2.2, Fermata = 0.3, Lilt = 0.05, Sway = 0.032, Even = 0.4, Human = 1.25 }
      .Harmonize("""
        Fmaj7 | Fmaj7 |
        Fmaj7 | Dm7 | Bbmaj7 | Gm6 | Am7 | D7 | Gm7 | C9 |
        Fmaj7 | Dm7 | Gm7 | Dbmaj7 | Bbmaj7 | Bbm6 | F/C C7 | F6 |
        Abmaj7 | Dbmaj7 | Gm7 | C9sus4 | Abmaj7 | Dbmaj7 | Bbm6/G | C7 |
        Fmaj7 | Dm7 | Gm7 | Dbmaj7 | Bbmaj7 | Bbm6 | F/C C7 | F6 |
        Dbmaj7 | Fmaj7 | Gm7 C9 | Fmaj7 | Dbmaj7 | C9 | Fmaj7 | F
        """)
      .Breathe(0.10, 3, 11, 27).Breathe(0.14, 19).Breathe(0.12, 36, 38).Breathe(0.2, 41);

    tune.Add(new Part("oboe", band.Oboe(), 3, new Seat(0.35, 1.6), -22, 0.4) { Role = Role.Melody, Freedom = 1.7, Pulse = 0.08, Grace = 0.08, Breath = 4.2 })
      .Play(3, PURPLE).Play(11, AND_VELVET).Play(27, AND_TASSELS)
      .Play(35, "Ab5*1.5! G5/2 F5/2 G5/2 | (G5)E5*2.5 -/2 | D5*1.5! C5/2 Bb4/2 D5/2 | (D5)C5*2.5 -/2 | (Bb5)Ab5*2.5 -/2 | G5*1.5 E5/2 D5 | (F5)E5*1.5 -*1.5", 0.9)
      .Swell((3, 0.56), (6, 0.68), (8, 0.58), (10, 0.58), (11, 0.62), (14, 0.82), (18, 0.55), (27, 0.66), (30, 0.86), (34, 0.58), (35, 0.62), (38, 0.6), (39, 0.74), (42, 0.52));
    tune.Add(new Part("clarinet", band.Clarinet(), 3, new Seat(0.8, 1.6), -23, 0.38) { Role = Role.Melody, Freedom = 1.7, Pulse = 0.08, Grace = 0.08, Breath = 4.2 })
      .Play(10, "- G4/3? A4/3? Bb4/3? D5/3? E5/3? G5/3?", 0.8)
      .Play(20, "-*2 -/2 Ab4/2?", 0.8).Play(22, "-*2 -/2 Bb4/2?", 0.8).Play(23, "Eb4*3 | F4*2.5 -/2 | F4*3 | G4*2.5 -/2", 0.8)
      .Play(27, "C5*1.5 Bb4/2 A4/2 Bb4/2 | A4*2 C5 | Bb4*1.5 A4/2 F4/2 A4/2 | F4*2 Eb4 | D4*1.5 C4/2 Bb3/2 C4/2 | G4*1.5 F4/2 G4 | A4*1.5 F4/2 E4 | D4*2.5 -/2")
      .Play(35, "- Ab4/3? C5/3? F5/3? Ab5? | C5*2.5 -/2 | Bb4*1.5 C5/2 D5/2? Bb4/2? | A4*2.5 -/2 | F5*2.5 -/2 | E5*1.5 Bb4/2 Bb4 | A4*1.5 -*1.5", 0.8)
      .Swell((10, 0.5), (19, 0.6), (24, 0.78), (26.7, 0.5), (27, 0.46), (30, 0.6), (34, 0.44), (39, 0.55), (42, 0.45));
    // It is the one who has to carry the cushions.
    tune.Add(new Part("cello", band.Cello(), 3, new Seat(-0.35, 1.5), -24, 0.34) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.04, Grace = 0.08, Breath = 4.5 })
      .Play(3, "A3 C4/2 D4/2 G4 | F4*2 D4*0.75 -/4", 0.8).Play(11, "A3*3 | A3*3 | Bb3*3 | Ab3*3 | F3*3 | F3*3 | A3*1.5 G3*1.5 | F3*2.5 -/2", 0.55)
      .Play(19, "Eb3*2 C3 | Db3*2 Ab3 | G3*2 Bb3 | C4*1.5 Bb3/2 G3 | Eb3*3 | Db3*2 Ab3 | G3*2 F3 | E3*2.5 -/2")
      .Play(27, "A3*3 | A3*3 | Bb3*3 | Ab3*3 | F3*3 | F3*3 | A3*1.5 G3*1.5 | F3*2.5 -/2", 0.6)
      .Swell((3, 0.48), (11, 0.5), (18, 0.45), (19, 0.6), (24, 0.74), (26.5, 0.5), (27, 0.55), (30, 0.68), (35, 0.45));

    tune.Add(new Part("harp", band.Harp(), 3, new Seat(-0.7, 1.1), -22.5, 0.3) { Roll = 2.6, Pulse = 0.16, Freedom = 1.35 })
      .Play(1, "F2/2? C3/2? C3..C6*2", 1, GOLD).Play(2, "[A3 C4 E4 A4]*3", 0.8)
      .Pick(3, 2, "1 3 5 4 3 4? | 1 3 4 5 4 3?", FIRST).Pick(11, 2, "1 3 5 4 3 4? | 1 3 4 5 4 3?", SECOND).Play(17, "C3/2 A3/2 C4/2 E3/2 Bb3/2 C4/2 | F2/2 C3/2 F3/2 A3/2 D4*0.75 -/4", 0.9)
      .Pick(19, 2, "1 2 3 4 5 4 | 1 2 3 5 4 3", $"{ABMAJ7} | {DBMAJ7} | {GM7} | {C9SUS} | {ABMAJ7} | {DBMAJ7} | {GDIM}").Play(26, "C3 C3..C6*2", 1, WINE)
      .Pick(27, 2, "1 3 5 4 3 4? | 1 3 4 5 4 3?", SECOND).Play(33, "C3/2 A3/2 C4/2 E3/2 Bb3/2 C4/2 | F2/2 C3/2 F3/2 A3/2 D4*0.75 -/4", 0.9)
      // Grand. Grander. And then somebody looks into the purse.
      .Play(35, "Db3 Ab3..Ab5*2", 0.9, VELVET).Play(36, "[F2 C3 A3 C4 E4]*3", 0.9).Play(37, "G2/2 D3/2 Bb3/2 C3/2 Bb3/2 E4/2", 0.9).Play(38, "F2 F3..C6*2", 0.95, GOLD).Play(39, "[Db3 Ab3 C4 F4]/2 Db3..Db6*2.5", 1.05, VELVET).Play(40, "C3/2 Bb3/2 E4/2 G4/2 Bb4/2 D5/2", 0.95)
      .Play(41, "F2 C3..E4*0.9 -*1.1", 0.95, GOLD).Play(42, "[F2 C3 F3 A3]*3", 0.7)
      .Swell((1, 0.62), (3, 0.5), (11, 0.54), (19, 0.6), (26, 0.8), (27, 0.6), (34, 0.5), (35, 0.72), (39, 0.88), (41, 0.76), (43, 0.6));
    // The same complaint from the sofa, in A flat.
    tune.Add(new Part("vibraphone tune", band.Vibraphone(), 3, new Seat(0.7, 1.2), -21, 0.38) { Role = Role.Melody, Freedom = 1.8, Pulse = 0.08, Grace = 0.08, Pedal = 0.4 })
      .Play(19, "G4*1.5! F4/2 Eb4/2 F4/2 | Ab4*2 F4 | F4*1.5! D4/2 Bb3/2 D4/2 | F4*2 G4 | C5*1.5! Bb4/2 G4/2 Bb4/2 | (F5)Eb5*2 C5 | Bb4*1.5! G4/2 F4/2 Db4/2 | E4*1.5 G4/2 Bb4")
      .Swell((19, 0.6), (24, 0.78), (26.7, 0.52));
    tune.Add(new Part("vibraphone", band.Vibraphone(), 3, new Seat(1.2, 1.5), -28.5, 0.36) { Freedom = 1.4, Roll = 2 })
      .Play(2, "- [E4 A4 C5]*2?", 0.8).Play(8, "- [F#4 A4 C5]*2?", 0.8).Play(14, "- [F4 Ab4 C5]*2? | - [F4 A4 D5]*2? | - [F4 G4 Db5]*2?", 0.8)
      
      .Play(27, "A4/2? C5/2? E5/2? C5/2? A4/2? C5/2? | A4/2? D5/2? F5/2? D5/2? A4/2? D5/2? | G4/2? Bb4/2? D5/2? Bb4/2? G4/2? Bb4/2? | Ab4/2? C5/2? F5/2? C5/2? Ab4/2? C5/2? | A4/2? D5/2? F5/2? D5/2? A4/2? D5/2? | G4/2? Bb4/2? Db5/2? Bb4/2? G4/2? Bb4/2? | A4/2? C5/2? F5/2? G4/2? Bb4/2? E5/2? | [A4 D5]*3?", 0.85)
      .Play(36, "- [A4 C5 E5]*2?", 0.8).Play(38, "- [A4 C5 E5]*2?", 0.9)
      .Swell((2, 0.5), (19, 0.5), (27, 0.55), (32, 0.7), (36, 0.55), (39, 0.7));
    // Two steps out of three, on slippers.
    tune.Add(new Part("plucked strings", band.Pizzicato(), 3, new Seat(1.5, 2.2), -29, 0.36) { Players = 2, Pulse = 0.04, Freedom = 1.2 })
      .Pick(3, 1, ". 12? 12?", "C4 E4 | C4 F4 | A3 D4 | Bb3 D4 | C4 E4 | C4 F#4 | Bb3 D4 | Bb3 E4").Pick(11, 1, ". 12 12?", PAH_PAH).Play(17, "- [C4 F4]? [Bb3 E4]? | - [A3 D4]? -")
      .Pick(19, 1, ". 12 12?", "C4 Eb4 | Ab3 C4 | Bb3 D4 | Bb3 D4 | C4 Eb4 | Ab3 C4 | Bb3 Db4 | Bb3 E4")
      .Pick(27, 1, ". 12 12?", PAH_PAH).Play(33, "- [C4 F4]? [Bb3 E4]? | - [A3 D4]? -").Play(41, "-*2 -/2 C3/2? | [F2 C3 F3]*1.5 -*1.5", 1)
      .Swell((3, 0.42), (11, 0.5), (19, 0.56), (24, 0.68), (27, 0.62), (34, 0.5), (42, 0.7));
    tune.Add(new Part("strings", band.Strings(2600), 3, new Seat(1.6, 2.7), -34, 0.44) { Players = 2, Pulse = 0, Holds = true })
      .Play(27, "[A3 C4 E4]*3 | [A3 C4 F4]*3 | [Bb3 D4 F4]*3 | [Ab3 C4 F4]*3 | [A3 D4 F4]*3 | [G3 Db4 F4]*3 | [A3 C4 F4]*1.5 [G3 Bb3 E4]*1.5 | [A3 C4 D4]*3")
      .Play(35, "[Ab3 Db4 F4]*3 | [A3 C4 E4]*3 | [Bb3 D4 F4]*1.5 [Bb3 D4 G4]*1.5 | [A3 C4]*3 | [Ab3 Db4 F4]*3 | [Bb3 D4 E4]*3 | [A3 C4 E4]*1.5 -*1.5")
      .Swell((27, 0.6), (30, 0.8), (34, 0.5), (35, 0.6), (39, 0.85), (41, 0.7), (42, 0.5));
    tune.Add(new Part("bass", band.Bass(), 3, new Seat(-0.1, 1.8), -22.5, 0.08) { Role = Role.Bass, Pulse = 0.13, Freedom = 1.2 })
      .Play(3, "F2*3 | D2*3 | Bb1*3 | G2*3 | A1*3 | D2*3 | G2*3 | C2*2 G2? | F2*3 | D2*3 | G2*3 | Db2*3 | Bb1*3 | Bb1*3 | C2*1.5 C2*1.5 | F2*2 F2?")
      .Play(19, "Ab2*3 | Db2*3 | G2*3 | C2*3 | Ab2*3 | Db2*3 | G2*3 | C2*2 C2? | F2*3 | D2*3 | G2*3 | Db2*3 | Bb1*3 | Bb1*3 | C2*1.5 C2*1.5 | F2*2 F2?")
      .Play(35, "Db2*3 | F2*3 | G2*1.5 C2*1.5 | F2*3 | Db2*3 | C2*3 | F2*1.5 -*1.5 | F2*1.5 -*1.5")
      .Swell((3, 0.5), (11, 0.55), (19, 0.6), (27, 0.66), (34, 0.5), (39, 0.7), (42, 0.55));
    tune.Add(new Part("coins", band.Orchestra(), 3, new Seat(1.0, 2.0), -42, 0.4) { Role = Role.Beat, Pulse = 0 })
      .Play(2, "- A5? -").Play(10, "-*2 A5?").Play(19, "A5? -*2").Play(27, "A5 -*2").Play(36, "- A5 -").Play(38, "- A5 -").Play(42, "A5? -*2");
    return tune;
  }
}
