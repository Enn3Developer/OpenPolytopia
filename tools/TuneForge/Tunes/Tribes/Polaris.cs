namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Polaris: somebody small and round crosses a large white field, and has all the time in the world. A thumb piano with frost
/// on its tines waddles from a rest to the next, the sky sings very far above it, and at the end of every other phrase
/// everybody shivers, politely.
/// </summary>
public static class Polaris {
  private const string WADDLE = "E5 -/2 B4/2 G4 -/2 A4/2 | B4 -/2 C#5/2 A4*1.5 -/2 | E5 -/2 B4/2 G4 -/2 F#4/2 | A4 -/2 F#4/2 D4*1.5 -/2";
  private const string SLIP = "G4 -/2 A4/2 B4 -/2 E5/2 | D5 -/2 B4/2 F#4*1.5 -/2 | E4/2 G4/2 A4/2 B4/2 C5/2 B4/2 A4/2 F#4/2 | E4*1.5 -*2.5";
  // On the way back it isn't alone any more: the other one is larger, and says the same thing further down.
  private const string LARGER = "E4 -/2 B3/2 G3 -/2 A3/2 | B3 -/2 C#4/2 A3*1.5 -/2 | E4 -/2 B3/2 G3 -/2 F#3/2 | A3 -/2 F#3/2 D3*1.5 -/2";
  private const string AGREED = "- E5/2? B4/2? - G4/2? A4/2? | -*2.5 A4/2? C#5/2? E5/2? | - G5/2? E5/2? - B4/2? A4/2? | -*2.5 A4/2? F#4/2? D4/2?";
  private const string SAME_SLIP = "G4/2 B4/2? E5 -/2 D5/2? B4/2 E5/2 | D5 -/2 B4/2 F#4 A4/2? F#4/2? | E4/2 G4/2 A4/2 B4/2 C5/2! B4/2 A4/2 F#4/2 | E4*1.5 -*2.5";
  private const string EM = "E2 B2 G3 B3 E4", A_E = "E2 A2 E3 A3 C#4", D = "D2 A2 F#3 A3 D4", C = "C3 G3 B3 E4 G4", BM = "B2 F#3 A3 D4 F#4", AM = "A2 E3 G3 C4 E4";

