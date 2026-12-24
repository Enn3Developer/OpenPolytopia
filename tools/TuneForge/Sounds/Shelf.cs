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
  private static readonly Thing _brush = new(40, 40), _shortTaiko = new(0, 86), _longTaiko = new(0, 87);

  // The rest of the corner with the drums.
  private static Thing Snare(double force) => new(48, 38, force);
  private static readonly Thing _cymbals = new(58, 72, 0.5), _tambourine = new(0, 54), _highConga = new(0, 63), _lowConga = new(0, 64), _deskBell = new(0, 34);
  // The tip of a finger that slides along a string, and somebody who breathes.
  private static readonly Thing _finger = new(120, 60, 0.6, 0), _breath = new(121, 80, 0.7, 0);

  public static IEnumerable<Effect> All(SoundFont font) => [.. OnTheTable(new Band(font)), .. Around(font), .. InTheMatch(font, new Band(font))];

  /// <summary>What touches the table: wood on wood.</summary>
  private static IEnumerable<Effect> OnTheTable(Band band) {
    var (guitar, marimba) = (band.Guitar(0.45).Instrument, band.Marimba().Instrument);

    yield return new Effect("click", 4, 0.25, -25, (take, i) => take
      .Hit(Stick(Pick(i, 0.1, 0.5, 0.9, 0.3)), 0, -3, Pick(i, 0.80, 0.74, 0.84, 0.70), 0.05, 250, 4500)
      .Hit(Hoop(87, Pick(i, 0.4, 0.95, 0.4, 0.95)), 0.002, 0, Pick(i, 1.2, 1.12, 1.26, 1.16), 0.08, 150, 3200)
      .Hit(Side(Pick(i, 0.1, 0.5, 0.95, 0.5)), 0.041 + (0.004 * i), -14, 1.2, 0.05, 300, 4000)
      .Shake(-4)) { Room = -10 };

    yield return new Effect("knock", 4, 0.50, -23, (take, i) => Fall(take, 0, 0, Pick(i, 87, 75, 87, 75), Pick(i, 0.95, 0.4, 0.4, 0.95), Pick(i, 1, 1.06, 0.94, 1.12))
      .Hit(Hoop(87, 0.4), 0.060 + (0.006 * i), -14, 1.2, 0.08, 150, 3500)
      .Shake(-1));

    yield return new Effect("select", 3, 0.40, -19.5, (take, i) => {
      // A finger on a piece, and the piece that comes up.
      var up = Pick(i, 0.060, 0.065, 0.056);
      take.Hit(Hoop(87, Pick(i, 0.4, 0.95, 0.4)), 0, -3, 1.10, 0.07, 150, 3000).Hit(Side(0.1), 0, -8, 0.9, 0.04, 250, 3500);
      take.Hit(Hoop(87, Pick(i, 0.95, 0.4, 0.95)), up, 0, 1.42, 0.06, 200, 3600).Hit(Side(0.5), up, -7, 1.1, 0.04, 250, 4000);
      take.Shake(-5).Play(new Muffled(marimba, 0.20), -3, N("E4", 0, 0.1, 0.5), N("A4", up, 0.12, Pick(i, 0.62, 0.58, 0.66)));
    }) { Room = -10 };

    yield return new Effect("move", 4, 0.55, -20, (take, i) => {
      var lands = Pick(i, 0.135, 0.142, 0.130, 0.138);
      take.Hit(_brush, 0, -12, 1.30 + (0.08 * i), 0.13, 700, 4500);
      Fall(take, lands, 0, Pick(i, 75, 87, 75, 87), Pick(i, 0.4, 0.95, 0.95, 0.4), Pick(i, 0.94, 0.90, 1, 0.86));
      Fall(take, lands + 0.066 + (0.004 * i), -11, 87, 0.4, 1.1);
      take.Shake(-1);
    });

    yield return new Effect("attack", 4, 0.70, -17, (take, i) => {
      Swish(take, 0.085, -16);
      Blow(take, 0.085, i);
      take.Hit(Stick(Pick(i, 0.5, 0.1, 0.9, 0.5)), 0.085 + Pick(i, 0.072, 0.066, 0.080, 0.070), -9, Pick(i, 0.80, 0.76, 0.72, 0.84), 0.08, 250, 5000);
      Fall(take, 0.085 + Pick(i, 0.16, 0.15, 0.17, 0.155), -12, 87, 0.4, 1);
      take.Shake(0);
    });

    yield return new Effect("kill", 3, 1.15, -15.5, (take, i) => {
      Swish(take, 0.085, -16);
      Blow(take, 0.085, i + 1);
      take.Hit(_longTaiko, 0.085, -3, 0.92, 0.6, 45, 1800);
      // It tips over, and rolls until it lies still.
      var at = Pick(i, 0.36, 0.37, 0.355);
      Fall(take, at, -2, 75, 0.95, 0.92);
      foreach (var (gap, loud) in ((double, double)[])[(0.104, -6), (0.078, -10), (0.061, -12), (0.047, -14), (0.037, -17), (0.030, -20)]) {
        at += gap * (1 + take.Dice.Spread(0.2));
        Fall(take, at, loud + take.Dice.Spread(1.5), take.Dice.Next() < 0.5 ? 75 : 87, take.Dice.Next(), 1.05 + take.Dice.Spread(0.2));
      }
      take.Shake(0);
    });

    yield return new Effect("build", 3, 0.85, -17, (take, i) => {
      // Three blows of a hammer, and the nail gets shorter every time.
      double[] blows = [.. Enumerable.Range(0, 3).Select(k => (k * Pick(i, 0.172, 0.166, 0.178)) + (k == 0 ? 0 : take.Dice.Spread(0.006)))];
      foreach (var (at, k) in blows.Select((at, k) => (at, k))) {
        take.Hit(Hoop(75, Pick(i + k, 0.95, 0.4, 0.95)), at, 0, Pick(k, 0.90, 0.95, 1.02), 0.18, 80, 4500);
        take.Hit(Handle(Pick(k, 0.9, 0.4, 0.9)), at, -4, 0.95 + (0.10 * k), 0.10, 200, 5500);
      }
      take.Shake(1);
      foreach (var (at, k) in blows.Select((at, k) => (at, k))) take.Add(Foley.Bell(2350 + (260 * k), take.Dice), at, -12 + k, 0.09, 1500, 8000);
    });

    yield return new Effect("train", 2, 1.15, -16, (take, i) => {
      // A new piece comes down on the board, and bounces when it's seen doing it.
      Swish(take, 0.11, -17);
      Fall(take, 0.124, 0, 75, 0.95, 0.9);
      Fall(take, 0.247, -10, 87, 0.4, 0.95);
      take.Shake(0);
      // It's a soldier: a drum greets it, and everybody is happy to have one more.
      foreach (var (at, loud) in ((double, double)[])[(0.250, -9), (0.281, -7), (0.311, -5), (0.385, 0)])
        take.Hit(Snare(0.4 + (0.1 * take.Dice.Next())), at + take.Dice.Spread(0.004), loud - 2, 1.10 + (0.03 * i), 0.30, 160, 5500);
      take.Play(guitar, -1, N("D3", 0.250, 0.10, 0.62), N("A3", 0.262, 0.10, 0.6), N("A3", 0.380, 0.7, 0.80), N("D4", 0.391, 0.7, 0.80), N("A4", 0.404, 0.7, 0.88));
    }) { Room = -9, Echo = 0.6, HoldsNotes = true };

    yield return new Effect("error", 2, 0.60, -19, (take, i) => take
      // Everybody knows these two notes: they mean that it's better not to.
      .Hit(Block(59, Pick(i, 0.5, 0.9)), 0, -3, 0.84, 0.12, 120, 2600).Hit(Hoop(63, 0.4), 0, -3, 0.85, 0.12, 80, 2400)
      .Hit(Block(58, Pick(i, 0.5, 0.9)), Pick(i, 0.158, 0.163), -3, 0.76, 0.16, 100, 2400).Hit(Hoop(51, 0.4), Pick(i, 0.158, 0.163), -3, 0.8, 0.16, 80, 2200)
      .Shake(-2)
      .Play(new Muffled(guitar, 0.20), 0, N("G2", 0, 0.09, 0.8), N("E2", Pick(i, 0.158, 0.163), 0.13, 0.8)));

  }

  /// <summary>What isn't made of wood: water, china, paper, breath and an alarm clock.</summary>
  private static IEnumerable<Effect> Around(SoundFont font) {
    yield return new Effect("splash", 3, 1.0, -17, (take, i) => take
      .Add(Foley.Air(0.75, 0.5, take.Dice, t => Math.Min(1, t / 0.006) * Math.Exp(-t / 0.095), t => 2200 - (1750 * Math.Min(1, t / 0.4)), 0.7), 0, 0, above: 220)
      .Add(Foley.Air(0.5, 0.5, take.Dice, t => Math.Min(1, t / 0.02) * Math.Exp(-t / 0.075), _ => 10_000), 0, -13, above: 5000)
      .Add(Foley.Air(0.12, 1.2, take.Dice, t => Math.Min(1, t / 0.002) * Math.Exp(-t / 0.022), t => 420 - (1500 * t)), 0, -3)
      .Add(Foley.Water(0.95, Pick(i, 1.6, 1.8, 1.45), Pick(i, 260, 300, 230), take.Dice), 0, -1, above: 180)) { Room = -12 };

    yield return new Effect("clink", 3, 0.55, -19.5, (take, i) => {
      // They touch once, and then twice more, because nobody has such a steady hand.
      var cup = Pick(i, 1930, 2010, 1860);
      take.Add(Foley.China(cup, 1.3, take.Dice), 0, 0).Add(Foley.China(cup * 1.27, 1.6, take.Dice), 0.002, -6);
      take.Add(Foley.China(cup, 1.5, take.Dice), Pick(i, 0.046, 0.058, 0.041), -9).Add(Foley.China(cup * 1.27, 1.8, take.Dice), Pick(i, 0.081, 0.097, 0.070), -14);
      take.Hit(Side(0.5), 0, -14, 1.2, 0.03, 400, 7000).Hit(Hoop(87, 0.4), 0, -14, 1.2, 0.05, 150, 1500).Shake(-13);
    }) { Room = -11 };

    yield return new Effect("rustle", 3, 0.75, -20, (take, i) => {
      // A hand takes it, pushes it, and lets go; what is left settles by itself.
      var push = Pick(i, 0.14, 0.12, 0.155);
      double Force(double t) => (0.5 * Bump(t, 0.045, 0.03)) + Bump(t, push, 0.05) + (0.65 * Bump(t, push + 0.11, 0.04)) + (0.35 * Bump(t, push + 0.23, 0.05)) + (0.12 * Bump(t, 0.52, 0.06));
      take.Add(Foley.Paper(0.68, Pick(i, 950, 1100, 850), 3200, 1, take.Dice, Force), 0, 0, above: 500, below: 7500);
      take.Add(Foley.Paper(0.68, 5000, 1800, 0.3, take.Dice, Force), 0, -4, above: 350, below: 6000);
      take.Add(Foley.Air(0.68, 0.8, take.Dice, Force, _ => 300, 0.4), 0, -9, above: 130);
      take.Hit(Hoop(87, 0.4), 0.035, -15, 0.9, 0.06, 100, 1200);
    }) { Room = -10 };

    yield return new Effect("page", 4, 1.15, -19, (take, i) => {
      var (lands, wave) = (Pick(i, 0.59, 0.57, 0.61, 0.58), take.Dice.Next() * 6);
      double Sweep(double t) => (Bump(t, 0.33, 0.17) * (0.72 + (0.28 * Math.Sin((2 * Math.PI * Pick(i, 19, 22, 17, 21) * t) + wave)))) + (0.16 * Bump(t, 0.05, 0.05));
      double Settle(double t) => Math.Min(1, t / 0.022) * Math.Exp(-t / 0.055);
      // A finger lifts it, it goes through the air with a wave in it, and it lands with all of its width.
      take.Add(Foley.Paper(0.30, 2400, 2900, 0.5, take.Dice, t => Bump(t, 0.07, 0.055)), 0, -10, above: 700, below: 6500);
      take.Add(Foley.Paper(lands, 4200, 2100, 0.5, take.Dice, Sweep), 0, -1, above: 300, below: 7500);
      take.Add(Foley.Air(lands, 0.7, take.Dice, Sweep, t => 550 + (1300 * Bump(t, 0.38, 0.17)), 0.3), 0, -1, above: 160);
      take.Add(Foley.Air(0.22, 0.9, take.Dice, t => Math.Min(1, t / 0.014) * Math.Exp(-t / 0.036), _ => 230), lands - 0.014, -7);
      take.Add(Foley.Paper(0.30, 4600, 1900, 0.45, take.Dice, Settle), lands - 0.02, -6, above: 250, below: 6000);
      take.Add(Foley.Air(0.40, 0.5, take.Dice, t => Bump(t, 0.12, 0.11), _ => 2600), lands, -20);
    }) { Room = -12 };

    yield return new Effect("breath", 2, 0.95, -20.5, (take, i) => {
      double Puff(double t, double holds, double fades) => Math.Pow(Math.Min(1, t / 0.047), 1.5) * (t < holds ? 1 - (0.5 * t) : (1 - (0.5 * holds)) * Math.Exp(-(t - holds) / fades));
      // Somebody's real breath, and the lips that say "oo" around it. They are close to each other above all in the beginning.
      take.Hit(_breath, 0, 0, Pick(i, 0.62, 0.59), above: 200, below: 5000, force: t => Puff(t, 0.20, 0.09));
      take.Add(Foley.Air(0.85, 1.4, take.Dice, t => Puff(t, 0.24, 0.08), t => Pick(i, 520, 500) * Math.Exp(-1.2 * t), 0.4), 0, -4, above: 180);
      take.Add(Foley.Air(0.85, 1, take.Dice, t => Puff(t, 0.22, 0.07), t => 1250 * Math.Exp(-0.8 * t), 0.4), 0, -10, above: 400);
      take.Add(Foley.Air(0.6, 0.5, take.Dice, t => Math.Min(1, t / 0.03) * Math.Exp(-t / 0.12), _ => 5500, 0.3), 0, -17, above: 3000);
    }) { Room = -14 };

    yield return new Effect("ring", 1, 1.45, -14.5, (take, _) => {
      take.Play(new Sampled(font, 124) { IsKit = true }, -3, new Note(0, 0.72, 63.4, 0.7));
      // The hammer goes from one bell to the other. It takes a moment to get going, and never hits twice as hard.
      for (var (i, at) = (0, 0.0); i < 16; i++) {
        take.Add(Foley.Bell(i % 2 == 0 ? 1400 : 1700, take.Dice), at, -3 + take.Dice.Spread(2.5), below: 5500);
        take.Hit(new Thing(56, 53, take.Dice.Next()), at, -9 + take.Dice.Spread(3), 1.15, 0.03, 400, 5000);
        at += (i is < 2 or > 13 ? 0.055 : 0.0445) + take.Dice.Spread(0.004);
      }
      take.Shake(-12);
    }) { Room = -8, Echo = 0.55, HoldsNotes = true };

  }

  /// <summary>What happens in the match, told by whoever is playing in the corner.</summary>
  private static IEnumerable<Effect> InTheMatch(SoundFont font, Band band) {
    // One guitar was built in this program, and the other one was recorded.
    var guitar = new Duet(band.Guitar(0.45).Instrument, new Sampled(font, 24));
    var (marimba, harp, celesta) = (band.Marimba().Instrument, band.Harp().Instrument, band.Celesta().Instrument);
    var (flute, cello, shivers) = (band.Flute().Instrument, band.Cello().Instrument, band.Shivers().Instrument);
    var (xylophone, pizzicato) = (new Sampled(font, 13), new Sampled(font, 45));

    yield return new Effect("convert", 1, 1.25, -15.5, (take, _) => {
      // The hand runs up the strings, faster and faster, and doesn't care about being precise.
      string[] strings = ["A3", "D4", "E4", "G4", "A4", "D5", "E5", "G5", "A5", "D6"];
      take.Play(harp, 0, [.. strings.Select((name, i) =>
        N(name, (0.50 * Math.Pow(i / 9.0, 0.74)) + (i == 0 ? 0 : take.Dice.Spread(0.013)), 0.6, 0.38 + (0.040 * i) + take.Dice.Spread(0.13)))]);
      take.Play(guitar, -7, N("D3", 0.004, 1, 0.5)).Play(celesta, -14, N("A6", 0.60, 0.5, 0.36));
      take.Play(shivers, -15, N("A4", 0.1, 0.5, 0.5), N("E5", 0.1, 0.5, 0.5));
    }) { Room = -9, Echo = 0.7, HoldsNotes = true };

    yield return new Effect("tech", 2, 1.25, -15.5, (take, i) => take
      .Hit(_finger, Pick(i, 0.215, 0.228), -20, 1.1, 0.10, 900, 6000)
      .Play(guitar, 0, N("D4", 0, 0.8, 0.48), N("G4", Pick(i, 0.112, 0.104), 0.8, 0.54), N("A4", Pick(i, 0.196, 0.206), 0.8, 0.60), N("D5", Pick(i, 0.312, 0.301), 1, 0.84))
      .Play(pizzicato, -7, N("D3", Pick(i, 0.302, 0.309), 0.4, 0.7))
      .Play(celesta, -11, N("D6", Pick(i, 0.318, 0.309), 0.7, 0.44), N("A6", Pick(i, 0.438, 0.425), 0.6, 0.34))) { Room = -8, Echo = 0.65, HoldsNotes = true };

    yield return new Effect("level_up", 2, 1.15, -15, (take, i) => {
      // One wooden step after the other, up to the top.
      (string, double, double)[] steps = [("D4", 0, 0.52), ("E4", 0.079, 0.60), ("G4", 0.146, 0.56), ("A4", 0.226, 0.72), ("D5", 0.306, 0.92)];
      foreach (var (name, at, force) in steps) {
        var now = Math.Max(0, at + take.Dice.Spread(0.008));
        take.Play(marimba, -4 + (force * 3), N(name, now, 0.5, force)).Play(xylophone, -11 + (force * 3), N(name, now + 0.002, 0.4, force).Up(12));
        take.Hit(Side(force), now, -9, 0.95, 0.05, 250, 3500);
      }
      Strum(take, guitar, 0, 0.292, 0.013, 0.85, "D3 A3 D4 A4 D5");
    }) { Room = -9, Echo = 0.65, HoldsNotes = true };

    yield return new Effect("ruin", 1, 1.6, -16, (take, _) => {
      // A stone is moved for the first time in a thousand years, and something glitters in the dark behind it.
      double Drag(double t) => Bump(t, 0.17, 0.11);
      take.Hit(Hoop(51, 0.4), 0, -7, 0.62, 0.10, 80, 900);
      take.Add(Foley.Air(0.5, 1, take.Dice, Drag, _ => 200, 0.8), 0, -5, above: 90).Add(Foley.Paper(0.5, 2600, 560, 0.55, take.Dice, Drag), 0, -9, above: 180, below: 2000);
      take.Play(harp, 0, N("E4", 0.25, 1.2, 0.52), N("A4", 0.395, 1.1, 0.42), N("D5", 0.560, 1.0, 0.50), N("G5", 0.755, 0.8, 0.42));
      take.Play(guitar, -4, N("E3", 0.240, 1.2, 0.5), N("A3", 0.262, 1.2, 0.4)).Play(shivers, -13, N("E4", 0.2, 0.9, 0.4), N("A4", 0.2, 0.9, 0.4));
      take.Play(celesta, -11, N("E6", 0.96, 0.5, 0.34));
    }) { Room = -3, Echo = 1.7, HoldsNotes = true };

    yield return new Effect("your_turn", 3, 1.30, -15.5, (take, i) => {
      // Two steps up, and the second one shines a little: whoever was looking out of the window comes back.
      var second = Pick(i, 0.186, 0.194, 0.179);
      take.Hit(Side(0.5), 0, -8, 0.85, 0.05, 250, 3200).Hit(Side(0.1), second, -10, 0.95, 0.05, 250, 3200).Shake(-7);
      take.Play(guitar, 0, N("D4", 0, 0.8, Pick(i, 0.60, 0.65, 0.57)), N("A4", Pick(i, 0.016, 0.021, 0.013), 0.8, 0.64),
        N("A4", second, 1.1, 0.70), N("D5", second + Pick(i, 0.015, 0.011, 0.019), 1.1, 0.82));
      take.Play(marimba, -5, N("A4", 0.003, 0.4, 0.50), N("D5", second + 0.004, 0.6, 0.66)).Play(celesta, -10, N("D6", second + 0.006, 0.9, 0.52));
      take.Hit(_finger, second - 0.085, -21, 1.1, 0.09, 900, 6000);
      // The bell of a hotel, for somebody who isn't there.
      take.Hit(_deskBell, second, -12, 0.42, 1.2, 400, 4200);
    }) { Room = -8, Echo = 0.7, HoldsNotes = true };

    yield return new Effect("capture", 1, 1.6, -14, (take, _) => {
      // Drums from the smallest to the largest, and all the strings of a guitar when the flag is up.
      foreach (var (at, loud) in ((double, double)[])[(0, -9), (0.051, -8), (0.097, -4), (0.226, -5), (0.271, -10), (0.312, -7), (0.361, -2)])
        take.Hit(Snare(0.6), Math.Max(0, at + take.Dice.Spread(0.006)), loud - 1, 0.94, 0.35, 120, 6000);
      take.Hit(Drum(75, 0.6), 0.099, -5, 1, 0.4, 60).Hit(Drum(63, 0.6), 0.224, -4, 1, 0.5, 60).Hit(Drum(51, 0.95), 0.358, -3, 1, 0.7, 60).Hit(_cymbals, 0.364, -10, 1, 1.3, 400, 7000);
      take.Hit(_finger, 0.285, -20, 1, 0.10, 900, 6000);
      Strum(take, guitar, -5, 0.090, 0.009, 0.62, "D3 A3 D4 A4", 0.11);
      Strum(take, guitar, -5, 0.216, 0.009, 0.64, "G2 D3 G3 D4", 0.11);
      Strum(take, guitar, 0, 0.360, 0.018, 0.95, "D3 A3 D4 A4 D5");
    }) { Room = -8, Echo = 0.7, HoldsNotes = true };

    yield return new Effect("victory", 1, 1.9, -13.5, (take, _) => {
      // Short, short, long: who is sitting at the table joins in with the hands.
      take.Hit(_finger, 0.350, -20, 1.1, 0.10, 900, 6000);
      Strum(take, guitar, -3, 0, 0.010, 0.74, "D3 A3 D4 F#4 A4", 0.15);
      Strum(take, guitar, -3, 0.204, 0.010, 0.78, "A2 E3 A3 C#4 E4 A4", 0.15);
      Strum(take, guitar, 0, 0.432, 0.018, 0.98, "D3 A3 D4 F#4 A4 D5 F#5");
      take.Play(flute, -7, N("F#5", 0.006, 0.15, 0.60), N("A5", 0.212, 0.17, 0.64), N("D6", 0.446, 0.42, 0.70));
      take.Play(marimba, -5, N("A4", 0.004, 0.2, 0.66), N("C#5", 0.207, 0.2, 0.70), N("D5", 0.440, 0.8, 0.90), N("A5", 0.452, 0.8, 0.80));
      take.Play(pizzicato, -6, N("D3", 0.003, 0.2, 0.8), N("A2", 0.210, 0.2, 0.8), N("D3", 0.441, 0.6, 0.9));
      foreach (var (at, loud) in ((double, double)[])[(0.007, -11), (0.211, -10), (0.325, -14), (0.447, -5), (0.668, -12), (0.784, -15)])
        take.Hit(_tambourine, at + take.Dice.Spread(0.006), loud, 0.95, 0.26, 500, 7500);
      take.Hit(_lowConga, 0.002, -6, 1, 0.3, 60).Hit(_highConga, 0.206, -6, 1, 0.3, 60).Hit((_lowConga with { Force = 0.8 }), 0.439, -3, 0.94, 0.5, 60);
    }) { Room = -8, Echo = 0.8, HoldsNotes = true };

    yield return new Effect("defeat", 1, 2.0, -15.5, (take, _) => {
      // A piece tips over. It's the king.
      Fall(take, 1.10, -9, 87, 0.4, 1);
      Fall(take, 1.23, -15, 87, 0.95, 1.05);
      Fall(take, 1.295, -20, 87, 0.4, 1.15);
      take.Shake(-14).Hit(_finger, 0.50, -21, 0.9, 0.12, 700, 5000);
      take.Play(guitar, 0, N("F#4", 0, 0.34, 0.62), N("D4", 0.252, 0.40, 0.54), N("B2", 0.590, 1.4, 0.56), N("F#3", 0.616, 1.4, 0.46), N("B3", 0.646, 1.4, 0.58));
      // Whoever has the cello is sorry about it.
      take.Play(cello, -5, N("F#3", 0.02, 0.24, 0.42), N("D3", 0.265, 0.33, 0.46), N("B2", 0.610, 0.85, 0.52));
    }) { Room = -8, Echo = 0.9, HoldsNotes = true };
  }

  /// <summary>A thumb that goes across the strings, from the lowest up.</summary>
  private static void Strum(Take take, Instrument guitar, double loud, double at, double gap, double force, string strings, double length = 1.4) => take.Play(guitar, loud,
    [.. strings.Split(' ').Select((name, i) => N(name, at + (gap * i) + take.Dice.Spread(gap * 0.2), length, (force * 0.9) + take.Dice.Spread(0.06)))]);

  private static Note N(string name, double start, double length, double force = 0.7) => new(start, length, Notation.Pitch(name), force);
  private static Note Up(this Note note, int semitones) => note with { Pitch = note.Pitch + semitones };

  private static double Pick(int take, params double[] choices) => choices[take % choices.Length];
  private static int Pick(int take, params int[] choices) => choices[take % choices.Length];

  /// <summary>Something that grows and fades around a moment, from 0 to 1.</summary>
  private static double Bump(double t, double middle, double width) => Math.Exp(-Math.Pow((t - middle) / width, 2));

  /// <summary>A piece of wood that falls on a board: an edge touches it first, and all of its foot right after.</summary>
  private static Take Fall(Take take, double at, double loud, int size, double force, double speed) => take
    .Hit(Side(force), at, loud - 7, speed * 0.85, 0.06, 250, 4600)
    .Hit(Hoop(size, force), at + 0.003, loud, speed, 0.20, 80, 3900);

  /// <summary>A piece that leaves its place in a hurry.</summary>
  private static Take Swish(Take take, double seconds, double loud) {
    double Rush(double t) => (0.35 + (0.65 * Math.Min(1, t / seconds))) * Math.Min(1, t / 0.006) * (t > seconds ? 0.3 : 1);
    return take.Hit(Side(0.1), 0, loud, 0.95, 0.04, 300, 4000).Add(Foley.Air(seconds + 0.02, 1, take.Dice, Rush, t => 500 + (1300 * t / seconds)), 0, loud);
  }

  /// <summary>A blow that is meant: wood that cracks, and a drum under it for the arm behind it.</summary>
  private static Take Blow(Take take, double at, int i) => take
    .Hit(Hoop(Pick(i, 51, 39, 63, 51), Pick(i, 0.95, 0.95, 0.95, 0.4)), at, 0, Pick(i, 1, 1.08, 0.88, 1.12), 0.26, 70, 6000)
    .Hit(Stick(Pick(i, 0.9, 0.5, 0.1, 0.5)), at, -3, Pick(i, 0.62, 0.68, 0.58, 0.66), 0.10, 250, 6000)
    .Hit(_shortTaiko, at, -3, Pick(i, 1.05, 0.98, 1.12, 1.02), 0.30, 50, 2500);
}
