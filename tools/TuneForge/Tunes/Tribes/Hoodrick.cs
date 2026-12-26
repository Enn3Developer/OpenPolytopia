namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Hoodrick: a jig for a recorder and a small lute, on the way to the good spot, which is a secret. In the middle of the wood
/// it gets dark and only one of them goes on playing, to keep up the spirits; somewhere above, a woodpecker has its own idea of
/// the beat.
/// </summary>
public static class Hoodrick {
  // Two beats of three in every bar.
  private const string INTO_THE_WOOD = "E4*2 G4 B4*2 A4 | B4 C#5 D5 B4*2 G4 | A4*2 F#4 D4 E4 F#4 | G4*2 F#4 E4*2.5 -/2";
  private const string BASKET_FULL = "E4*2 G4 B4*2 A4 | B4 C#5 D5 E5*2! D5 | B4 A4 G4 F#4*2 D4 | E4*4.5 -*1.5";
  private const string SECRET_SPOT = "D5*2! B4 G4 B4 D5 | E5*2 C5 A4*2 C5 | D5 E5 D5 B4*2 G4 | A4*3 F#4*2.5 -/2";
  private const string HOME_AGAIN = "D5*2! B4 G4 B4 D5 | G5*2! F#5 E5*2 C5 | B4 A4 B4 C5 B4 A4 | G4*4.5 -*1.5";
  // The same, once the basket is heavy and the road goes downhill.
  private const string RUNNING = "E4 F#4 G4 B4 C#5 A4 | B4 C#5 D5 E5 D5 B4 | A4 B4 A4 F#4 D4 F#4 | (A4)G4*2 F#4 E4*2.5 -/2 | E4 F#4 G4 B4 C#5 A4 | B4 C#5 D5 (F#5)E5*2! D5 | B4 A4 G4 F#4 G4 D4 | E4*4.5 -*1.5";
  private const string SMELLING_THE_POT = "(E5)D5*2! B4 G4 B4 D5 | E5 F#5 G5 E5 C5 A4 | D5 E5 D5 (C5)B4*2 G4 | A4 B4 A4 F#4*2.5 -/2 | (E5)D5*2! B4 G4 B4 D5 | (A5)G5*2! F#5 E5 F#5 G5 | B4 A4 B4 C5 B4 A4 | G4*4.5 -*1.5";
  private const string EM = "E3 B3 E4 G4", G = "G3 B3 D4 G4", D = "D3 A3 D4 F#4", C = "C3 G3 C4 E4", BM = "B2 F#3 B3 D4", A = "A2 E3 A3 C#4", AM = "A2 E3 A3 C4";
  private const string WOOD = $"{EM} | {G} | {D} | {EM} | {EM} | {A} | {BM} | {EM}", SPOT = $"{G} | {C} | {G} | {D} | {G} | {C}";

  // A beak on a hollow trunk: quick, quicker, and further and further away.
  private const string TOK = "D4*0.36! D4*0.34! D4*0.33 D4*0.32 D4*0.3 D4*0.29? D4*0.28? D4*0.28?";