  public static Tune Write(Band band) {
    var tune = new Tune("Cold Hands", 82, 4, 31) { Seed = 115, Echo = 3.0, Loops = false, Tail = 3.4, Fermata = 1, Lilt = 0.13, Sway = 0.022, Even = 0.4, Human = 1.3 }
      .Harmonize("""
        Em | Em |
        Em | A/E | Em | D | Cmaj7 | Bm7 | Am7 | Em |
        G | D/F# | Em7 | A | Cmaj7 | G/B | Am7 | Bm7 |
        Em | A/E | Em | D | Cmaj7 | Bm7 | Am7 | Em |
        Cmaj7 | Bm7 | Am7 | D9sus4 | G6
        """)
      .Breathe(0.05, 3, 7).Breathe(0.10, 11, 19).Breathe(0.08, 27, 31).Settle(28, 0.35);

    tune.Add(new Part("frosted thumb piano", band.Kalimba(0.16, Menu.Tines("D4 E4 F#4 G4 A4 B4 C5 C#5 D5 E5 G5")), 4, new Seat(0.25, 1.1), -20.5, 0.36) { Role = Role.Melody, Freedom = 1.4, Pulse = 0.12, Grace = 0.06 })
      .Play(1, "-*2 -/2 B4/2? G4/2? A4/2? | B4 -/2 A4/2? G4 -", 0.85).Play(3, WADDLE).Play(7, SLIP)
      .Play(12, "-*2 -/2 A4/2? D5/2? F#4/2?", 0.75).Play(14, "-*2 -/2 E5/2? C#5/2? A4/2?", 0.75).Play(16, "-*2 -/2 D5/2? B4/2? G4/2?", 0.75).Play(18, "-*2 -/2 B4/2? D5/2? E5/2?", 0.8)
      .Play(19, AGREED).Play(23, SAME_SLIP)
      .Play(27, "G4 -/2 A4/2 B4 -/2 E5/2 | D5 -/2 B4/2 F#4*1.5 -/2 | E4/2 G4/2 A4/2 C5/2 B4 -/2 A4/2 | G4 A4 -*2 | [D4 G4 B4]*4", 0.9)
      .Swell((1, 0.56), (3, 0.62), (7, 0.72), (10, 0.6), (12, 0.5), (19, 0.7), (23, 0.84), (26, 0.62), (27, 0.66), (31, 0.55));
    // The frost.
    tune.Add(new Part("glockenspiel", band.Glockenspiel(2600), 4, new Seat(0.6, 1.6), -37, 0.55) { Role = Role.Melody, Freedom = 1.4, Pulse = 0.06 })
      .Play(1, "E6 -/2 B5/2 G5 -", 0.9)
      .Play(19, "E6 -/2 B5/2 G5 - | -*2 A5*1.5 -/2 | E6 -/2 B5/2 G5 - | -*2 D6*1.5 -/2 | G5 -*1.5 -/2 E6/2 -/2 | D6 -*3 | -*2 C6/2 B5/2 A5 | E6? -*3", 0.85).Play(27, "-*2 B5? - | -*2 F#5? - | -*2 A5? - | -*4 | - D6? B5*2?")
      .Swell((1, 0.7), (3, 0.5), (19, 0.6), (26, 0.5), (31, 0.55));

    // As high as a bow goes, and as far.
    tune.Add(new Part("sky", band.HighStrings(), 4, new Seat(0.4, 2.8), -29.5, 0.6) { Role = Role.Melody, Players = 2, Freedom = 1.2, Pulse = 0 })
      .Play(1, "B5*4 | B5*3.5 -/2", 0.7).Play(3, "E5*4 | E5*4 | G5*4 | F#5*3.5 -/2 | E5*4 | F#5*4 | G5*4 | G5*3 -", 0.5)
      .Play(11, "B4*3 D5 | A4*3 F#4 | G4*2 B4 E5 | C#5*3.5 -/2 | E5*3 D5 | D5*2 B4*2 | C5*2 B4 A4 | A4*2 F#4*1.5 -/2", 0.6)
      .Play(19, "G5*4 | A5*4 | B5*4 | A5*3.5 -/2 | G5*4 | F#5*4 | E5*2 G5*2 | G5*3 -", 0.55).Play(27, "G5*4 | F#5*4 | E5*2 G5*2 | A5*2 G5*2 | G5*4", 0.6)
      .Swell((1, 0.6), (3, 0.42), (10, 0.45), (11, 0.62), (14, 0.78), (15, 0.8), (18.6, 0.5), (19, 0.5), (23, 0.62), (27, 0.55), (31, 0.56), (33, 0.35));
    // Somebody whistles it down here with their hands in their pockets, and somebody else joins in with gloves on.
    tune.Add(new Part("clarinet", band.Clarinet(), 4, new Seat(0.5, 1.5), -21.5, 0.42) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.03, Grace = 0.09, Breath = 4.4 })
      .Play(11, "B4*3 D5 | (B4)A4*3 F#4 | G4*2 B4 E5 | (D5)C#5*3.5 -/2").Play(15, "E5*3 D5 | (E5)D5*2 B4*2 | C5*2 B4 A4 | (B4)A4*2 F#4*1.5 -/2")
      .Play(19, LARGER, 1.05).Play(23, "E4*2 G4*2 | F#4*2 D4*2 | C4*2 E4 D#4 | E4*1.5 -*2.5", 0.6)
      .Play(27, "E4*2 G4*2 | F#4*2 D4*2 | E4*2 C4*2 | D4*3 - | [B3]*4", 0.55)
      .Swell((11, 0.52), (13.6, 0.64), (15, 0.7), (18.8, 0.5), (19, 0.66), (22.8, 0.6), (23, 0.52), (27, 0.48), (32, 0.4));
    tune.Add(new Part("bow", band.Viola(3000), 4, new Seat(-0.4, 1.7), -26.5, 0.46) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.03, Grace = 0.09, Breath = 5 })
      .Play(11, "D4*4 | D4*4 | B3*2 D4*2 | E4*3.5 -/2 | B3 D4/2 E4/2 A4*2 | G4*2 E4*2 | E4*2 G4 E4 | F#4*2 D4*1.5 -/2")
      .Swell((11, 0.5), (15, 0.74), (18.8, 0.48));
    tune.Add(new Part("strings", band.Strings(2200), 4, new Seat(-1.4, 2.7), -34, 0.5) { Players = 2, Pulse = 0, Holds = true })
      .Play(11, "[G3 B3 D4]*4 | [F#3 A3 D4]*4 | [G3 B3 D4]*4 | [G3 A3 C#4]*4 | [G3 B3 E4]*4 | [G3 B3 D4]*4 | [G3 A3 C4]*4 | [F#3 A3 D4]*3.5 -/2").Play(27, "[G3 B3 E4]*4 | [F#3 A3 D4]*4 | [G3 A3 C4]*4 | [G3 A3 C4]*4 | [G3 B3 E4]*4", 0.9)
      .Swell((11, 0.55), (15, 0.78), (18.6, 0.5), (27, 0.62), (31, 0.66), (33, 0.35));

    tune.Add(new Part("plucked strings", band.Pizzicato(), 4, new Seat(-0.9, 1.7), -27.5, 0.36) { Players = 2, Pulse = 0.13 })
      .Play(1, "- [B3 E4]? - [B3 E4]? | - [B3 E4]? - [B3 E4]?").Play(3, "- [B3 E4]? - [B3 E4]? | - [A3 C#4]? - [A3 C#4]? | - [B3 E4]? - [B3 E4]? | - [A3 D4]? - [A3 D4]? | - [B3 E4]? - [B3 E4]? | - [A3 D4]? - [A3 D4]? | - [G3 C4]? - [A3 D#4]? | [E3 B3]? -*3")
      .Play(19, "- [B3 E4]? - [B3 E4]? | - [A3 C#4]? - [A3 C#4]? | - [B3 E4]? - [B3 E4]? | - [A3 D4]? - [A3 D4]? | - [B3 E4]? - [B3 E4]? | - [A3 D4]? - [A3 D4]? | - [G3 C4]? - [A3 D#4]? | [E3 B3]? -*3").Play(27, "- [B3 E4]? -*2 | - [A3 D4]? -*2 | - [G3 C4]? -*2 | -*4 | -*2 G3/2 D4/2? -")
      .Swell((3, 0.55), (10, 0.6), (19, 0.66), (26, 0.6), (31, 0.7));
    tune.Add(new Part("harp", band.Harp(), 4, new Seat(1.1, 1.4), -24, 0.4) { Freedom = 1.2, Pulse = 0.13 })
      .Pick(11, 2, "1 2 3 4 5 4 3 .", $"G2 D3 G3 B3 D4 | F#2 D3 A3 D4 F#4 | {EM} | A2 E3 G3 C#4 E4 | {C} | B2 G3 B3 D4 G4 | {AM} | {BM}").Play(30, "-*2 A3/2? D4/2? G4/2? A4/2?", 0.9).Play(31, "[G2 D3 B3 D4 E4]*4", 0.85)
      .Swell((11, 0.55), (15, 0.7), (18, 0.5), (31, 0.55));
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(0, 1.8), -22, 0.08) { Role = Role.Bass, Pulse = 0.22 })
      .Play(1, "E2*0.75 -*1.25 B1*0.75 -*1.25 | E2*0.75 -*1.25 B1 D2?")
      .Play(3, "E2*0.75 -*1.25 B1*0.75 -*1.25 | E2*0.75 -*1.25 A1*0.75 -*1.25 | E2*0.75 -*1.25 B1*0.75 -*1.25 | D2*0.75 -*1.25 A1*0.75 -*1.25 | C2*0.75 -*1.25 G2*0.75 -*1.25 | B1*0.75 -*1.25 F#2*0.75 -*1.25 | A1*0.75 -*1.25 B1*0.75 -*1.25 | E2*0.75 -*2.25 F#2?")
      .Play(11, "G2*4 | F#2*4 | E2*4 | A1*4 | C2*4 | B1*4 | A1*4 | B1*2 B1/2 -/2 D2?", 0.85)
      .Play(19, "E2*0.75 -*1.25 B1*0.75 -*1.25 | E2*0.75 -*1.25 A1*0.75 -*1.25 | E2*0.75 -*1.25 B1*0.75 -*1.25 | D2*0.75 -*1.25 A1*0.75 -*1.25 | C2*0.75 -*1.25 G2*0.75 -*1.25 | B1*0.75 -*1.25 F#2*0.75 -*1.25 | A1*0.75 -*1.25 B1*0.75 -*1.25 | E2*0.75 -*3.25").Play(27, "C2*3 - | B1*3 - | A1*3 - | D2*3 - | G2*3 G2/2? -/2")
      .Swell((1, 0.62), (3, 0.6), (11, 0.55), (15, 0.66), (19, 0.7), (26, 0.6), (31, 0.6));

    // Brrr.
    tune.Add(new Part("shivers", band.Shivers(), 4, new Seat(1.3, 2.2), -33, 0.4) { Players = 2, Pulse = 0 })
      .Play(6, "-*2.5 [D5 F#5]*1.5").Play(10, "-*1.5 [B4 E5]*1.5 -").Play(22, "-*2.5 [D5 F#5]*1.5").Play(26, "-*1.5 [B4 E5]*2 -/2").Swell((6, 0.6), (10, 0.7), (22, 0.72), (26, 0.85));
    tune.Add(new Part("teeth", band.Blocks(), 4, new Seat(0.8, 1.3), -40, 0.34) { Role = Role.Beat, Pulse = 0 })
      .Play(10, "-*2 D4*1%9? -", 0.7).Play(26, "-*2 D4*1.5%9? -/2", 0.8).Swell((10, 0.6), (26, 0.8));
    tune.Add(new Part("snow underfoot", band.Shaker(), 4, new Seat(-0.4, 1.3), -40.5, 0.2) { Role = Role.Beat, Pulse = 0.06 })
      .Tap(3, 7, 2, "x..sx..s", ('x', 82, 0.7), ('s', 82, 0.4)).Tap(19, 7, 2, "x..sx..s", ('x', 82, 0.8), ('s', 82, 0.45)).Swell((3, 0.6), (19, 0.75));
    return tune;
  }
}
