namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Aquarion: a town where the stairs go down into the sea and nobody has changed their habits. Three beats up and two beats
/// down, like something large that breathes; the low strings never step from a note to another, they float over. Now and then
/// there is a bubble.
/// </summary>
public static class Aquarion {
  private const string EM = "E3 B3 D4 G4 B4", A_E = "E3 A3 C#4 E4 A4", A = "A2 E3 C#4 F#4 A4", C = "C3 G3 B3 E4 G4", G_B = "B2 G3 D4 G4 B4", AM = "A2 E3 C4 E4 G4", B7SUS = "B2 F#3 A3 E4 F#4";
  private const string D = "D3 A3 D4 F#4 A4", BM = "B2 F#3 A3 D4 F#4", GMAJ9 = "G2 D3 B3 D4 A4";
  private const string TOWN = $"{EM} | {A_E} | {EM} | {A} | {C} | {G_B} | {AM} | {B7SUS}", CURRENT = $"{C} | {D} | {EM} | {BM} | C3 G3 C4 E4 G4 | {D} | {AM} | {B7SUS}";
  private const string MIND = "B4*1.5 D5/2 E5 F#5*2 | E5*1.5 C#5/2 A4 B4*2 | B4*1.5 D5/2 E5 G5*2 | F#5*1.5 E5/2 C#5 E5*2", THE_WATER = "G5*1.5 F#5/2 E5 B4*2 | D5*1.5 C5/2 B4 G4*2 | A4*1.5 C5/2 E5 D5*2 | B4*4 -";

  // The second time the tune has been in the water for a while.
  private const string RIPPLES = "B4 C#5/2? D5/2 E5/2 D5/2? F#5*2 | E5*1.5 C#5/2 A4/2 C#5/2? B4*2 | B4 C#5/2? D5/2 E5/2 F#5/2? G5*2 | F#5*1.5 E5/2 C#5/2 D5/2? E5*2";
  private const string DEEPER = "G5 A5/2? G5/2 F#5/2 E5/2? B4*2 | D5*1.5 C5/2 B4/2 A4/2? G4*2 | A4/2 B4/2? C5/2 D5/2? E5 D5*2 | (C5)B4*4 -";

  public static Tune Write(Band band) {
    var tune = new Tune("Mind the Water", 92, 5, 28) { Seed = 113, Echo = 2.8, Loops = false, Tail = 2.6, Fermata = 1.2, Lilt = 0, Groups = [3, 2], Sway = 0.028, Even = 0.4, Human = 1.3 }
      .Harmonize("""
        Em7 | Em7 |
        Em7 | A/E | Em7 | A6 | Cmaj7 | G/B | Am7 | B7sus4 |
        Cmaj7 | D | Em7 | Bm7 | Cmaj7 | D | Am7 | B7sus4 |
        Em7 | A/E | Em7 | A6 | Cmaj7 | G/B | Am7 | B7sus4 |
        Gmaj9 | Gmaj9
        """)
      .Breathe(0.06, 3, 7, 23).Breathe(0.10, 11, 19).Breathe(0.10, 27).Settle(25, 0.3);

    // Up and down, and never twice at the same speed.
    const string wave = "1 2 3 4 5 4? 3 4 5? 2 3 4 3? 4 .", swell = "1 2 3 4 5 4 3 4 5 2 3 4 5 4 3?";
    tune.Add(new Part("harp", band.Harp(), 5, new Seat(-0.75, 1.1), -22.5, 0.34) { Pulse = 0.16, Freedom = 1.3 })
      .Pick(1, 3, wave, $"{EM} | {EM}").Pick(3, 3, wave, TOWN).Pick(11, 3, swell, CURRENT).Pick(19, 3, wave, TOWN)
      .Pick(27, 3, "1 2 3 4 5 4 3 4 5 4 3 2 3 4 .", GMAJ9).Play(28, "G2/3 D3/3 B3/3 D4/3 A4/3 B4/3 D5/3 F#5/3 A5 _/3 _", 0.8)
      .Swell((1, 0.62), (3, 0.5), (10, 0.52), (11, 0.56), (14.5, 0.76), (18, 0.55), (19, 0.56), (23, 0.66), (27, 0.52), (29, 0.4));

    tune.Add(new Part("vibraphone", band.Vibraphone(), 5, new Seat(0.45, 1.1), -20.5, 0.36) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.05, Pedal = 0.8 })
      .Play(3, MIND).Play(7, THE_WATER)
      .Play(12, "-*3 A4/2? D5/2? F#5?", 0.8).Play(14, "-*3 D5/2? F#5/2? A5?", 0.8).Play(16, "-*3 F#5/2? D5/2? A4?", 0.8).Play(18, "- B4/2? E5/2? F#5/2? A5/2? B5*2?", 0.75)
      .Play(19, RIPPLES).Play(23, DEEPER).Play(27, "B4 D5/2 E5/2 A5 G5*2 | [B4 E5]*5?", 0.85)
      .Swell((3, 0.6), (6, 0.7), (7, 0.74), (10, 0.55), (12, 0.5), (19, 0.68), (23, 0.84), (26, 0.6), (27, 0.56), (29, 0.42));