  public static Tune Write(Band band) {
    var tune = new Tune("Mushrooms for Dinner", 312, 6, 74) { Seed = 106, Echo = 1.6, Loops = false, Tail = 1.8, Fermata = 0.2, Lilt = 0, Hop = 0.13, Groups = [3, 3], Sway = 0.012, Even = 0.4, Human = 1.15 }
      .Harmonize("""
        Em | Em | Em | Em |
        Em | G | D | Em | Em | A | Bm7 | Em |
        Em | G | D | Em | Em | A | Bm7 | Em |
        G | C | G | D | G | C | G D7 | G |
        G | C | G | D | G | C | G D7 | Em |
        Em | A | Em | A | C | G | Am7 | Bm7 |
        Em | A | Em | A | C | G | Am7 | Bm7 |
        Em | G | D | Em | Em | A | Bm7 | Em |
        G | C | G | D | G | C | G D7 | G |
        Em | A | Bm7 | Em | Em | Em
        """)
      .Breathe(0.10, 5).Breathe(0.06, 21, 61).Breathe(0.22, 37).Breathe(0.35, 53).Settle(69, 0.35).Hurry((36, 1), (37, 0.86), (52, 0.86), (53, 1.03));

    tune.Add(new Part("recorder", band.Recorder(), 6, new Seat(0.4, 1.4), -22, 0.36) { Role = Role.Melody, Freedom = 1.3, Pulse = 0.12, Grace = 0.045, Breath = 3.4 })
      .Play(5, INTO_THE_WOOD).Play(9, BASKET_FULL)
      .Play(13, "E4*2 G4 (C5)B4*2 A4 | B4 C#5 D5 (C5)B4*2 G4 | A4*2 F#4 D4 E4 F#4 | (A4)G4*2 F#4 E4*2.5 -/2").Play(17, "E4*2 G4 (C5)B4*2 A4 | B4 C#5 D5 (F#5)E5*2! D5 | B4 A4 G4 (G4)F#4*2 D4 | E4*4.5 -*1.5")
      .Play(21, SECRET_SPOT).Play(25, HOME_AGAIN)
      .Play(29, "(E5)D5*2! B4 G4 B4 D5 | (F#5)E5*2 C5 A4*2 C5 | D5 E5 D5 (C5)B4*2 G4 | A4*3 F#4*2.5 -/2").Play(33, "(E5)D5*2! B4 G4 B4 D5 | (A5)G5*2! F#5 E5*2 C5 | B4 A4 B4 C5 B4 A4 | G4*3 E4*2 -")
      .Play(53, RUNNING).Play(61, SMELLING_THE_POT)
      .Play(69, "E4*2 G4 B4*2 A4 | B4 C#5 D5 E5*2 D5 | B4 A4 G4 F#4*2 D4 | E4*6 | _*4 -*2", 0.85)
      .Swell((5, 0.58), (11, 0.68), (13, 0.62), (20, 0.6), (21, 0.7), (26, 0.84), (29, 0.72), (34, 0.86), (36, 0.6), (46, 0.45), (53, 0.72), (61, 0.8), (66, 0.92), (68, 0.7), (69, 0.6), (73, 0.42), (74, 0.36));

    tune.Add(new Part("small lute", band.Mandolin(), 6, new Seat(-0.55, 1.05), -26, 0.24) { Pulse = 0.26, Roll = 2 })
      .Pick(1, 1, "1 3 4 2 3 4 | 1 3 4 2 4 3", $"{EM} | {EM} | {EM} | {EM}")
      .Pick(5, 1, "1 3 4 2 3 4 | 1 3 4 2 4 3", WOOD).Pick(13, 1, "1 3 4 2 34? 4 | 1 3 4 2 34 3?", WOOD)
      .Pick(21, 1, "1 34? 4 2 34 4? | 1 34? 3 2 34 4", SPOT).Pick(27, 1, "1 3 4", $"{G} | {D}").Pick(28, 1, "1 3 4 2 . .", G)
      .Pick(29, 1, "1 34? 4 2 34 4? | 1 34? 3 2 34 4", SPOT).Pick(35, 1, "1 3 4", $"{G} | {D}").Pick(36, 1, "1 3 4 2 . .", EM)
      .Pick(37, 1, "1 . . 2? . 3? | 1 . . 3? . 2?", $"{EM} | {A} | {EM} | {A} | {C} | {G} | {AM} | {BM} | {EM} | {A} | {EM} | {A} | {C} | {G} | {AM}")
      .Pick(53, 1, "1 3 4 2 34? 4 | 1 3 4 2 34 3?", WOOD).Pick(61, 1, "1 34? 4 2 34 4? | 1 34? 3 2 34 4", SPOT).Pick(67, 1, "1 3 4", $"{G} | {D}").Pick(68, 1, "1 3 4 2 . .", G)
      .Pick(69, 1, "1 . 4 2 . 3", $"{EM} | {A} | {BM}").Play(72, "[E3 B3 E4 G4 B4]*6 | _*6", 0.9)
      .Swell((1, 0.62), (5, 0.54), (13, 0.6), (21, 0.66), (28, 0.6), (29, 0.68), (36, 0.55), (37, 0.42), (45, 0.4), (53, 0.64), (61, 0.74), (68, 0.6), (72, 0.5));

    // The fiddle stays behind the recorder, until the trees get close to each other.
    tune.Add(new Part("fiddle", band.Viola(3600), 6, new Seat(0.95, 1.6), -25, 0.4) { Role = Role.Melody, Freedom = 1.3, Pulse = 0.06, Grace = 0.05, Breath = 3.8 })
      .Play(13, "E4*3 G4*3 | G4*3 D4*3 | F#4*3 D4*3 | E4*5 - | E4*3 G4*3 | A4*3 C#5*3 | F#4*3 D4*3 | E4*5 -", 0.7)
      .Play(29, "B4*2 G4 D4 G4 B4 | C5*2 G4 E4*2 G4 | B4 C5 B4 G4*2 D4 | F#4*3 D4*2.5 -/2 | B4*2 G4 D4 G4 B4 | E5*2 D5 C5*2 G4 | G4 F#4 G4 A4 G4 F#4 | G4*3 E4*2 -", 0.8)
      .Play(37, "B3*6 | C#4*5 - | B3*6 | C#4*5 - | C4*6 | D4*5 - | E4*3 C4*3 | D4*3 F#4*2 -", 0.5).Play(45, "B3*6 | C#4*5 - | E4*6 | E4*5 - | E4*6 | D4*5 - | C4*6 | D4*4 -*2", 0.5)
      .Play(53, "E4*3 G4*3 | G4*3 D4*3 | F#4*3 D4*3 | E4*5 - | E4*3 G4*3 | A4*3 C#5*3 | F#4*3 D4*3 | E4*5 -", 0.75)
      .Play(61, "B4*2 G4 D4 G4 B4 | C5*2 G4 E4*2 G4 | B4 C5 B4 G4*2 D4 | F#4*3 D4*2.5 -/2 | B4*2 G4 D4 G4 B4 | E5*2 D5 C5*2 G4 | G4 F#4 G4 A4 G4 F#4 | G4*5 -", 0.85)
      .Play(69, "E4*3 G4*3 | A4*3 G4*3 | F#4*3 D4*3 | E4*5 -", 0.7)
      .Swell((13, 0.5), (29, 0.6), (36, 0.5), (37, 0.55), (41, 0.72), (44, 0.55), (45, 0.5), (51, 0.62), (52, 0.42), (53, 0.6), (61, 0.7), (66, 0.82), (69, 0.5), (73, 0.38));
    // Where the trees are close to each other only one of them goes on playing, on a bigger lute, to keep up the spirits.
    tune.Add(new Part("big lute", band.Guitar(0.35), 6, new Seat(-0.2, 1.0), -20.5, 0.3) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.08, Grace = 0.06, Pedal = 2 })
      .Play(37, "(D4)E4*3 (F#4)G4*2 F#4? | E4*3 A3? C#4? E4? | (F#4)G4*3 B4*2 A4? | A4*3 E4? C#4? A3? | (F#4)G4*3 E4*2 D4? | D4*2 E4? G4*3 | A4*2 B4? A4 G4 E4 | F#4*4 D4? B3?")
      .Play(45, "B3*2 D4 E4 A4*2 | G4*3 E4*3 | (F#4)G4*3 B4*3 | C#5*3 A4? E4? C#4? | C5*3 B4 A4 G4 | (A4)G4*3 D4*3 | E4 G4 A4 C5 B4 A4 | F#4*4 -*2", 0.8)
      .Swell((37, 0.56), (41, 0.72), (44, 0.58), (45, 0.5), (49, 0.62), (53, 0.4));
    // Somebody is calling from the other side of the valley.
    tune.Add(new Part("horn", band.Horns(), 6, new Seat(-1.4, 3.0), -28, 0.6) { Role = Role.Melody, Pulse = 0.05 })
      .Play(38, "-*3 E3 A3 B3 | E4*4.5 -*1.5 | -*3 E3 A3 C#4 | E4*4.5 -*1.5", 0.8).Play(44, "-*3 F#3*3").Play(45, "-*6 | -*3 E3 A3 B3 | E4*4.5 -*1.5", 0.55)
      .Swell((38, 0.5), (41, 0.6), (45, 0.42));

