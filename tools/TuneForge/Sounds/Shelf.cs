namespace TuneForge.Sounds;

using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;

/// <summary>
/// All the effects of the game. What touches the table is wood on wood; paper, water and china are the things themselves; what
/// happens in the match is told by the musicians of the tunes, who only use the notes that all the tunes have in common: D, E,
/// G and A. Whatever is playing, nobody is ever out of tune.
/// </summary>
public static class Shelf {
  // Drumsticks and mallets on wood, from the lightest to the heaviest. The hoops of the bass drums have a size: 39 is the
  // largest, then 51, 63, 75 and 87; so do the drums themselves, two numbers below.
  private static Thing Stick(double force) => new(56, 55, force);
  private static Thing Side(double force) => new(56, 59, force);
  private static Thing Handle(double force) => new(56, 60, force);
  private static Thing Hoop(int size, double force) => new(59, size, force);
  private static Thing Drum(int size, double force) => new(59, size - 2, force);
  private static Thing Block(int size, double force) => new(115, size, force, 1);
  private static readonly Thing _swirl = new(40, 40), _shortTaiko = new(0, 86), _longTaiko = new(0, 87), _sea = new(122, 60, 0.7, 0);

  public static IEnumerable<Effect> All(SoundFont font) {
    var band = new Band(font);
    var (kalimba, guitar, marimba, harp, celesta) = (band.Kalimba(0.35).Instrument, band.Guitar(0.45).Instrument, band.Marimba().Instrument, band.Harp().Instrument, band.Celesta().Instrument);
    var (timpani, cello, horns, shivers) = (band.Timpani().Instrument, band.Cello().Instrument, band.Horns().Instrument, band.Shivers().Instrument);
    Sampled Recorded(int program) => new(font, program);

    // On the table -----------------------------------------------------------------------------------------------------------

    yield return new Effect("click", 4, 0.24, -25, (take, i) => take
      .Hit(Stick(Pick(i, 0.1, 0.5, 0.9, 0.3)), 0, -2, Pick(i, 0.80, 0.74, 0.84, 0.70), 0.06, 250, 5000)
      .Hit(Hoop(87, Pick(i, 0.4, 0.95, 0.4, 0.95)), 0, 0, Pick(i, 1.2, 1.12, 1.26, 1.16), 0.08, 150, 3200)
      .Hit(Side(Pick(i, 0.1, 0.5, 0.95, 0.5)), 0.041 + (0.004 * i), -13, 1.25, 0.05, 300, 4500)) { Table = -7 };

    yield return new Effect("knock", 4, 0.45, -23, (take, i) => Fall(take, 0, 0, Pick(i, 87, 75, 87, 75), Pick(i, 0.4, 0.4, 0.95, 0.95), Pick(i, 0.94, 1.06, 1, 1.12))
      .Hit(Hoop(87, 0.4), 0.058 + (0.006 * i), -15, 1.2, 0.07, 150, 3500)) { Table = -3 };

    yield return new Effect("move", 4, 0.50, -19.5, (take, i) => {
      var lands = Pick(i, 0.135, 0.142, 0.130, 0.138);
      take.Hit(_swirl, 0, -11, 1.30 + (0.08 * i), 0.13, 700, 5000);
      Fall(take, lands, 0, Pick(i, 75, 63, 75, 63), Pick(i, 0.4, 0.4, 0.95, 0.95), Pick(i, 0.94, 1.10, 1, 1.16));
      Fall(take, lands + 0.064 + (0.004 * i), -11, 87, 0.4, 1.1);
    }) { Table = -3 };

    yield return new Effect("attack", 4, 0.65, -16.5, (take, i) => {
      Swish(take, 0.085, -16);
      Blow(take, 0.085, i);
      take.Hit(Stick(Pick(i, 0.5, 0.1, 0.9, 0.5)), 0.085 + Pick(i, 0.072, 0.066, 0.080, 0.070), -9, Pick(i, 0.85, 0.8, 0.75, 0.9), 0.09, 300, 5500);
      Fall(take, 0.085 + Pick(i, 0.16, 0.15, 0.17, 0.155), -13, 87, 0.4, 1);
    }) { Table = -2 };

    yield return new Effect("kill", 3, 1.05, -14.5, (take, i) => {
      Swish(take, 0.085, -17);
      Blow(take, 0.085, i + 1);
      take.Hit(_longTaiko, 0.085, -2, 0.92, 0.6, 45, 1800);
      // It tips over, and rolls until it lies still.
      var at = Pick(i, 0.36, 0.37, 0.355);
      Fall(take, at, -3, 63, 0.95, 1);
      take.Add(Foley.Air(0.36, 0.8, take.Dice, t => Bump(t, 0.10, 0.13), _ => 210, 0.6), at, -15);
      foreach (var (gap, loud) in ((double, double)[])[(0.092, -8), (0.071, -11), (0.056, -13), (0.043, -15), (0.035, -18), (0.029, -21)]) {
        at += gap * (1 + take.Dice.Spread(0.18));
        Fall(take, at, loud + take.Dice.Spread(1.5), Pick(take.Dice.Next() < 0.5 ? 0 : 1, 75, 87), take.Dice.Next(), 1.1 + take.Dice.Spread(0.2));
      }
    }) { Table = -2 };

    yield return new Effect("build", 3, 0.75, -16.5, (take, i) => {
      // Three blows of a mallet, and the peg gets shorter every time.
      for (var k = 0; k < 3; k++) {
        var at = (k * Pick(i, 0.142, 0.138, 0.147)) + take.Dice.Spread(0.004);
        take.Hit(Hoop(Pick(k, 63, 75, 75), Pick(k, 0.4, 0.95, 0.4)), at, -2 + k, Pick(k, 1.05, 1, 1.12), 0.20, 80, 4200);
        take.Hit(Pick(k, 0, 1, 2) switch { 0 => Handle(0.4), 1 => Side(0.95), _ => Handle(0.9) }, at, -4 + k, 0.95 + (0.12 * k), 0.12, 200, 5500);
        take.Hit(Block(59 + k, 0.5), at, -8, 0.95 + (0.02 * i), 0.15, 200, 4000);
      }
    }) { Table = -1 };

    yield return new Effect("train", 1, 0.95, -15, (take, _) => {
      // Somebody drums the fingers of two hands, and a new piece comes down on the board. It bounces when it's seen doing it.
      take.Hit(new Thing(56, 48, 0.9), 0, -5, 1.45, 0.45, 120, 8000);
      Fall(take, 0.124, 0, 63, 0.95, 1);
      take.Hit(Drum(63, 0.6), 0.124, -4, 1.2, 0.3, 60);
      Fall(take, 0.247, -7, 75, 0.4, 1.05);
      Fall(take, 0.309, -12, 87, 0.4, 1.1);
    }) { Table = -3 };

    yield return new Effect("error", 2, 0.50, -18.5, (take, i) => take
      .Hit(Block(59, Pick(i, 0.5, 0.9)), 0, 0, 0.84, 0.14, 120, 2600).Hit(Hoop(63, 0.4), 0, -3, 0.8, 0.12, 80, 2400)
      .Hit(Block(58, Pick(i, 0.5, 0.9)), Pick(i, 0.112, 0.118), 0, 0.76, 0.18, 100, 2400).Hit(Hoop(51, 0.4), Pick(i, 0.112, 0.118), -3, 0.8, 0.16, 80, 2200)) { Table = -4 };

    // The things themselves -------------------------------------------------------------------------------------------------------

    yield return new Effect("splash", 3, 0.75, -16.5, (take, i) => take
      .Hit(_sea, 0, 0, Pick(i, 1.5, 1.35, 1.65), 0.55, 350, 0, Pick(i, 0.7, 0.9, 1.1))
      .Add(Foley.Air(0.07, 0.5, take.Dice, t => Math.Min(1, t / 0.001) * Math.Exp(-t / 0.013), _ => 1700), 0, -1)
      .Add(Foley.Water(0.70, Pick(i, 1.15, 1.3, 1.0), Pick(i, 130, 150, 110), take.Dice), 0, -2, above: 200)) { Room = -14 };

    yield return new Effect("clink", 3, 0.60, -19.5, (take, i) => {
      var cup = Pick(i, 2090, 2180, 2010);
      take.Add(Foley.China(cup, 1, take.Dice), 0, 0).Add(Foley.China(cup * 1.27, 1.3, take.Dice), 0.002, -6);
      take.Add(Foley.China(cup, 1.2, take.Dice), Pick(i, 0.046, 0.058, 0.041), -9).Add(Foley.China(cup * 1.27, 1.4, take.Dice), Pick(i, 0.081, 0.097, 0.070), -14);
      take.Hit(Hoop(87, 0.4), 0, -15, 1.2, 0.04, 150, 1500);
    }) { Table = -16 };

    yield return new Effect("rustle", 3, 0.50, -20, (take, i) => {
      double Force(double t) => Bump(t, 0.07, 0.05) + (0.9 * Bump(t, Pick(i, 0.21, 0.19, 0.23), 0.08));
      take.Add(Foley.Paper(0.44, Pick(i, 2600, 3000, 2200), 3000, 0.75, take.Dice, Force), 0, 0, above: 500)
        .Add(Foley.Air(0.44, 0.5, take.Dice, Force, _ => 3600), 0, -5, above: 900);
    });

    yield return new Effect("page", 4, 1.0, -18.5, (take, i) => {
      var (lands, wave) = (Pick(i, 0.56, 0.53, 0.58, 0.55), take.Dice.Next() * 6);
      double Sweep(double t) => Bump(t, 0.31, 0.15) * (0.68 + (0.32 * Math.Sin((2 * Math.PI * Pick(i, 23, 27, 21, 25) * t) + wave)));
      double Settle(double t) => Math.Min(1, t / 0.010) * Math.Exp(-t / 0.042);
      // A finger lifts it, it goes through the air with a wave in it, and it lands with all of its width.
      take.Add(Foley.Paper(0.26, 2600, 3800, 0.55, take.Dice, t => Bump(t, 0.06, 0.05)), 0, -7, above: 900);
      take.Add(Foley.Paper(lands, 4200, 2500, 0.5, take.Dice, Sweep), 0, -2, above: 400);
      take.Add(Foley.Air(lands, 0.7, take.Dice, Sweep, t => 700 + (1700 * Bump(t, 0.35, 0.16)), 0.3), 0, -1, above: 250);
      take.Add(Foley.Air(0.16, 0.8, take.Dice, t => Math.Min(1, t / 0.008) * Math.Exp(-t / 0.030), _ => 280), lands - 0.01, -5);
      take.Add(Foley.Paper(0.24, 5200, 2300, 0.5, take.Dice, Settle), lands - 0.01, -3, above: 300);
    });

    yield return new Effect("breath", 2, 0.85, -20.5, (take, i) => {
      double Force(double t) => Math.Pow(Math.Min(1, t / 0.06), 2) * (t < 0.24 ? 1 : Math.Exp(-(t - 0.24) / 0.095));
      take.Add(Foley.Air(0.8, 0.9, take.Dice, Force, t => Pick(i, 800, 730) - (260 * t), 0.35), 0, 0, above: 150)
        .Add(Foley.Air(0.8, 0.8, take.Dice, Force, t => 2300 - (800 * t), 0.3), 0, -7)
        .Add(Foley.Air(0.8, 0.5, take.Dice, Force, _ => 6000, 0.3), 0, -15);
    }) { Room = -16 };

    yield return new Effect("ring", 1, 1.45, -14.5, (take, _) => {
      take.Play(new Sampled(font, 124) { IsKit = true }, -4, new Note(0, 0.74, 63, 0.7));
      // The hammer goes from one bell to the other, and never hits twice as hard.
      for (var i = 0; i < 17; i++) {
        var at = (i * 0.0445) + take.Dice.Spread(0.0025);
        take.Add(Foley.Bell(i % 2 == 0 ? 1865 : 2210, take.Dice), at, -7 + take.Dice.Spread(1.5));
        take.Hit(Stick(take.Dice.Next()), at, -15 + take.Dice.Spread(2), 1.3, 0.03, 900, 7000);
      }
    }) { Room = -14, Echo = 0.6, IsMusic = true };

    // What happens in the match --------------------------------------------------------------------------------------------------------

    yield return new Effect("select", 3, 0.36, -18.5, (take, i) => take
      .Play(new Muffled(marimba, 0.26), 0, N("E5", 0, 0.1, 0.5), N("A5", Pick(i, 0.050, 0.054, 0.047), 0.12, Pick(i, 0.62, 0.58, 0.66)))
      .Hit(Side(0.1), 0, -8, 0.9, 0.04, 250, 3500).Hit(Side(0.5), Pick(i, 0.050, 0.054, 0.047), -7, 1.05, 0.04, 250, 3800)) { Table = -9, IsMusic = true };

    yield return new Effect("convert", 1, 1.5, -14.5, (take, _) => {
      // The hand runs up the strings, faster and faster.
      string[] strings = ["A3", "D4", "E4", "G4", "A4", "D5", "E5", "G5", "A5", "D6", "E6"];
      take.Play(harp, 0, [.. strings.Select((name, i) => N(name, 0.46 * Math.Pow(i / 10.0, 0.82) + take.Dice.Spread(0.004), 0.9, 0.45 + (0.035 * i) + take.Dice.Spread(0.05)))]);
      take.Play(celesta, -9, N("A5", 0.36, 0.5, 0.4), N("E6", 0.475, 0.7, 0.5), N("A6", 0.60, 0.8, 0.45));
      take.Play(shivers, -9, N("A4", 0.1, 0.75, 0.5), N("E5", 0.1, 0.75, 0.5));
    }) { Room = -8, Echo = 1.2, IsMusic = true };

    yield return new Effect("tech", 1, 1.35, -14.5, (take, _) => take
      .Play(kalimba, 0, N("D5", 0, 0.8, 0.62), N("G5", 0.092, 0.8, 0.60), N("A5", 0.178, 0.8, 0.68), N("D6", 0.272, 1, 0.82))
      .Play(harp, -5, N("D4", 0.004, 0.9, 0.5), N("A4", 0.180, 0.9, 0.5), N("D5", 0.268, 1, 0.6))
      .Play(celesta, -8, N("D6", 0.278, 0.9, 0.5), N("A6", 0.375, 0.9, 0.42))) { Room = -9, Echo = 1.1, IsMusic = true };

    yield return new Effect("level_up", 1, 1.25, -14, (take, _) => {
      (string, double, double)[] steps = [("D5", 0, 0.55), ("E5", 0.071, 0.58), ("G5", 0.137, 0.66), ("A5", 0.206, 0.72), ("D6", 0.280, 0.92)];
      foreach (var (name, at, force) in steps) {
        take.Play(marimba, -2 + (force * 3), N(name, at, 0.5, force)).Play(kalimba, -5 + (force * 3), N(name, at + 0.004, 0.6, force));
        take.Hit(Side(force), at, -11, 1.1, 0.04, 250, 4000);
      }
      take.Play(Recorded(45), -3, N("D3", 0.280, 0.3, 0.8), N("A3", 0.283, 0.3, 0.8), N("D4", 0.286, 0.3, 0.8));
      take.Play(Recorded(9), -10, N("D7", 0.282, 0.8, 0.5)).Hit(new Thing(0, 81, 0.5), 0.282, -13, 1, 0.9);
    }) { Room = -10, Echo = 1.0, IsMusic = true };

    yield return new Effect("ruin", 1, 1.6, -14.5, (take, _) => take
      .Play(Recorded(14), -4, N("D4", 0, 1.4, 0.45))
      .Play(harp, 0, N("D3", 0, 1.4, 0.55), N("A3", 0.075, 1.3, 0.5), N("E4", 0.158, 1.2, 0.55), N("G4", 0.235, 1.2, 0.55), N("D5", 0.325, 1.2, 0.62))
      .Play(celesta, -6, N("E6", 0.44, 0.9, 0.42), N("A6", 0.56, 0.9, 0.40), N("D7", 0.70, 0.9, 0.34))
      .Play(shivers, -10, N("D4", 0.05, 1.0, 0.45), N("A4", 0.05, 1.0, 0.45))
      .Hit(new Thing(0, 84, 0.5), 0.10, -13, 1.3, 2)) { Room = -7, Echo = 1.5, IsMusic = true };

    yield return new Effect("your_turn", 1, 1.25, -14.5, (take, _) => take
      .Play(kalimba, 0, N("D5", 0, 0.7, 0.70), N("A4", 0.006, 0.7, 0.45), N("A5", 0.145, 0.9, 0.80), N("E5", 0.152, 0.9, 0.45))
      .Play(marimba, -4, N("D5", 0.003, 0.4, 0.6), N("A5", 0.147, 0.5, 0.7))
      // The bell of a hotel, for somebody who isn't there.
      .Hit(new Thing(0, 34, 0.6), 0.145, -9, 0.56, 1.1)) { Room = -10, Echo = 0.9, IsMusic = true };

    yield return new Effect("capture", 1, 1.6, -12.5, (take, _) => {
      take.Hit(new Thing(56, 50, 0.4), 0, -8, 1, 0.3, 120).Hit(new Thing(56, 50, 0.4), 0.048, -9, 1.02, 0.3, 120).Hit(new Thing(56, 50, 0.9), 0.092, -5, 1, 0.35, 120);
      take.Hit(Drum(75, 0.6), 0.092, -3, 1, 0.4).Hit(Drum(63, 0.6), 0.215, -2, 1, 0.5).Hit(new Thing(56, 50, 0.4), 0.215, -7, 1, 0.3, 120);
      take.Hit(new Thing(56, 50, 0.4), 0.290, -9, 0.98, 0.3, 120).Hit(Drum(39, 0.95), 0.345, 0, 1, 0.9).Hit(new Thing(56, 50, 0.9), 0.345, -3, 1, 0.4, 120);
      take.Hit(new Thing(58, 72, 0.5), 0.345, -6, 1, 1.5, 300);
      take.Play(horns, -1, N("D4", 0.092, 0.11, 0.6), N("A3", 0.092, 0.11, 0.5), N("G4", 0.215, 0.11, 0.65), N("D4", 0.215, 0.11, 0.5), N("A4", 0.345, 0.70, 0.78), N("D4", 0.345, 0.70, 0.7), N("D3", 0.345, 0.70, 0.7));
    }) { Room = -9, Echo = 1.2, IsMusic = true };

    yield return new Effect("victory", 1, 2.0, -12, (take, _) => {
      take.Play(kalimba, -2, N("A4", 0, 0.5, 0.65), N("D5", 0.105, 0.5, 0.7), N("F#5", 0.207, 0.5, 0.75), N("A5", 0.310, 0.5, 0.82), N("D6", 0.430, 1.3, 0.95), N("A5", 0.436, 1.3, 0.8));
      take.Play(marimba, -3, N("A4", 0.003, 0.4, 0.65), N("D5", 0.108, 0.4, 0.7), N("F#5", 0.210, 0.4, 0.75), N("A5", 0.312, 0.4, 0.8), N("D6", 0.432, 0.8, 0.95), N("F#5", 0.436, 0.8, 0.8));
      // The thumb goes across all the strings.
      take.Play(guitar, 0, [.. ((string[])["D3", "A3", "D4", "F#4", "A4", "D5"]).Select((name, i) => N(name, 0.418 + (0.011 * i), 1.4, 0.85))]);
      take.Play(horns, -4, N("F#4", 0.43, 1.0, 0.75), N("A4", 0.43, 1.0, 0.75), N("D4", 0.43, 1.0, 0.7), N("A3", 0.43, 1.0, 0.65));
      take.Play(timpani, -4, N("A2", 0.207, 0.1, 0.4), N("A2", 0.310, 0.1, 0.55), N("D3", 0.430, 1.3, 0.85));
      take.Play(Recorded(9), -9, N("D6", 0.432, 0.9, 0.6), N("F#6", 0.520, 0.9, 0.5), N("A6", 0.615, 1, 0.55));
      take.Hit(new Thing(56, 50, 0.4), 0.310, -11, 1, 0.3, 120).Hit(new Thing(56, 50, 0.4), 0.370, -10, 1, 0.3, 120).Hit(Drum(51, 0.95), 0.430, -3, 1, 0.8);
      take.Hit(new Thing(58, 72, 0.5), 0.430, -8, 1, 1.9, 300);
    }) { Room = -8, Echo = 1.4, IsMusic = true };

    yield return new Effect("defeat", 1, 2.0, -14.5, (take, _) => take
      .Play(guitar, 0, N("F#4", 0, 0.5, 0.62), N("D4", 0.225, 0.5, 0.58), N("B2", 0.470, 1.4, 0.62), N("F#3", 0.486, 1.4, 0.5), N("B3", 0.505, 1.4, 0.60))
      .Play(cello, -4, N("F#3", 0, 0.22, 0.45), N("D3", 0.225, 0.24, 0.45), N("B2", 0.470, 1.15, 0.5))
      .Play(timpani, -9, N("B2", 0.470, 1.2, 0.3))) { Room = -8, Echo = 1.4, IsMusic = true };
  }

