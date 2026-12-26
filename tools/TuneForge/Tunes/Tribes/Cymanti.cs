namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Cymanti: eleven steps in a bar, because whoever is walking has too many legs. Plucked strings keep looking over their
/// shoulder, a bassoon comes out from under a leaf, things click. Every now and then all of it stops at once, and the piece
/// that was on the left is on the right.
/// </summary>
public static class Cymanti {
  // Three, three, two and three.
  private const string LEGS = "E3 -/2 E3/2 G3 E3 -/2 E3/2 Bb3 A3 G3 F3 E3? D3?", MORE_LEGS = "E3 -/2 E3/2 G3 E3 -/2 E3/2 Bb3 B3 Bb3 A3 G3? F3?", OTHERS = "A3 -/2 A3/2 C4 A3 -/2 A3/2 Eb4 D4 C4 Bb3 A3? G3?";
  private const string UNDER_A_LEAF = "E4*3>F4*3 E4*2 Bb3*2.5 -/2 | B3*3 D4*3 E4*4 -", COMES_OUT = "G4*3>F4*3 E4*2 Bb3*2.5 -/2 | A3*3 G3*2 F3 E3*4 -", LOOKS = "A4*3>Bb4*3 A4*2 Eb4*2.5 -/2 | E4*3 G4*3 A4*4 -";

