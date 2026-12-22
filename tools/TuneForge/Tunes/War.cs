namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// Trouble at the border: a drum like a heartbeat, a bass that doesn't let go, and the main theme in minor, where its leap
/// turns into the most restless interval there is. It worries, it never shouts: people have to think over it.
/// </summary>
public static class War {
  private const string DM = "D3 A3 D4 F4 A4", BB = "Bb2 F3 Bb3 D4 F4", GM = "G2 D3 Bb3 D4 G4", A7 = "A2 E3 G3 C#4 E4", A7SUS = "A2 E3 G3 D4 E4";
  private const string C = "C3 G3 C4 E4 G4", F = "F2 C3 A3 C4 F4", BBMAJ7 = "Bb2 F3 A3 D4 F4", BB_D = "D3 Bb3 D4 F4 Bb4";

  public static Tune Write(Band band) {
    var tune = new Tune("Splinters", 96, 4, 28) { Seed = 53, Echo = 1.7, Lilt = 0.01, Sway = 0.012 }
      .Harmonize("""
        Dm | Dm | Bb/D | A7sus4 |
        Dm A/C# | Bb | Gm | A7sus4 A7 | Dm A/C# | Bbmaj7 | Gm | A7 |
        Bb | C | Dm | F | Gm | Bbmaj7 | A7sus4 | A7 |
        Dm A/C# | Bb | Gm | A7sus4 A7 | Dm | Bb/D |
        Dm | A7sus4
        """)
      .Breathe(0.04, 13, 21).Breathe(0.04, 1);

    tune.Add(new Part("taiko", band.Taiko(), 4, new Seat(0.05, 1.9), -27, 0.3) { Role = Role.Beat, Pulse = 0.08 })
      .Tap(1, 4, 2, "a..b....", ('a', 50, 0.6), ('b', 50, 0.4)).Tap(5, 8, 2, "a..b....|a..b..b.", ('a', 50, 0.62), ('b', 50, 0.42))
      .Tap(13, 2, 2, "a.......", ('a', 50, 0.7)).Tap(15, 5, 2, "a..b..b.|a..b.bb.", ('a', 50, 0.7), ('b', 50, 0.46)).Tap(20, 1, 2, "a...b.bb", ('a', 50, 0.72), ('b', 50, 0.5))
      .Tap(21, 6, 2, "a..b....|a..b..b.", ('a', 50, 0.6), ('b', 50, 0.4)).Tap(27, 2, 2, "a..b....", ('a', 50, 0.55), ('b', 50, 0.36))
      .Swell((1, 0.6), (5, 0.66), (13, 0.78), (19, 0.88), (21, 0.7), (26, 0.62), (29, 0.6));
    tune.Add(new Part("hands", band.Hands(), 4, new Seat(0.8, 1.9), -31.5, 0.4) { Role = Role.Beat, Pulse = 0.1 })
      .Tap(3, 2, 4, "..c...c...c.b...", ('b', 63, 0.4), ('c', 62, 0.32))
      .Tap(5, 8, 4, "a.c.c.b.a.c.b.c.|a.c.c.b.a.cbb.c.", ('a', 64, 0.55), ('b', 63, 0.4), ('c', 62, 0.3))
      .Tap(15, 5, 4, "a.c.c.bca.c.b.c.|a.c.c.b.a.cbbcc.", ('a', 64, 0.6), ('b', 63, 0.45), ('c', 62, 0.34)).Tap(20, 1, 4, "a...b...b.b.bcbc", ('a', 64, 0.6), ('b', 63, 0.48), ('c', 62, 0.4))
      .Tap(21, 6, 4, "a.c.c.b.a.c.b.c.|a.c.c.b.a.cbb.c.", ('a', 64, 0.55), ('b', 63, 0.4), ('c', 62, 0.3)).Tap(27, 2, 4, "..c...c...c.b...", ('b', 63, 0.4), ('c', 62, 0.32))
      .Swell((3, 0.5), (5, 0.6), (13, 0.68), (15, 0.55), (19, 0.88), (21, 0.68), (26, 0.52), (29, 0.45));

    // The pulse underneath: bass and marimba in step, short notes with holes between them.
    const string d = "D2*0.75 -/4 D2/2 D2*0.75 -/4 F2/2 D2/2 C2/2", dRest = "D2*0.75 -/4 D2/2 D2*0.75 -/4 A1/2 C2/2 -/2";
    const string dA = "D2*0.75 -/4 D2/2 D2/2 C#2*0.75 -/4 C#2/2 E2/2", bb = "Bb1*0.75 -/4 Bb1/2 Bb1*0.75 -/4 F2/2 D2/2 Bb1/2";
    const string g = "G1*0.75 -/4 G1/2 G1*0.75 -/4 D2/2 Bb1/2 G1/2", a = "A1*0.75 -/4 A1/2 A1*0.75 -/4 E2/2 C#2/2 A1/2", aSus = "A1*0.75 -/4 A1/2 A1*0.75 -/4 E2/2 D2/2 -/2";
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(-0.1, 1.7), -23.5, 0.08) { Role = Role.Bass, Pulse = 0.16 })
      .Play(1, $"{d} | {dRest} | {d} | {aSus}")
      .Play(5, $"{dA} | {bb} | {g} | {a} | {dA} | {bb} | {g} | {a}")
      .Play(13, $"{bb} | C2*0.75 -/4 C2/2 C2*0.75 -/4 G2/2 E2/2 C2/2 | {d} | F2*0.75 -/4 F2/2 F2*0.75 -/4 C2/2 A1/2 F1/2")
      .Play(17, $"{g} | {bb} | {aSus} | A1*2 -*2")
      .Play(21, $"{dA} | {bb} | {g} | {a} | {d} | {d} | {dRest} | {aSus}")
      .Swell((1, 0.62), (5, 0.62), (13, 0.7), (19, 0.8), (21, 0.66), (27, 0.6), (29, 0.62));

    const string wheel = "1 . 3 2 . 3 4? 2 | 1 . 2 3 . 2 4? 3";
    tune.Add(new Part("marimba", band.Marimba(), 4, new Seat(-0.7, 1.4), -26.5, 0.24) { Pulse = 0.12 })
      .Pick(1, 2, wheel, "D3 A3 D4 F4 | D3 A3 D4 E4 | D3 Bb3 D4 F4 | A2 G3 D4 E4")
      .Pick(5, 2, "1 . 3 2", "D3 A3 D4 F4 | C#3 A3 C#4 E4").Pick(6, 2, wheel, "Bb2 F3 Bb3 D4 | G2 D3 Bb3 D4").Pick(8, 2, "1 . 3 2", "A2 G3 D4 E4 | A2 G3 C#4 E4")
      .Pick(9, 2, "1 . 3 2", "D3 A3 D4 F4 | C#3 A3 C#4 E4").Pick(10, 2, wheel, "Bb2 F3 A3 D4 | G2 D3 Bb3 D4 | A2 G3 C#4 E4")
      .Pick(13, 2, wheel, "Bb2 F3 Bb3 D4 | C3 G3 C4 E4 | D3 A3 D4 F4 | F3 A3 C4 F4 | G2 D3 Bb3 D4 | Bb2 F3 A3 D4 | A2 G3 D4 E4").Play(20, "[A2 G3 C#4]*2 -*2")
      .Pick(21, 2, "1 . 3 2", "D3 A3 D4 F4 | C#3 A3 C#4 E4").Pick(22, 2, wheel, "Bb2 F3 Bb3 D4 | G2 D3 Bb3 D4").Pick(24, 2, "1 . 3 2", "A2 G3 D4 E4 | A2 G3 C#4 E4")
      .Pick(25, 2, wheel, "D3 A3 D4 F4 | D3 Bb3 D4 F4 | D3 A3 D4 E4 | A2 G3 D4 E4")
      .Swell((1, 0.6), (5, 0.56), (13, 0.66), (19, 0.76), (21, 0.6), (27, 0.56), (29, 0.6));

    tune.Add(new Part("cello", band.Cello(), 4, new Seat(-0.3, 1.5), -22.5, 0.3) { Role = Role.Melody })
      .Play(5, "F3 A3/2 Bb3/2 E4*2 | D4*1.5 C4/2 Bb3*1.5 -/2 | G3 Bb3/2 D4/2 F4*1.5 D4/2 | E4*2 C#4*1.5 -/2")
      .Play(9, "D3*2 E3*2 | F3*3.5 -/2 | G3*2 Bb3*2 | A3*3.5 -/2", 0.75)
      .Play(21, "F3 A3/2 Bb3/2 E4*2 | D4*1.5 C4/2 Bb3*1.5 -/2 | G3 Bb3/2 D4/2 F4*1.5 D4/2 | E4*2 C#4*2 | D4*3.5 -/2", 0.95)
      .Swell((5, 0.62), (8, 0.7), (9, 0.55), (12, 0.6), (21, 0.68), (23, 0.74), (26, 0.5));

    tune.Add(new Part("flute", band.Flute(), 4, new Seat(0.45, 1.9), -24, 0.46) { Role = Role.Melody })
      .Play(9, "F4 A4/2 Bb4/2 E5*2 | F5*1.5 D5/2 A4*1.5 -/2 | Bb4 D5/2 F5/2 G5*1.5 F5/2 | E5*2 C#5*1.5 -/2")
      .Play(17, "-*2 Bb4 D5 | F5*2 E5/2 D5*1.5 | E5*3.5 -/2", 0.75).Play(24, "-*2 -/2 E5/2 C#5 | D5*2 A4*1.5 -/2 | F5*2 D5*1.5 -/2 | A4*3.5 -/2", 0.72)
      .Swell((9, 0.62), (11, 0.74), (13, 0.55), (17, 0.6), (19, 0.74), (24, 0.55), (28, 0.42));

    tune.Add(new Part("horns", band.Horns(), 4, new Seat(0.6, 2.8), -26, 0.42) { Role = Role.Melody })
      .Play(13, "D4*1.5 C4/2 Bb3*1.5 -/2 | E4*1.5 D4/2 C4*1.5 -/2 | F4*1.5 E4/2 D4*2 | C4*2 A3*1.5 -/2")
      .Play(17, "Bb3*1.5 C4/2 D4*2 | F4*1.5 E4/2 D4*2 | D4*4 | C#4*3 -").Play(27, "[A2 D3]*3.5 -/2 | [A2 E3]*3 -", 0.6)
      .Swell((13, 0.55), (15, 0.68), (17, 0.66), (19, 0.8), (21, 0.6), (27, 0.45), (29, 0.4));

    tune.Add(new Part("strings", band.Strings(), 4, new Seat(1.6, 2.6), -30.5, 0.42) { Players = 2, Pulse = 0, Holds = true })
      .Play(5, "[F3 A3]*2 [E3 A3]*2 | [F3 Bb3]*4 | [G3 Bb3]*4 | [G3 D4]*2 [G3 C#4]*2", 0.7)
      .Play(9, "[F3 A3]*2 [E3 A3]*2 | [F3 A3 D4]*4 | [G3 Bb3 D4]*4 | [G3 C#4 E4]*4", 0.85)
      .Play(13, "[F3 Bb3 D4]*4 | [G3 C4 E4]*4 | [A3 D4 F4]*4 | [A3 C4 F4]*4 | [Bb3 D4 G4]*4 | [A3 D4 F4]*4 | [G3 D4 E4]*4 | [G3 C#4 E4]*3 -")
      .Play(21, "[F3 A3]*2 [E3 A3]*2 | [F3 Bb3]*4 | [G3 Bb3]*4 | [G3 D4]*2 [G3 C#4]*2", 0.8)
      .Swell((5, 0.45), (12, 0.6), (13, 0.62), (19, 0.86), (21, 0.6), (25, 0.45));
    // Bows that shiver, almost nothing, at the edges of the piece.
    tune.Add(new Part("shivers", band.Shivers(), 4, new Seat(-1.6, 2.6), -34, 0.42) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[D3 A3]*4 | [D3 A3]*4 | [D3 Bb3]*4 | [E3 A3]*4").Play(25, "[D3 A3]*4 | [D3 Bb3]*4 | [D3 A3]*4 | [E3 A3]*4")
      .Swell((1, 0.6), (4, 0.7), (25, 0.5), (29, 0.6));

    const string worry = "1 3 4 5 4 3 2 3? | 1 2 4 5 3 5 4 2?";
    tune.Add(new Part("guitar", band.Guitar(0.45), 4, new Seat(-1.1, 1.4), -28, 0.2) { Pulse = 0.12 })
      .Pick(13, 2, worry, $"{BB} | {C} | {DM} | {F} | {GM} | {BBMAJ7} | {A7SUS}").Pick(20, 2, "1 2 3 4 5 . . .", A7)
      .Pick(25, 2, worry, $"{DM} | {BB_D}")
      .Swell((13, 0.6), (19, 0.78), (25, 0.5), (27, 0.42));

    tune.Add(new Part("timpani", band.Timpani(), 4, new Seat(0.3, 2.9), -31, 0.42) { Role = Role.Beat })
      .Play(4, "-*2 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8", 0.5).Play(5, "D2 -*3")
      .Play(12, "-*2 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8", 0.55).Play(13, "Bb2 -*3")
      .Play(19, "A2 -*3").Play(20, "- A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8 A2/8", 0.55).Play(21, "D2 -*3")
      .Swell((4, 0.45), (5, 0.75), (12, 0.5), (13, 0.8), (20, 0.5), (21, 0.85));
    return tune;
  }
}