  private static Note N(string name, double start, double length, double force = 0.7) => new(start, length, Notation.Pitch(name), force);

  private static double Pick(int take, params double[] choices) => choices[take % choices.Length];
  private static int Pick(int take, params int[] choices) => choices[take % choices.Length];

  /// <summary>Something that grows and fades around a moment, from 0 to 1.</summary>
  private static double Bump(double t, double middle, double width) => Math.Exp(-Math.Pow((t - middle) / width, 2));

  /// <summary>A piece of wood that falls on a board: a hollow voice, and the edge that hits first.</summary>
  private static Take Fall(Take take, double at, double loud, int size, double force, double speed) => take
    .Hit(Hoop(size, force), at, loud, speed, 0.20, 80, 4200)
    .Hit(Side(force), at, loud - 7, speed * 0.85, 0.06, 250, 5500);

  /// <summary>An arm that gets ready.</summary>
  private static Take Swish(Take take, double seconds, double loud) => take.Add(
    Foley.Air(seconds + 0.02, 1, take.Dice, t => (0.35 + (0.65 * Math.Min(1, t / seconds))) * Math.Min(1, t / 0.006) * (t > seconds ? 0.3 : 1), t => 500 + (1300 * t / seconds)), 0, loud);

  /// <summary>A blow that is meant: wood that cracks, and a drum under it for the arm behind it.</summary>
  private static Take Blow(Take take, double at, int i) => take
    .Hit(Hoop(Pick(i, 51, 39, 63, 51), Pick(i, 0.95, 0.95, 0.95, 0.4)), at, 0, Pick(i, 1, 1.08, 0.88, 1.12), 0.26, 70, 6000)
    .Hit(Stick(Pick(i, 0.9, 0.5, 0.1, 0.5)), at, -3, Pick(i, 0.62, 0.68, 0.58, 0.66), 0.10, 250, 6000)
    .Hit(_shortTaiko, at, -2, Pick(i, 1.05, 0.98, 1.12, 1.02), 0.32, 50, 2500);
}
