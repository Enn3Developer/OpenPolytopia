namespace TuneForge.Tunes.Tribes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Bardur: a song for mugs and one fiddle, sung with the mouth full. It stamps on the first beat and leans on the third,
/// like people who dance in boots; the lowest strings hardly move, because that is where the fire is. When it's over
/// somebody has to agree, and does.
/// </summary>
public static class Bardur {
  private const string BEAR_WITH_ME = "C4>D4*1.5 E4/2 F4 | (G4)A4*2 G4 | F4/2 G4/2 F4 E4 | (E4)D4*2 C4 | D4*1.5 E4/2 F4 | A4*1.5 B4/2 C5 | B4/2 A4/2 G4 E4 | (E4)D4*2.5 -/2";
  // With a few more notes in it, and a few more mugs.
  private const string LOUDER = "D4 F4/2 E4/2 D4/2 F4/2 | (G4)A4*1.5 B4/2 A4/2 G4/2 | F4/2 A4/2 G4/2 F4/2 E4/2 G4/2 | (E4)D4*2 C4/2 A3/2 | D4 F4/2 E4/2 D4/2 F4/2 | A4 B4/2 C5/2 D5/2 C5/2 | B4/2 C5/2 B4/2 A4/2 G4/2 E4/2 | (E4)D4*2.5 -/2";
  private const string ONE_MORE_MUG = "A4 A4/2 B4/2 C5 | C5>D5*2! C5/2 B4/2 | C5 B4/2 A4/2 G4 | (G4)A4*2.5 -/2 | A4 A4/2 B4/2 C5 | D5*1.5! E5/2 D5 | C5/2 B4/2 A4 G4/2 F4/2 | (F4)E4*2.5 -/2";
  private const string BEAR_CHORDS = "D3 A3 D4 F4 | F2 C3 A3 C4 | C3 G3 C4 G4 | G2 D3 G3 D4 | D3 A3 D4 F4 | F2 C3 A3 C4 | C3 G3 C4 E4 | D3 A3 D4 F4";