    // The current: a flute that swims, and later a bow that follows the tune a bit further down.
    tune.Add(new Part("flute", band.Flute(), 5, new Seat(0.6, 1.5), -21, 0.44) { Role = Role.Melody, Freedom = 1.7, Pulse = 0.03, Grace = 0.09, Breath = 4.6 })
      .Play(11, "E4*3 G4 A4 | F#4*2 (G4)F#4 A4*2 | G4*3 A4 B4 | D5*3 B4*1.5 -/2 | C5*3 B4 A4 | A4*3 F#4*2 | (F#4)E4*3 G4*2 | (G4)F#4*4 -")
      .Play(23, "E4*3 G4*2 | D4*3 B3*2 | C4*3 E4*2 | F#4*4 -", 0.6)
      .Swell((11, 0.52), (14.4, 0.8), (16, 0.68), (18.8, 0.48), (23, 0.5), (27, 0.42));
    tune.Add(new Part("viola", band.Viola(2600), 5, new Seat(-0.1, 1.9), -27, 0.48) { Role = Role.Melody, Freedom = 1.6, Pulse = 0.02, Breath = 5 })
      .Play(19, "-*2 G4*3 | -*2 E4*3 | -*2 G4*3 | -*2 C#5*3 | E4*3 G4*2 | G4*3 D4*2 | E4*3 C4*2 | D4*4 -", 0.7)
      .Swell((19, 0.5), (23, 0.64), (27, 0.4));
    tune.Add(new Part("choir", band.Choir(1800), 5, new Seat(1.3, 2.8), -36, 0.56) { Players = 2, Pulse = 0, Holds = true })
      .Play(3, "[G3 B3 D4]*5 | [A3 C#4 E4]*5 | [G3 B3 D4]*5 | [A3 C#4 F#4]*5 | [G3 B3 E4]*5 | [G3 B3 D4]*5 | [G3 C4 E4]*5 | [F#3 A3 E4]*4.5 -/2", 0.8)
      .Play(11, "[G3 B3 E4]*5 | [F#3 A3 D4]*5 | [G3 B3 D4]*5 | [F#3 A3 D4]*5 | [G3 C4 E4]*5 | [F#3 A3 D4]*5 | [G3 C4 E4]*5 | [F#3 A3 E4]*4.5 -/2")
      .Play(19, "[G3 B3 D4]*5 | [A3 C#4 E4]*5 | [G3 B3 D4]*5 | [A3 C#4 F#4]*5 | [G3 B3 E4]*5 | [G3 B3 D4]*5 | [G3 C4 E4]*5 | [F#3 A3 E4]*4.5 -/2 | [B3 D4]*3 -*2")
      .Swell((3, 0.5), (7, 0.62), (10, 0.5), (11, 0.62), (14.5, 0.85), (18, 0.55), (19, 0.62), (23, 0.78), (27, 0.6), (29, 0.4));