    tune.Add(new Part("plucked bass", band.Bass(), 6, new Seat(0.05, 1.7), -21.5, 0.08) { Role = Role.Bass, Pulse = 0.19 })
      .Play(5, "E2*3 B1*2.5 -/2 | G2*3 D2*2.5 -/2 | D2*3 A1*2.5 -/2 | E2*3 B1*2.5 -/2 | E2*3 B1*2.5 -/2 | A1*3 E2*2.5 -/2 | B1*3 F#2*2.5 -/2 | E2*4 -*2")
      .Play(13, "E2*3 B1*2.5 -/2 | G2*3 D2*2.5 -/2 | D2*3 A1*2.5 -/2 | E2*3 B1*2.5 -/2 | E2*3 B1*2.5 -/2 | A1*3 E2*2.5 -/2 | B1*3 F#2*2.5 -/2 | E2*3 D2*2 -")
      .Play(21, "G2*3 D2*2.5 -/2 | C2*3 G2*2.5 -/2 | G2*3 B1*2.5 -/2 | D2*3 A1*2.5 -/2 | G2*3 D2*2.5 -/2 | C2*3 E2*2.5 -/2 | D2*3 D2*2.5 -/2 | G2*4 -*2")
      .Play(29, "G2*3 D2*2.5 -/2 | C2*3 G2*2.5 -/2 | G2*3 B1*2.5 -/2 | D2*3 A1*2.5 -/2 | G2*3 D2*2.5 -/2 | C2*3 E2*2.5 -/2 | D2*3 D2*2.5 -/2 | E2*4 -*2")
      .Play(37, "E2*5 - | A1*5 - | E2*5 - | A1*5 - | C2*5 - | G2*5 - | A1*5 - | B1*5 - | E2*5 - | A1*5 - | E2*5 - | A1*5 - | C2*5 - | G2*5 - | A1*5 - | B1*3 -*3", 0.8)
      .Play(53, "E2*3 B1*2.5 -/2 | G2*3 D2*2.5 -/2 | D2*3 A1*2.5 -/2 | E2*3 B1*2.5 -/2 | E2*3 B1*2.5 -/2 | A1*3 E2*2.5 -/2 | B1*3 F#2*2.5 -/2 | E2*3 D2*2 -")
      .Play(61, "G2*3 D2*2.5 -/2 | C2*3 G2*2.5 -/2 | G2*3 B1*2.5 -/2 | D2*3 A1*2.5 -/2 | G2*3 D2*2.5 -/2 | C2*3 E2*2.5 -/2 | D2*3 D2*2.5 -/2 | G2*4 -*2")
      .Play(69, "E2*5 - | A1*5 - | B1*5 - | E2*6 | _*4 -*2", 0.85)
      .Swell((5, 0.55), (13, 0.62), (21, 0.7), (36, 0.6), (37, 0.45), (45, 0.4), (53, 0.68), (61, 0.78), (69, 0.55), (73, 0.42));

