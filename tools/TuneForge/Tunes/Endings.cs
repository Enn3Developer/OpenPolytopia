namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>What is played once, when somebody has won and everybody else has not.</summary>
public static class Endings {
  /// <summary>The main theme out loud, with everybody around the table.</summary>
  public static Tune Victory(Band band) {
    var tune = new Tune("Last Piece Standing", 116, 4, 3) { Seed = 61, Loops = false, Tail = 3.2, Fermata = 0.8, Echo = 1.9, Level = -18, Sway = 0 }
      .Harmonize("D Gmaj7 | Em7 A7sus4 | D").Breathe(0.10, 3);
    tune.Add(new Part("kalimba", band.Kalimba(0.35, Menu.Tines("D4 F#4 A4 B4 C#5 D5 E5 F#5 A5 D6")), 4, new Seat(0.6, 1.0), -22, 0.22) { Role = Role.Melody })
      .Play(1, "F#4/2! A4/2 B4/2 E5! D5/2 B4 | E5/2 F#5/2 E5/2 D5! B4/2 C#5 | [D5 F#5]*4!").Swell((1, 0.72), (3, 0.85));
    tune.Add(new Part("celesta", band.Celesta(), 4, new Seat(0.9, 1.4), -27, 0.3) { Role = Role.Melody })
      .Play(2, "-*2 -/2 B5/2 C#6 | D6*4").Swell((2, 0.6), (3, 0.7));
    tune.Add(new Part("flute", band.Flute(), 4, new Seat(0.2, 1.8), -24, 0.34) { Role = Role.Melody })
      .Play(1, "-*2 B4 D5 | G5 F#5/2 E5*1.5 E5 | F#5*2 A5*2").Swell((1, 0.6), (2.5, 0.8), (3, 0.72), (4, 0.6));
    tune.Add(new Part("marimba", band.Marimba(), 4, new Seat(-0.35, 1.4), -24.5, 0.22))
      .Play(1, "[D3 A3] - [G3 D4] - | [G3 B3] - [A3 D4] [G3 C#4] | [D3 A3 F#4]*4!")
      .Swell((1, 0.66), (3, 0.85));
    tune.Add(new Part("guitar", band.Guitar(0.4), 4, new Seat(-0.8, 1.2), -24, 0.18) { Roll = 3 })
      .Play(1, "[D3 A3 D4 F#4 A4]*1.5 [D4 F#4 A4]/2 [G2 D3 B3 D4 F#4]*1.5 [B3 D4 F#4]/2 | [E2 B2 G3 D4 E4]*1.5 [G3 D4 E4]/2 [A2 E3 G3 D4 E4]*1.5 [G3 C#4 E4]/2 | [D2 A2 D3 A3 D4 F#4]*4!")
      .Swell((1, 0.7), (3, 0.85));
    tune.Add(new Part("harp", band.Harp(), 4, new Seat(1.3, 1.6), -25.5, 0.3))
      .Play(2, "-*3 A3/8 B3/8 C#4/8 D4/8 E4/8 F#4/8 G4/8 A4/8 | [D3 A3 F#4 D5]/4 A5/4 D6*3.5").Swell((2, 0.6), (3, 0.8));
    tune.Add(new Part("strings", band.Strings(5000), 4, new Seat(1.6, 2.4), -27.5, 0.36) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[F#3 A3 D4]*2 [G3 B3 D4]*2 | [G3 B3 E4]*2 [A3 D4 E4] [A3 C#4 E4] | [A3 D4 F#4]*3.5 -/2").Swell((1, 0.55), (3, 0.85), (4, 0.5));
    tune.Add(new Part("horns", band.Horns(), 4, new Seat(-0.9, 2.6), -28, 0.42))
      .Play(2, "-*2 [A3 E4]*2 | [A3 D4 F#4]*3.5 -/2", 0.8).Swell((2, 0.5), (3, 0.8), (4, 0.5));
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(-0.1, 1.7), -23.5, 0.08) { Role = Role.Bass })
      .Play(1, "D2*2 G1*1.5 F#1/2 | E2*2 A1*1.5 A1/2 | D2*4!").Swell((1, 0.7), (3, 0.85));
    tune.Add(new Part("hands", band.Hands(), 4, new Seat(0.7, 1.6), -29, 0.26) { Role = Role.Beat })
      .Tap(1, 2, 2, "a.ba.bab|a.babbab", ('a', 64, 0.7), ('b', 63, 0.5)).Swell((1, 0.7), (3, 0.9));
    tune.Add(new Part("timpani", band.Timpani(), 4, new Seat(0.3, 2.6), -26, 0.4) { Role = Role.Beat })
      .Play(1, "D3/2 -*3.5").Play(2, "-*3 A2/4? A2/4? A2/4 A2/4 | D3*4!").Swell((1, 0.6), (3, 0.85));
    tune.Add(new Part("shaker", band.Shaker(), 4, new Seat(1.2, 1.6), -36, 0.2) { Role = Role.Beat }).Tap(1, 2, 2, "xsxsxsxs", ('x', 82, 0.75), ('s', 82, 0.5));
    return tune;
  }