    // They let go of a note only when they are already in the next one.
    tune.Add(new Part("cello", band.LowGlide(), 5, new Seat(-0.4, 1.7), -27.5, 0.36) { Role = Role.Melody, Freedom = 1.2, Pulse = 0 })
      .Play(3, "E3*4>A3 | A3*4>B3 | B3*4>A3 | A3*4>G3 | G3*4>D3 | D3*4>E3 | E3*4>F#3 | F#3*4 -", 0.8)
      .Play(11, "C3*4>D3 | D3*4>E3 | E3*4>F#3 | F#3*4>G3 | G3*4>A3 | A3*4>E3 | E3*4>F#3 | F#3*4 -")
      .Play(19, "E3*4>A3 | A3*4>B3 | B3*4>A3 | A3*4>G3 | G3*4>D3 | D3*4>E3 | E3*4>F#3 | F#3*4>G3 | G3*4 -", 0.9)
      .Swell((3, 0.5), (7, 0.62), (10, 0.5), (11, 0.6), (14.5, 0.8), (18, 0.55), (19, 0.62), (23, 0.78), (27, 0.55), (29, 0.35));
    tune.Add(new Part("bass", band.Bass(), 5, new Seat(0, 1.9), -22.5, 0.08) { Role = Role.Bass, Pulse = 0.13 })
      .Play(3, "E2*3 B1*2 | E2*3 A1*2 | E2*3 B1*2 | A1*3 E2*2 | C2*3 G2*2 | B1*3 D2*2 | A1*3 E2*2 | B1*5")
      .Play(11, "C2*3 G2*2 | D2*3 A1*2 | E2*3 B1*2 | B1*3 F#2*2 | C2*3 G2*2 | D2*3 A1*2 | A1*3 E2*2 | B1*5")
      .Play(19, "E2*3 B1*2 | E2*3 A1*2 | E2*3 B1*2 | A1*3 E2*2 | C2*3 G2*2 | B1*3 D2*2 | A1*3 E2*2 | B1*5 | G2*5 | G2*5")
      .Swell((3, 0.5), (11, 0.58), (14, 0.7), (18, 0.5), (19, 0.6), (23, 0.7), (27, 0.5), (29, 0.4));

    // Bubbles: one on each side, and one that was late.
    tune.Add(new Part("bubbles", band.Drops(), 5, new Seat(-1.3, 1.4), -34.5, 0.6) { Pulse = 0, Freedom = 1.6 })
      .Play(2, "- D4>G4/4 -/4 E4>A4/4 -*3.25").Play(6, "-*4 A3>E4/4 -*0.75").Play(10, "-*2 B3>F#4/4 -/4 E4>B4/4 -*2.25").Play(14, "-*4.5 F#4>B4/4 -/4").Play(18, "-*2 B3>F#4/4 -/4 E4>B4/4 -/4 A4>E5/4 -*1.75").Play(22, "-*4 A3>E4/4 -*0.75").Play(26, "-*3 B3>F#4/4 -/4 E4>B4/4 -*1.25")
      .Swell((1, 0.6), (10, 0.7), (18, 0.75), (26, 0.7));
    tune.Add(new Part("other bubbles", band.Drops(), 5, new Seat(1.3, 1.4), -34.5, 0.6) { Pulse = 0, Freedom = 1.6 })
      .Play(4, "-*4 E4>A4/4 -*0.75").Play(8, "-*4 D4>G4/4 -*0.75").Play(16, "-*4.5 D4>F#4/4 -/4").Play(20, "-*4 E4>A4/4 -*0.75").Play(24, "-*4 D4>G4/4 -*0.75").Play(28, "-*2 D4>A4/4 -/4 G4>D5/4 -*2.25")
      .Swell((2, 0.6), (12, 0.7), (28, 0.7));
    return tune;
  }
}