    tune.Add(new Part("frame drum", band.Taiko(), 6, new Seat(-0.1, 1.9), -30, 0.28) { Role = Role.Beat, Pulse = 0.13 })
      .Tap(13, 8, 1, "a.ba.b|a.babb", ('a', 47, 0.6), ('b', 57, 0.3)).Tap(21, 15, 1, "a.ba.b|a.babb", ('a', 47, 0.66), ('b', 57, 0.34)).Play(36, "B2 -*5").Tap(37, 15, 1, "a.....|a..b..", ('a', 47, 0.4), ('b', 57, 0.24))
      .Tap(53, 15, 1, "a.ba.b|a.babb", ('a', 47, 0.72), ('b', 57, 0.38)).Play(68, "B2 -*5")
      .Swell((13, 0.5), (21, 0.66), (29, 0.72), (53, 0.7), (61, 0.84), (68, 0.7));
    tune.Add(new Part("tambourine", band.Hands(), 6, new Seat(1.3, 1.9), -40, 0.3) { Role = Role.Beat, Pulse = 0 })
      .Tap(29, 7, 1, "..x..x", ('x', 54, 0.42)).Tap(61, 7, 1, "..x..x|..x.xx", ('x', 54, 0.5)).Swell((29, 0.6), (61, 0.7));
    // The woodpecker.
    tune.Add(new Part("woodpecker", band.Blocks(), 6, new Seat(1.6, 3.2), -40, 0.9) { Role = Role.Beat, Pulse = 0 })
      .Play(4, $"-*2 {TOK} -*1.5", 0.8).Play(45, $"-*2 {TOK} -*1.5").Play(47, $"-*3 {TOK} -/2").Play(49, $"-*2 {TOK} -*1.5").Play(51, $"-*3 {TOK} -/2").Play(52, $"-*3 {TOK} -/2", 1.2)
      .Play(73, $"-*3 {TOK} -/2")
      .Swell((4, 0.55), (45, 0.55), (52, 0.75), (73, 0.7));
    return tune;
  }
}