  public static Tune Write(Band band) {
    var tune = new Tune("Bear With Me", 112, 3, 52) { Seed = 103, Echo = 1.8, Loops = false, Tail = 2.4, Fermata = 0.8, Lilt = 0.05, Sway = 0.022, Even = 0.4 }
      .Harmonize("""
        Dm | Dm | Dm | Dm |
        Dm | F | C5 | G5 | Dm | F | C | Dm |
        Dm | F | C5 | G5 | Dm | F | C | Dm |
        Am | G | C | Am | Am | G | F | A7sus4 |
        Dm | Dm | C5 | G5 | Bb | F | C | A7sus4 |
        Dm | F | C5 | G5 | Dm | F | C | Dm |
        F | C | Dm | Dm |
        F | C | D | D
        """)
      .Breathe(0.05, 13, 21).Breathe(0.14, 29).Breathe(0.10, 37).Breathe(0.06, 45, 49).Settle(47, 0.35);

    tune.Add(new Part("fiddle", band.Viola(4600), 3, new Seat(0.4, 1.2), -21, 0.28) { Role = Role.Melody, Freedom = 1.5, Pulse = 0.14, Grace = 0.055, Breath = 4 })
      .Play(1, "[D4 A4]*1.5! [D4 A4]/2? [D4 A4]? | [D4 A4]*1.5! [D4 B4]/2? [D4 A4]? | [D4 A4]*1.5! [D4 A4]/2? [E4 C5]? | [D4 A4]*1.5 -*1.5", 0.9)
      .Play(5, BEAR_WITH_ME).Play(13, "D4*1.5 E4/2 F4 | (G4)A4*2 G4/2 A4/2 | F4/2 G4/2 F4 E4 | (E4)D4*2 C4 | D4 E4/2 D4/2 F4 | A4*1.5 B4/2 C5 | (C5)B4/2 A4/2 G4 E4 | (E4)D4*2.5 -/2").Play(21, ONE_MORE_MUG)
      .Play(29, "D3*1.5 E3/2 F3 | (G3)A3*2 G3 | F3/2 G3/2 F3 E3 | (E3)D3*2.5 -/2 | D3*1.5 E3/2 F3 | A3*1.5 B3/2 C4 | B3/2 A3/2 G3 E3 | (F3)E3*2.5 -/2", 1.05)
      .Play(37, LOUDER).Play(45, "A4*1.5 B4/2 C5 | B4/2 A4/2 G4 E4 | (E4)D4*2 A3 | D4*2.5 -/2 | A4*1.5 B4/2 C5 | B4/2 A4/2 G4 E4 | (E4)D4*3 | _*3")
      .Swell((1, 0.6), (5, 0.6), (10, 0.7), (13, 0.62), (20, 0.58), (21, 0.64), (26, 0.8), (28, 0.56), (29, 0.6), (34, 0.76), (36.8, 0.55), (37, 0.66), (42, 0.82), (45, 0.7), (49, 0.56), (52, 0.42), (53, 0.36));
    // Two strings that nobody has to press down.
    tune.Add(new Part("fiddle, open strings", band.Fiddle(2600), 3, new Seat(0.4, 1.3), -31, 0.28) { Pulse = 0.26 })
      .Play(13, "[D4 A4]*2 [D4 A4]? | A3*2 A3? | [G3 D4]*2 [G3 D4]? | [G3 D4]*2 [G3 D4]? | [D4 A4]*2 [D4 A4]? | A3*2 A3? | [G3 D4]*2 [G3 D4]? | [A3 D4]*2.5 -/2")
      .Play(37, "[D4 A4]*2 [D4 A4]? | A3*2 A3? | [G3 D4]*2 [G3 D4]? | [G3 D4]*2 [G3 D4]? | [D4 A4]*2 [D4 A4]? | A3*2 A3? | [G3 D4]*2 [G3 D4]? | [A3 D4]*2.5 -/2")
      .Swell((13, 0.55), (21, 0.55), (37, 0.66), (45, 0.55));

    // Everybody else, humming: they know the tune, but not the words.
    tune.Add(new Part("humming", band.Hum(), 3, new Seat(-0.8, 2.0), -26, 0.4) { Role = Role.Melody, Players = 2, Pulse = 0.05, Breath = 5 })
      .Play(13, "D3*1.5 E3/2 F3 | A3*2 G3 | F3/2 G3/2 F3 E3 | D3*2 C3 | D3*1.5 E3/2 F3 | A3*1.5 B3/2 C4 | B3/2 A3/2 G3 E3 | D3*2.5 -/2", 0.85)
      .Play(29, "[D3 A3]*3 | [D3 A3]*3 | [C3 G3]*3 | [D3 G3]*2.5 -/2 | [D3 F3]*3 | [C3 F3]*3 | [C3 G3]*3 | [D3 A3]*2.5 -/2", 0.8)
      .Play(37, "[D3 A3]*1.5 E3/2 F3 | [F3 A3]*2 G3 | F3/2 G3/2 F3 E3 | [D3 G3]*2 C3 | [D3 A3]*1.5 E3/2 F3 | [F3 A3]*1.5 B3/2 C4 | B3/2 A3/2 G3 E3 | D3*2.5 -/2")
      .Play(45, "[F3 A3]*3 | [E3 G3]*3 | [D3 F3]*3 | D3*2.5 -/2 | [F3 A3]*3 | [E3 G3]*3 | [D3 F#3 A3]*2 -", 0.8)
      // "Mm-hm."
      .Play(52, "C#3/2 D3*2.5!", 1)
      .Swell((13, 0.55), (18, 0.64), (21, 0.55), (29, 0.6), (34, 0.72), (36, 0.55), (37, 0.66), (42, 0.76), (49, 0.56), (51.5, 0.5), (52, 0.76));
    tune.Add(new Part("cello", band.Cello(), 3, new Seat(-0.35, 1.5), -24, 0.34) { Role = Role.Melody, Pulse = 0.06, Freedom = 1.5, Breath = 4.5 })
      .Play(21, "A3*3 | G3*3 | C3*2 D3 | E3*2.5 -/2 | A3*2 E3 | G3*2 B3 | A3*2 F3 | E3*2.5 -/2", 0.7)
      .Swell((21, 0.5), (26, 0.66), (28, 0.5));

    tune.Add(new Part("low strings", band.Contrabass(2200), 3, new Seat(-0.1, 1.9), -25.5, 0.22) { Role = Role.Bass, Pulse = 0.19 })
      .Play(1, "D2*2 A1? | D2*2 A1? | D2*2 A1? | D2*2 C2?")
      .Play(5, "D2*3 | F1*3 | C2*3 | G1*3 | D2*3 | F1*3 | C2*3 | D2*2.5 -/2").Play(13, "D2*3 | F1*3 | C2*3 | G1*3 | D2*3 | F1*3 | C2*3 | D2*2.5 -/2")
      .Play(21, "A1*3 | G1*3 | C2*3 | A1*3 | A1*3 | G1*3 | F1*3 | A1*2.5 -/2").Play(29, "D2*3 | D2*3 | C2*3 | G1*3 | Bb1*3 | F1*3 | C2*3 | A1*2.5 -/2", 0.8)
      .Play(37, "D2*3 | F1*3 | C2*3 | G1*3 | D2*3 | F1*3 | C2*3 | D2*3").Play(45, "F1*3 | C2*3 | D2*3 | D2*2.5 -/2 | F1*3 | C2*3 | D2*3 | _*3", 0.9)
      .Swell((1, 0.55), (13, 0.58), (21, 0.62), (28, 0.5), (29, 0.42), (36, 0.5), (37, 0.66), (45, 0.6), (52, 0.45));
    // A lap harp, for the feet that are tired.
    tune.Add(new Part("lap harp", band.Dulcimer(3000), 3, new Seat(1.0, 1.3), -23.5, 0.3) { Pulse = 0.26, Freedom = 1.2, Roll = 2.4, Grace = 0.05 })
      .Pick(1, 2, "1 . 234 . 234? .", "D3 A3 D4 A4 | D3 A3 D4 A4 | D3 A3 D4 A4").Play(4, "- D4/2? F4/2? A4/2? C5/2?")
      .Pick(5, 2, "1 . 234 . 234? .", BEAR_CHORDS).Pick(13, 2, "1 . 234 . 234? 4? | 1 . 234 . 3? 4", BEAR_CHORDS)
      .Pick(21, 2, "1 . 3 4 3 4? | 1 . 2 3 4 3", "A2 E3 A3 C4 | G2 D3 G3 B3 | C3 G3 C4 E4 | A2 E3 A3 C4 | A2 E3 A3 C4 | G2 D3 G3 B3 | F2 C3 A3 C4 | A2 E3 A3 D4")
      .Pick(29, 2, "1 2 3 4 3 4? | 1 3 4 3 2 3?", "D3 A3 D4 F4 | D3 A3 D4 F4 | C3 G3 C4 G4 | G2 D3 G3 D4").Play(33, "[Bb2 F3 A4] C5/2 D5/2 G5 | [F2 C3 F5]*2 D5 | [C3 G3 E5]*2 D5/2? C5/2? | [A2 E3 A4]*1.5 D5/2? E5/2? A4/2?", 1.05)
      .Pick(37, 2, "1 . 234 . 234? 4? | 1 . 234 . 3? 4", BEAR_CHORDS).Pick(45, 2, "1 . 234 . 234? .", "F2 C3 A3 C4 | C3 G3 C4 E4 | D3 A3 D4 F4 | D3 A3 D4 F4 | F2 C3 A3 C4 | C3 G3 C4 E4").Play(51, "[D3 A3 D4 F#4 A4]*3 | _*3", 0.9)
      .Swell((1, 0.45), (5, 0.5), (13, 0.54), (21, 0.6), (29, 0.56), (34, 0.66), (37, 0.62), (45, 0.54), (52, 0.42));

    tune.Add(new Part("drum", band.BigDrum(), 3, new Seat(0.1, 2.3), -28.5, 0.36) { Role = Role.Beat, Pulse = 0.1 })
      .Tap(1, 4, 2, "a...b.", ('a', 36, 0.7), ('b', 40, 0.4)).Tap(5, 8, 2, "a...b.|a.....", ('a', 36, 0.58), ('b', 40, 0.34)).Tap(13, 15, 2, "a...b.|a...bb", ('a', 36, 0.62), ('b', 40, 0.38)).Play(28, "C2 - E2/2? E2/2?")
      .Tap(29, 7, 2, "a.....", ('a', 36, 0.36)).Play(36, "C2? - E2/2 E2/2").Tap(37, 11, 2, "a...b.|a...bb", ('a', 36, 0.66), ('b', 40, 0.42)).Play(48, "C2 -*2").Tap(49, 2, 2, "a...b.", ('a', 36, 0.56), ('b', 40, 0.34)).Play(51, "C2? -*2").Play(52, "-/2 C2*2.5?")
      .Swell((1, 0.68), (5, 0.56), (21, 0.64), (28, 0.55), (37, 0.72), (45, 0.62), (51, 0.5));
    tune.Add(new Part("mugs", band.Hands(), 3, new Seat(-1.2, 1.7), -38, 0.34) { Role = Role.Beat, Pulse = 0 })
      .Tap(1, 4, 2, "..k.k.", ('k', 77, 0.56)).Tap(5, 8, 2, "..k...|..k.k.", ('k', 77, 0.44)).Tap(13, 15, 2, "..k.k.|..k...", ('k', 77, 0.5)).Tap(37, 11, 2, "..k.k.|..k.kk", ('k', 77, 0.56)).Tap(49, 2, 2, "..k...", ('k', 77, 0.5))
      .Swell((1, 0.8), (5, 0.55), (13, 0.55), (21, 0.66), (28, 0.5), (37, 0.68), (45, 0.6), (51, 0.5));
    return tune;
  }
}
