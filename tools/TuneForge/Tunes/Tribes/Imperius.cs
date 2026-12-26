namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Imperius: a parade for eight people and a lyre, who take it very seriously, as far as one can in slippers. Whatever note a
/// phrase starts from, it walks straight to the G at the end of it, and everybody is there already. They like that ending so
/// much that they play it again on their way out, and once more from behind the door.
/// </summary>
public static class Imperius {
  private const string ALL_ROADS = "D5*1.5! B4/2 A4 G4 | C5*1.5 B4/2 A4*2 | E5*1.5! D5/2 C5 B4 | A4*1.5 B4/2 G4*1.5 -/2";
  private const string LEAD_HERE = "D5*1.5! B4/2 A4 G4 | E5*1.5 F#5/2 G5*2! | E5/2 D5/2 C5 B4/2 A4/2 F#4 | G4*2.5 -*1.5";
  // The same roads, by the ones who stop to look at the shops.
  private const string BY_THE_SHOPS = "D5*1.5! B4/2 A4/2 B4/2 A4/2 G4/2 | C5*1.5 B4/4 C5/4 A4*2 | E5*1.5! D5/2 C5/2 D5/2 C5/2 B4/2 | (B4)A4*1.5 B4/2 G4*1.5 -/2";
  private const string THROUGH_THE_PARK = "D5*1.5! B4/2 A4/2 B4/2 D5/2 G5/2 | (G5)E5*1.5 F#5/2 G5*2! | E5/2 F#5/4 E5/4 D5/2 C5/2 B4/2 A4/2 F#4 | G4*2.5 -*1.5";
  private const string G = "D4 G4 B4", AM = "C4 E4 A4", D7 = "C4 D4 F#4", C = "C4 E4 G4", G_B = "D4 G4 B4", EM = "B3 E4 G4", AM7 = "C4 E4 G4";
  private const string STEPS = "G2*0.8 -/5 D2*0.8 -/5 G2*0.8 -/5 D2*0.8 -/5", STEPS_AM = "A2*0.8 -/5 E2*0.8 -/5 D2*0.8 -/5 A2*0.8 -/5", STEPS_C = "C2*0.8 -/5 G2*0.8 -/5 C2*0.8 -/5 B1*0.8 -/5";
  private const string STEPS_EM = "E2*0.8 -/5 B1*0.8 -/5 E2*0.8 -/5 D2*0.8 -/5", STEPS_CADENCE = "C2*0.8 -/5 A1*0.8 -/5 D2*0.8 -/5 D2*0.8 -/5", STEPS_VI = "G2*0.8 -/5 D2*0.8 -/5 F#2*0.8 -/5 E2*0.8 -/5";