  /// <summary>The same theme from the other side of the table: slow, in minor, with a hand on the shoulder at the end.</summary>
  public static Tune Defeat(Band band) {
    var tune = new Tune("Back in the Box", 76, 4, 3) { Seed = 67, Loops = false, Tail = 3.2, Fermata = 1, Echo = 2.1, Level = -20, Sway = 0 }
      .Harmonize("Bm A | Gmaj7 F#m7 | Dadd9").Breathe(0.14, 3);
    tune.Add(new Part("guitar", band.Guitar(0.6), 4, new Seat(-0.6, 1.1), -24, 0.2) { Roll = 3 })
      .Pick(1, 2, "1 3 4 5", "B2 F#3 B3 D4 F#4 | A2 E3 A3 C#4 E4 | G2 D3 B3 D4 F#4 | F#2 E3 A3 C#4 E4")
      .Play(3, "[D2 A2 D3 A3 E4 F#4]*4").Swell((1, 0.6), (2.5, 0.62), (3, 0.5));
    tune.Add(new Part("cello", band.Cello(), 4, new Seat(0.35, 1.5), -21.5, 0.34) { Role = Role.Melody })
      .Play(1, "D3 F#3/2 G3/2 C#4*2 | B3*1.5 G3/2 F#3 E3 | F#3*3.5 -/2").Swell((1, 0.6), (1.75, 0.74), (3, 0.48));
    tune.Add(new Part("flute", band.Flute(), 4, new Seat(0.6, 2.0), -26.5, 0.46) { Role = Role.Melody })
      .Play(2, "-*2 A4 C#5 | D5*1.5 E5/2 A4*1.5 -/2").Swell((2, 0.5), (3, 0.6), (4, 0.4));
    tune.Add(new Part("strings", band.Strings(), 4, new Seat(1.5, 2.5), -29.5, 0.4) { Players = 2, Pulse = 0, Holds = true })
      .Play(1, "[F#3 B3 D4]*2 [E3 A3 E4]*2 | [D3 B3 D4]*2 [E3 A3 C#4]*2 | [A3 D4 F#4]*3.5 -/2").Swell((1, 0.5), (2.5, 0.7), (3, 0.55));
    tune.Add(new Part("bass", band.Bass(), 4, new Seat(-0.1, 1.7), -26, 0.08) { Role = Role.Bass }).Play(1, "B1*2 A1*2 | G1*2 F#1*2 | D2*4").Swell((1, 0.55), (3, 0.5));
    tune.Add(new Part("harp", band.Harp(), 4, new Seat(1.2, 1.6), -27, 0.34)).Play(3, "-/2 D4/4? A4/4? D5/4? E5/4? F#5/2? A5*2?", 0.85);
    return tune;
  }
}