  public static Tune Write(Band band) {
    var tune = new Tune("Something Moved", 272, 11, 34) { Seed = 116, Echo = 2.0, Loops = false, Tail = 1.6, Fermata = 0, Lilt = 0.02, Groups = [3, 3, 2, 3], Sway = 0.016, Even = 0.35, Human = 1.25 }
      .Harmonize("""
        Em7b9 | Em7b9 |
        Em7b9 | Em7b9 | Em7b9 | Em7b9 | Am7b9 | Am7b9 | Em7b9 | Em7b9 |
        Em7b9 | Em7b9 | Em7b9 | Em7b9 | Am7b9 | Am7b9 | Em7b9 | Em7b9 |
        Bbmaj7 | C6 | Bbmaj7 | Dm7 | Bbmaj7 | C6 | Bbmaj7 | E7 |
        Em7b9 | Em7b9 | Am7b9 | Am7b9 | Em7b9 | Em7b9 |
        Em7b9 | Em7b9
        """)
      .Breathe(0.10, 19, 27).Hurry((18, 1), (19, 0.94), (26, 0.94), (27, 1.05), (32, 1.08), (33, 0.96));

    tune.Add(new Part("plucked strings", band.Pizzicato(), 11, new Seat(-0.8, 1.3), -21.5, 0.26) { Players = 2, Pulse = 0.26 })
      .Play(1, $"{LEGS} | {MORE_LEGS}").Play(3, $"{LEGS} | {MORE_LEGS} | {LEGS} | {MORE_LEGS} | {OTHERS} | {OTHERS} | {LEGS} | E3 -/2 E3/2 G3 -*8")
      .Play(11, $"{LEGS} | {MORE_LEGS} | {LEGS} | {MORE_LEGS} | {OTHERS} | {OTHERS} | {LEGS} | E3 -/2 E3/2 G3 -*8")
      .Play(19, "- [D4 F4]? [D4 F4]? - [D4 F4]? [D4 F4]? - [D4 F4]? - [D4 F4]? [D4 F4]? | - [E4 G4]? [E4 G4]? - [E4 G4]? [E4 G4]? - [E4 G4]? - [E4 G4]? [E4 G4]? | - [D4 F4]? [D4 F4]? - [D4 F4]? [D4 F4]? - [D4 F4]? - [D4 F4]? [D4 F4]? | - [D4 F4]? [D4 F4]? - [D4 F4]? [D4 F4]? - [D4 F4]? - [C4 E4]? [C4 E4]?")
      .Play(23, "- [D4 F4]? [D4 F4]? - [D4 F4]? [D4 F4]? - [D4 F4]? - [D4 F4]? [D4 F4]? | - [E4 G4]? [E4 G4]? - [E4 G4]? [E4 G4]? - [E4 G4]? - [E4 G4]? [E4 G4]? | - [D4 F4]? [D4 F4]? - [D4 F4]? [D4 F4]? - [D4 F4]? - [D4 F4]? [D4 F4]? | - [D4 G#4]? [D4 G#4]? - [D4 G#4]? [D4 G#4]? - [D4 G#4]? -*3")
      .Play(27, $"{LEGS} | {MORE_LEGS} | {OTHERS} | {OTHERS} | {LEGS} | {MORE_LEGS} | E3 -/2 E3/2 G3 -*8 | [E3 B3 E4]*2 -*9")
      .Swell((1, 0.62), (3, 0.56), (7, 0.7), (10, 0.6), (11, 0.62), (15, 0.8), (18, 0.6), (19, 0.6), (25, 0.7), (27, 0.66), (31, 0.82), (33, 0.6), (34, 0.62));
    tune.Add(new Part("bassoon", band.Bassoon(), 11, new Seat(0.4, 1.5), -21, 0.36) { Role = Role.Melody, Breath = 3.6, Freedom = 1.4, Pulse = 0.04, Grace = 0.07 })
      .Play(3, UNDER_A_LEAF).Play(5, COMES_OUT).Play(7, LOOKS).Play(9, "G4*3>F4*3 E4*2 Bb3*2.5 -/2 | B3*3 -*8")
      .Play(11, UNDER_A_LEAF).Play(13, COMES_OUT).Play(15, LOOKS).Play(17, "G4*3>F4*3 E4*2 Bb3*2.5 -/2 | B3*3 -*8")
      .Play(27, UNDER_A_LEAF).Play(29, LOOKS).Play(31, "G4*3>F4*3 E4*2 Bb3*2.5 -/2 | A3*3 G3*2 F3 E3*4 - | B3*3 -*8", 1)
      .Swell((3, 0.58), (5, 0.7), (7, 0.82), (10, 0.6), (11, 0.64), (15, 0.88), (18, 0.6), (27, 0.7), (29, 0.92), (32, 0.7), (33, 0.55));
    // It answers from the other side, upside down.
    tune.Add(new Part("clarinet", band.Clarinet(), 11, new Seat(-0.5, 1.8), -24, 0.4) { Role = Role.Melody, Freedom = 1.3, Pulse = 0.04, Grace = 0.05 })
      .Play(11, "-*11 | -*6 E5? D5? Bb4 G4? - | -*11 | -*6 (Bb4)B4? G4? E4? D4? -", 0.9).Play(15, "C4*3 Bb3*3 A3*2 C4*2.5 -/2 | C4*3 Bb3*3 A3*4 -", 0.8)
      .Play(27, "-*6 E5? D5? Bb4 G4? - | -*6 (Bb4)B4? G4? E4? D4? - | C4*3 Bb3*3 A3*2 C4*2.5 -/2 | C4*3 Bb3*3 A3*4 -", 0.95)
      .Swell((11, 0.6), (18, 0.6), (27, 0.75), (31, 0.7));
    // A lullaby for something with eyes on stalks. Whoever whistles it thinks that nobody is there.
    tune.Add(new Part("whistle", band.Whistle(), 11, new Seat(0.3, 1.5), -23.5, 0.26) { Role = Role.Melody, Freedom = 1.4, Pulse = 0.03, Grace = 0.07 })
      .Play(19, "Bb5*3 A5*3 G5*2 F5*3 | E5*3 G5*3 (Bb5)A5*4.5 -/2 | A4*3 C5*1.5 D5*1.5 G5*4.5 -/2 | F5*6 D5*2 E5*2.5 -/2")
      .Play(23, "Bb5*3 A5*3 G5*2 F5*3 | G5*3 A5*3 C6*4.5 -/2 | D6*3 C6*3 Bb5*2 A5*3 | A5>G#5*6 B5*4 -")
      .Swell((19, 0.55), (22, 0.62), (23, 0.62), (25, 0.85), (26.5, 0.6));
    tune.Add(new Part("whoever is there", band.Oohs(), 11, new Seat(-1.2, 2.8), -34, 0.6) { Role = Role.Melody, Players = 2, Pulse = 0 })
      .Play(23, "[Bb3 F4]*10 - | [C4 G4]*10 - | [Bb3 F4]*10 - | [B3 E4]*9 -*2")
      .Swell((19, 0.55), (22, 0.62), (23, 0.62), (25, 0.85), (26.5, 0.6));
    tune.Add(new Part("low reed", band.Bassoon(), 11, new Seat(-0.2, 1.9), -24, 0.3) { Role = Role.Bass, Pulse = 0.13 })
      .Play(19, "Bb1*5.5 -/2 F2*4.5 -/2 | C2*5.5 -/2 G2*4.5 -/2 | Bb1*5.5 -/2 F2*4.5 -/2 | D2*5.5 -/2 A2*4.5 -/2 | Bb1*5.5 -/2 F2*4.5 -/2 | C2*5.5 -/2 G2*4.5 -/2 | Bb1*5.5 -/2 F2*4.5 -/2 | E2*8 -*3")
      .Swell((19, 0.5), (25, 0.7), (27, 0.5));
    tune.Add(new Part("bass", band.Bass(), 11, new Seat(0, 1.8), -22, 0.08) { Role = Role.Bass, Pulse = 0.19 })
      .Play(3, "E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 F2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 F2*2 - | A1*2.5 -/2 A1*2.5 -/2 -*2 E2*2 - | A1*2.5 -/2 A1*2.5 -/2 -*2 G2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -*8.5")
      .Play(11, "E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 F2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 F2*2 - | A1*2.5 -/2 A1*2.5 -/2 -*2 E2*2 - | A1*2.5 -/2 A1*2.5 -/2 -*2 G2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -*8.5")
      .Play(27, "E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 F2*2 - | A1*2.5 -/2 A1*2.5 -/2 -*2 E2*2 - | A1*2.5 -/2 A1*2.5 -/2 -*2 G2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 E2*2 - | E2*2.5 -/2 E2*2.5 -/2 -*2 F2*2 - | E2*2.5 -*8.5 | E2*2 -*9")
      .Swell((3, 0.6), (7, 0.7), (11, 0.66), (15, 0.8), (18, 0.6), (27, 0.75), (31, 0.88), (33, 0.62), (34, 0.75));

    // Legs. A great many of them, from the left to the right.
    const string scuttle = "E4/2? F4/2? G4/2? F4/2? E4/2 Bb3/2?", back = "Bb3/2? E4/2? F4/2? G4/2? F4/2 E4/2?";
    tune.Add(new Part("marimba, left", band.Marimba(), 11, new Seat(-1.5, 1.4), -27, 0.3) { Pulse = 0.08, Freedom = 1.4 })
      .Play(4, $"-*8 {scuttle}").Play(8, $"-*8 {scuttle}").Play(12, $"-*3 {scuttle} -*5").Play(16, $"-*8 {scuttle}").Play(22, "-*8 A3/2? B3/2? C4/2? E4/2? G4/2? A4/2?").Play(28, $"-*8 {scuttle}").Play(30, $"-*8 {scuttle}").Play(32, $"-*3 {scuttle} -*5").Play(33, $"-*4 {scuttle} -*4", 0.85)
      .Swell((4, 0.55), (16, 0.75), (22, 0.6), (30, 0.85), (33, 0.5));
    tune.Add(new Part("marimba, right", band.Marimba(), 11, new Seat(1.5, 1.4), -27, 0.3) { Pulse = 0.08, Freedom = 1.4 })
      .Play(6, $"-*8 {back}").Play(12, $"-*6 {back} -*2").Play(14, $"-*8 {back}").Play(26, "-*8 E3/2? G#3/2? B3/2? D4/2? E4/2? G#4/2?").Play(29, $"-*8 {back}").Play(31, $"-*8 {back}").Play(32, $"-*6 {back} -*2").Play(33, $"-*7 {back} -", 0.75)
      .Swell((6, 0.55), (14, 0.75), (26, 0.7), (31, 0.85), (33, 0.42));

    // Whatever clicks.
    tune.Add(new Part("mandibles", band.Castanets(), 11, new Seat(1.0, 1.1), -38, 0.26) { Role = Role.Beat, Pulse = 0 })
      .Tap(1, 9, 1, "x..x..x.x..|x..x.xx.x.x", ('x', 60, 0.5)).Tap(11, 7, 1, "x..x..x.x..|x..x.xx.x.x", ('x', 60, 0.6)).Play(10, "-*6 C4*1.5%6? -*3.5").Play(18, "-*8 C4*1.5%6? -*1.5").Tap(19, 8, 1, "x.....x....", ('x', 60, 0.4)).Tap(27, 6, 1, "x..x..x.x..|x..x.xx.x.x", ('x', 60, 0.7)).Play(33, "-*9 C4*1%6? -").Play(34, "-*3 C4? -*7")
      .Swell((1, 0.6), (3, 0.5), (9, 0.6), (18, 0.55), (27, 0.75), (33, 0.5), (34, 0.7));
    tune.Add(new Part("husks", band.Hands(5000), 11, new Seat(-1.1, 1.6), -43, 0.3) { Role = Role.Beat, Pulse = 0 })
      .Tap(7, 3, 1, "..c..c..g..", ('c', 69, 0.4), ('g', 73, 0.45)).Tap(11, 7, 1, "..c..c..g..|..c..c.c.g.", ('c', 69, 0.45), ('g', 73, 0.5)).Tap(27, 6, 1, "..c..c..g..|..c..c.c.g.", ('c', 69, 0.5), ('g', 73, 0.55))
      .Swell((7, 0.5), (15, 0.7), (18, 0.6), (26, 0.6), (31, 0.8));
    tune.Add(new Part("frame drum", band.Taiko(), 11, new Seat(0.1, 2.0), -29.5, 0.3) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(11, 7, 1, "a..a..b.a.b", ('a', 45, 0.55), ('b', 55, 0.34)).Tap(27, 6, 1, "a..a..b.a.b", ('a', 45, 0.68), ('b', 55, 0.42)).Play(34, "A2 -*10", 0.8)
      .Swell((11, 0.5), (15, 0.72), (17, 0.55), (27, 0.7), (31, 0.88), (34, 0.75));
    return tune;
  }
}