  public static Tune Write(Band band) {
    var tune = new Tune("All Roads Lead Here", 98, 4, 36) { Seed = 102, Echo = 1.9, Loops = false, Tail = 2.4, Fermata = 0.5, Lilt = 0.035, Sway = 0.012, Even = 0.4 }
      .Harmonize("""
        G | D7 |
        G | Am D7 | C C C G/B | D7 G | G | Em | Am7 D7 | G |
        C | G/B | Am7 | Em | C | G/B | A7 | D7 |
        G G D/F# Em | Am D7 | C C C G/B | D7 G | G G D/F# Em | Em | Am7 D7 | G |
        G | Em | C | D7 |
        G | Em | Am7 D7 | G D7 | G D7 | G
        """)
      .Breathe(0.05, 3, 11, 27).Breathe(0.12, 19).Breathe(0.10, 31).Settle(34, 0.3);

    tune.Add(new Part("trumpet", band.Trumpets(2300), 4, new Seat(0.45, 2.0), -21.5, 0.36) { Role = Role.Melody, Pulse = 0.1, Grace = 0.06, Freedom = 1.4, Breath = 4 })
      .Play(1, "G4*0.75! D4/4 G4*0.75 D4/4 G4/2 B4/2 D5 | D5*2.5 -*1.5", 0.92)
      .Play(3, ALL_ROADS).Play(7, LEAD_HERE)
      // It lets the others have the tune, but not without saying where it is.
      .Play(20, "-*2.5 D4/4? D4/4? A4", 0.8).Play(22, "-*2.5 D4/4? D4/4? G4", 0.8).Play(24, "-*2.5 D4/4? D4/4? B4", 0.8).Play(26, "- G4/4 G4/4 B4/2 D5*1.5 -/2", 0.8)
      .Play(27, "D5*1.5! B4/2 A4 G4*0.75 -/4")
      .Play(31, "D5*1.5! B4/2 A4 G4 | E5*1.5 F#5/2 G5*2! | E5/2 D5/2 C5 B4/2 A4/2 F#4 | G4 - F#4*0.75 A4/4 F#4 | G4 -*3")
      .Swell((1, 0.56), (2.5, 0.62), (3, 0.52), (8, 0.64), (10, 0.52), (20, 0.44), (26, 0.5), (27, 0.56), (31, 0.6), (33, 0.68), (34.4, 0.6), (35, 0.44), (36, 0.34));
    tune.Add(new Part("horns", band.Horns(), 4, new Seat(-0.8, 2.4), -26.5, 0.42) { Pulse = 0.13 })
      .Play(1, "[D3 G3 B3]*1.75 -/4 [D3 G3 B3]*2 | [C3 F#3 A3]*2.5 -*1.5", 0.9)
      .Play(7, "D4*1.5! B3/2 A3 G3 | E4*1.5 F#4/2 G4*2! | E4/2 D4/2 C4 B3/2 A3/2 F#3 | G3*2.5 -*1.5", 0.95)
      .Play(19, "B3*1.5 D4/2 A3 B3 | C4*2 F#3*2 | G3*1.5 C4/2 E4 D4 | C4*2 B3*1.5 -/2 | B3*1.5 D4/2 A3 B3 | G3*1.5 A3/2 B3*2 | C4*2 C4 A3 | B3*2.5 -*1.5", 0.8)
      .Play(28, "E4*1.5! D4/2 B3 G3*0.75 -/4").Play(31, "D4*1.5! B3/2 A3 G3 | E4*1.5 F#4/2 G4*2! | E4/2 D4/2 C4 B3/2 A3/2 F#3 | [G3 B3] - [F#3 C4]*1.5 -/2 | [G3 B3] -*3", 0.85)
      .Swell((1, 0.5), (7, 0.48), (10, 0.45), (19, 0.52), (24, 0.6), (27, 0.58), (31, 0.54), (34.4, 0.58), (35, 0.42), (36, 0.32));
    tune.Add(new Part("trombone", band.Trombones(1700), 4, new Seat(-0.3, 2.3), -27, 0.38) { Role = Role.Melody, Pulse = 0.1, Breath = 4 })
      .Play(19, "G3*1.5 G3/2 F#3 E3 | C3*2 D3*2 | E3*1.5 F#3/2 G3 G3 | A3*2 G3*1.5 -/2 | G3*1.5 G3/2 F#3 E3 | E3*1.5 D3/2 B2*2 | C3*2 D3*2 | G2*2.5 -*1.5", 0.8)
      .Play(31, "G3*2 D3*2 | E3*1.5 D3/2 B2*2 | C3*2 D3*2 | G2 - D3*1.5 -/2 | G2 -*3", 0.85)
      .Swell((19, 0.48), (24, 0.58), (31, 0.52), (34, 0.56), (35, 0.42));
    tune.Add(new Part("tuba", band.Tuba(), 4, new Seat(0.1, 1.8), -23, 0.2) { Role = Role.Bass, Pulse = 0.22 })
      .Play(1, "G1*1.5 -/2 G1 D2 | D2*2 -*2", 0.9)
      .Play(3, $"{STEPS} | {STEPS_AM} | {STEPS_C} | D2*0.8 -/5 A1*0.8 -/5 G2 - | {STEPS} | {STEPS_EM} | {STEPS_CADENCE} | G2 D2 G1 -")
      .Play(19, $"{STEPS_VI} | {STEPS_AM} | {STEPS_C} | D2*0.8 -/5 A1*0.8 -/5 G2 - | {STEPS_VI} | {STEPS_EM} | {STEPS_CADENCE} | G2 D2 G1 -")
      .Play(30, "D2*1.5 C2/2 A1 G1*0.75 -/4").Play(31, $"{STEPS} | {STEPS_EM} | {STEPS_CADENCE} | G2 - D2 - | G2 -*3")
      .Swell((1, 0.56), (3, 0.55), (8, 0.6), (19, 0.58), (24, 0.66), (31, 0.6), (34.4, 0.58), (35, 0.44), (36, 0.36));

    // The lyre is the only one who is allowed to sit, and answers for everybody.
    const string pah = ". . 123? . . . 123? .", half = ". . 123? .";
    tune.Add(new Part("lyre", band.Harp(), 4, new Seat(-0.55, 1.1), -22, 0.24) { Roll = 2.4 })
      .Play(2, "-*2 A3/4? D4/4? F#4/4? A4/4? C5/4? D5/4? F#5/4? A5/4?", 0.85)
      .Pick(3, 2, pah, G).Pick(4, 2, half, $"{AM} | {D7} | {C} | {G_B} | {D7}").Play(6, "-*2.5 D4/2? G4/2? B4/2?", 0.8).Pick(7, 2, pah, $"{G} | {EM}").Pick(9, 2, half, $"{AM7} | {D7}").Play(10, "-*2 G4/4? A4/4? B4/4? D5/4? G5?", 0.9)
      .Pick(11, 2, "1 2 3 4 5 4 3 2 | 1 3 2 4 3 5 4 3", "C3 G3 C4 E4 G4 | B2 G3 B3 D4 G4 | A2 E3 C4 E4 G4 | E3 B3 E4 G4 B4 | C3 G3 C4 E4 G4 | B2 G3 B3 D4 G4 | A2 E3 G3 C#4 E4 | D3 A3 C4 F#4 A4")
      .Pick(19, 2, half, $"{G} | {EM}").Pick(20, 2, half, $"{AM} | {D7} | {C} | {G_B} | {D7}").Play(22, "-*2.5 D4/2? G4/2? B4/2?", 0.8).Pick(23, 2, half, $"{G} | {EM}").Pick(24, 2, pah, EM).Pick(25, 2, half, $"{AM7} | {D7}").Play(26, "-*2 G4/4? A4/4? B4/4? D5/4? G5?", 0.9)
      .Pick(27, 2, "1 3 4 5 4 3 4 .", "G2 D3 G3 B3 D4 | E2 B2 G3 B3 E4 | C3 G3 C4 E4 G4 | D3 A3 C4 D4 F#4")
      .Pick(31, 2, pah, $"{G} | {EM}").Pick(33, 2, half, $"{AM7} | {D7}").Play(34, "- [G3 B3 D4 G4]? - [A3 C4 D4 F#4]? | - [G3 B3 D4 G4]? - [A3 C4 D4 F#4]? | [G2 D3 G3 B3 D4 G4] - (D5 G5)B5*2?")
      .Swell((1, 0.6), (3, 0.54), (11, 0.64), (18, 0.58), (19, 0.58), (27, 0.6), (36, 0.62), (37, 0.6));
    tune.Add(new Part("clarinet", band.Clarinet(), 4, new Seat(0.25, 1.3), -21, 0.3) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.06, Grace = 0.07, Breath = 4.5 })
      .Play(11, "G4*1.5 C5/2 E5*2 | D5*1.5 C5/2 B4*2 | C5*1.5 B4/2 A4 E4 | (A4)G4*3 -")
      .Play(15, "G4*1.5 C5/2 E5 G5 | F#5*1.5 E5/2 D5*2 | (F#5)E5*1.5 C#5/2 A4 C#5 | D5*2 C5/2 B4/2 A4")
      .Play(19, BY_THE_SHOPS).Play(23, THROUGH_THE_PARK).Play(29, "C5*1.5! D5/2 (F#5)E5 G4*0.75 -/4", 1.05).Play(35, "-*2 F#4*0.75 A4/4 F#4 | G4*1.5 -*2.5", 0.9)
      .Swell((11, 0.52), (13, 0.6), (15, 0.58), (16, 0.72), (18.5, 0.54), (19, 0.58), (24, 0.72), (26.5, 0.5), (29, 0.6), (35, 0.5), (36, 0.42));
    tune.Add(new Part("flute", band.Flute(), 4, new Seat(0.9, 1.8), -25, 0.42) { Role = Role.Melody, Grace = 0.05, Freedom = 1.6, Breath = 4.5 })
      .Play(11, "B4 D5/2 E5/2 A5*2 | G5*2 E5*1.5 -/2", 0.72).Play(14, "-*2 -/2 G4/2? B4/2? E5/2?", 0.7)
      .Play(19, "G5*2 F#5 E5 | E5*2 F#5*1.5 -/2 | G5*2 G5*2 | F#5*2 G5*1.5 -/2 | G5*2 F#5 E5 | G5*2 B5*2 | A5*1.5 G5/2 F#5*2 | G5/2 D5/2 G5*1.5 -*1.5", 0.8)
      .Play(31, "-*3.5 D5/2 | G5*2 B5*2 | A5*1.5 G5/2 F#5*2 | G5 -*3 | -*2 A4*0.75 D5/4 C5 | B4*1.5 -*2.5", 0.8)
      .Swell((11, 0.48), (19, 0.5), (24, 0.64), (31, 0.52), (33, 0.62));
    tune.Add(new Part("strings", band.Strings(2600), 4, new Seat(1.6, 2.6), -33, 0.4) { Players = 2, Pulse = 0, Holds = true })
      .Play(11, "[G3 C4 E4]*4 | [G3 B3 D4]*4 | [G3 C4 E4]*4 | [G3 B3 E4]*4 | [G3 C4 E4]*4 | [G3 B3 D4]*4 | [G3 A3 C#4]*4 | [F#3 A3 D4]*4")
      // Whoever walks alone has somebody to hold the door.
      .Play(27, "[G3 B3 D4]*4 | [G3 B3 E4]*4 | [E3 G3 C4]*4 | [F#3 A3 C4]*4")
      .Swell((11, 0.5), (16, 0.68), (18, 0.55), (27, 0.6), (31, 0.7));
    tune.Add(new Part("plucked strings", band.Pizzicato(), 4, new Seat(1.3, 1.9), -28.5, 0.3) { Players = 2, Pulse = 0.1 })
      .Pick(3, 2, ". . 12? . . . 12? 12?", "B3 D4 | C4 E4 | C4 E4 | C4 D4 | B3 D4 | B3 E4 | C4 E4 | B3 D4").Pick(19, 2, ". . 12? . . . 12? 12?", "B3 D4 | C4 E4 | C4 E4 | A3 D4 | B3 D4 | B3 E4 | C4 E4 | B3 D4").Play(35, "- [B3 D4]? [A3 C4] [A3 C4]? | [G3 B3] -*3")
      .Swell((3, 0.5), (19, 0.6), (26, 0.5), (35, 0.62));

    // Somebody practised with the drum all week.
    tune.Add(new Part("snare", band.MarchingSnare(), 4, new Seat(-1.2, 2.6), -39.5, 0.42) { Role = Role.Beat, Pulse = 0.16 })
      .Play(1, "D3*0.75 D3/4? D3*0.75 D3/4? D3/2 D3/2? D3 | C3*2 -*2")
      .Tap(3, 7, 4, "x...x.xxx...x...|x...x.xxx.x.xxxx", ('x', 50, 0.44)).Play(10, "D3 D3 D3 -", 0.8)
      .Play(18, "-*2 C3*2", 0.8).Tap(19, 7, 4, "x...x.xxx...x...|x...x.xxx.x.xxxx", ('x', 50, 0.48)).Play(26, "D3 D3 D3 -", 0.8)
      .Tap(27, 4, 4, "x...x...x...xxxx", ('x', 50, 0.4)).Tap(31, 3, 4, "x...x.xxx...x...|x...x.xxx.x.xxxx", ('x', 50, 0.5)).Play(34, "D3 - C3 - | D3 -*3", 0.8)
      .Swell((1, 0.55), (3, 0.42), (9, 0.52), (18, 0.4), (19, 0.5), (25, 0.62), (27, 0.4), (30, 0.55), (34, 0.55), (35, 0.36), (36, 0.3));
    tune.Add(new Part("timpani", band.Timpani(), 4, new Seat(0.3, 2.9), -32, 0.4) { Role = Role.Beat })
      .Play(1, "G2 - - D2 | D2 -*3").Play(10, "G2 D2 G2 -").Play(18, "-*2 D2*2%10", 0.6).Play(19, "G2 -*3").Play(26, "G2 D2 G2 -").Play(30, "-*2 D2*2%10", 0.5).Play(31, "G2 -*3").Play(34, "G2 - D2 - | G2 -*3")
      .Swell((1, 0.55), (18, 0.42), (19, 0.68), (26, 0.6), (30, 0.42), (31, 0.66), (34, 0.6), (35, 0.4), (36, 0.34));
    // "One more time", says the triangle.
    tune.Add(new Part("triangle", band.Orchestra(), 4, new Seat(1.1, 2.0), -42, 0.4) { Role = Role.Beat, Pulse = 0 })
      .Play(2, "- A5? -*2").Play(11, "A5? -*3").Play(15, "A5? -*3").Play(19, "A5 -*3").Play(23, "A5 -*3").Play(31, "A5 -*3").Play(36, "-*2 A5*2");
    return tune;
  }
}
