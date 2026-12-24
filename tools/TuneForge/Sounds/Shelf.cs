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
    var xylophone = Recorded(13);

    // On the table -----------------------------------------------------------------------------------------------------------

    yield return new Effect("click", 4, 0.25, -25, (take, i) => take
      .Hit(Stick(Pick(i, 0.1, 0.5, 0.9, 0.3)), 0, -3, Pick(i, 0.80, 0.74, 0.84, 0.70), 0.05, 250, 4500)
      .Hit(Hoop(87, Pick(i, 0.4, 0.95, 0.4, 0.95)), 0.002, 0, Pick(i, 1.2, 1.12, 1.26, 1.16), 0.08, 150, 3200)
      .Hit(Side(Pick(i, 0.1, 0.5, 0.95, 0.5)), 0.041 + (0.004 * i), -14, 1.2, 0.05, 300, 4000)
      .Shake(-4)) { Room = -10 };

    yield return new Effect("knock", 4, 0.50, -23, (take, i) => Fall(take, 0, 0, Pick(i, 87, 75, 87, 75), Pick(i, 0.95, 0.4, 0.4, 0.95), Pick(i, 1, 1.06, 0.94, 1.12))
      .Hit(Hoop(87, 0.4), 0.060 + (0.006 * i), -14, 1.2, 0.08, 150, 3500)
      .Shake(-1));

    yield return new Effect("move", 4, 0.55, -20, (take, i) => {
      var lands = Pick(i, 0.135, 0.142, 0.130, 0.138);
      take.Hit(_swirl, 0, -12, 1.30 + (0.08 * i), 0.13, 700, 4500);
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
      for (var k = 0; k < 3; k++) {
        var at = (k * Pick(i, 0.172, 0.166, 0.178)) + take.Dice.Spread(0.005);
        take.Hit(Hoop(75, Pick((i + k) % 3, 0.95, 0.4, 0.95)), at, 0, Pick(k, 0.90, 0.95, 1.02), 0.18, 80, 4500);
        take.Hit(Handle(Pick(k, 0.9, 0.4, 0.9)), at, -4, 0.95 + (0.10 * k), 0.10, 200, 5500);
      }
      take.Shake(1);
      for (var k = 0; k < 3; k++) take.Add(Foley.Bell(2350 + (260 * k), take.Dice), k * Pick(i, 0.172, 0.166, 0.178), -12 + k, 0.09, 1500, 8000);
    });

    yield return new Effect("train", 2, 1.05, -16.5, (take, i) => {
      // A new piece comes down on the board, and bounces when it's seen doing it.
      Swish(take, 0.11, -17);
      Fall(take, 0.124, 0, 75, 0.95, 0.9);
      Fall(take, 0.247, -9, 87, 0.4, 0.95);
      take.Shake(1);
      // It's a soldier: a drum greets it.
      foreach (var (at, loud) in ((double, double)[])[(0.215, -9), (0.247, -7), (0.279, -5), (0.309, -4), (0.372, 0)])
        take.Hit(new Thing(48, 38, 0.4 + (0.1 * take.Dice.Next())), at + take.Dice.Spread(0.004), loud - 1, 1.10 + (0.03 * i), 0.30, 160, 5500);
      take.Hit(new Thing(56, 50, 0.6), 0.372, -3, 0.95, 0.25, 160, 5000);
    }) { Room = -8, Echo = 0.5 };

    yield return new Effect("error", 2, 0.60, -19, (take, i) => take
      // Everybody knows these two notes: they mean that it's better not to.
      .Hit(Block(59, Pick(i, 0.5, 0.9)), 0, -3, 0.84, 0.12, 120, 2600).Hit(Hoop(63, 0.4), 0, -3, 0.85, 0.12, 80, 2400)
      .Hit(Block(58, Pick(i, 0.5, 0.9)), Pick(i, 0.158, 0.163), -3, 0.76, 0.16, 100, 2400).Hit(Hoop(51, 0.4), Pick(i, 0.158, 0.163), -3, 0.8, 0.16, 80, 2200)
      .Shake(-2)
      .Play(new Muffled(guitar, 0.20), 0, N("G2", 0, 0.09, 0.8), N("E2", Pick(i, 0.158, 0.163), 0.13, 0.8)));

    // The things themselves -------------------------------------------------------------------------------------------------------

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
      double Force(double t, double holds, double fades) => Math.Pow(Math.Min(1, t / 0.045), 1.5) * (t < holds ? 1 - (0.5 * t) : (1 - (0.5 * holds)) * Math.Exp(-(t - holds) / fades));
      // The mouth says "oo", and closes little by little.
      take.Add(Foley.Air(0.9, 1.4, take.Dice, t => Force(t, 0.24, 0.10), t => Pick(i, 590, 540) * Math.Exp(-1.1 * t), 0.45), 0, 0, above: 220)
        .Add(Foley.Air(0.9, 1, take.Dice, t => Force(t, 0.22, 0.08), t => Pick(i, 1350, 1250) * Math.Exp(-0.8 * t), 0.45), 0, -5, above: 400)
        // The lips are close to each other, above all in the beginning.
        .Add(Foley.Air(0.6, 0.7, take.Dice, t => Math.Min(1, t / 0.035) * Math.Exp(-t / 0.15), _ => 3400, 0.4), 0, -10, above: 1800, below: 6500);
    }) { Room = -12 };

    yield return new Effect("ring", 1, 1.45, -14.5, (take, _) => {
      take.Play(new Sampled(font, 124) { IsKit = true }, -3, new Note(0, 0.72, 63.4, 0.7));
      // The hammer goes from one bell to the other. It takes a moment to get going, and never hits twice as hard.
      for (var (i, at) = (0, 0.0); i < 16; i++) {
        take.Add(Foley.Bell(i % 2 == 0 ? 1400 : 1700, take.Dice), at, -3 + take.Dice.Spread(2.5), below: 5500);
        take.Hit(new Thing(56, 53, take.Dice.Next()), at, -9 + take.Dice.Spread(3), 1.15, 0.03, 400, 5000);
        at += (i is < 2 or > 13 ? 0.055 : 0.0445) + take.Dice.Spread(0.004);
      }
      take.Shake(-12);
    }) { Room = -8, Echo = 0.55, IsMusic = true };

    // What happens in the match --------------------------------------------------------------------------------------------------------

    yield return new Effect("select", 3, 0.42, -19, (take, i) => take
      .Hit(Side(0.1), 0, -4, 0.9, 0.05, 250, 3500).Hit(Side(0.5), Pick(i, 0.058, 0.063, 0.054), -3, 1.05, 0.05, 250, 3800)
      .Shake(-7)
      .Play(new Muffled(xylophone, 0.24), 0, N("E5", 0, 0.1, 0.5), N("A5", Pick(i, 0.058, 0.063, 0.054), 0.12, Pick(i, 0.62, 0.58, 0.66)))) { Room = -11, IsMusic = true };

    yield return new Effect("convert", 1, 1.5, -15, (take, _) => {
      // The hand runs up the strings, faster and faster.
      string[] strings = ["A3", "D4", "E4", "G4", "A4", "D5", "E5", "G5", "A5", "D6", "E6"];
      take.Play(harp, 0, [.. strings.Select((name, i) => N(name, (0.50 * Math.Pow(i / 10.0, 0.80)) + take.Dice.Spread(0.007), 0.9, 0.42 + (0.036 * i) + take.Dice.Spread(0.09)))]);
      take.Play(celesta, -12, N("E6", 0.53, 0.7, 0.45), N("A6", 0.66, 0.8, 0.38));
      take.Play(shivers, -11, N("A4", 0.1, 0.7, 0.5), N("E5", 0.1, 0.7, 0.5));
    }) { Room = -7, Echo = 1.2, IsMusic = true };

    yield return new Effect("tech", 2, 1.4, -15, (take, i) => take
      .Play(guitar, 0, N("D4", 0, 0.9, 0.60), N("G4", 0.094 + (0.004 * i), 0.9, 0.56), N("A4", 0.182, 0.9, 0.66), N("D5", 0.276 + (0.005 * i), 1.1, 0.84))
      .Play(kalimba, -6, N("D6", 0.279, 1, 0.62))
      .Play(celesta, -9, N("A6", 0.372, 0.9, 0.42), N("D7", 0.470 + (0.008 * i), 0.8, 0.34))) { Room = -8, Echo = 1.1, IsMusic = true };

    yield return new Effect("level_up", 2, 1.3, -14.5, (take, i) => {
      (string, double, double)[] steps = [("D5", 0, 0.55), ("E5", 0.073, 0.58), ("G5", 0.139, 0.66), ("A5", 0.210, 0.72), ("D6", 0.285, 0.92)];
      foreach (var (name, at, force) in steps) take.Play(xylophone, -3 + (force * 3), N(name, at + take.Dice.Spread(0.004), 0.5, force)).Hit(Side(force), at, -11, 1.1, 0.04, 250, 4000);
      Strum(take, guitar, 0, 0.274, 0.010, 0.9, "D3 A3 D4 A4 D5");
      take.Hit(new Thing(0, 81, 0.5), 0.285, -16 + i, 1, 0.9);
    }) { Room = -9, Echo = 1.0, IsMusic = true };

    yield return new Effect("ruin", 1, 1.6, -15, (take, _) => {
      // A stone is moved, for the first time in a thousand years, and something shines behind it.
      double Drag(double t) => Bump(t, 0.17, 0.13) * (0.7 + (0.3 * Math.Sin(2 * Math.PI * 17 * t)));
      take.Add(Foley.Air(0.5, 1.1, take.Dice, Drag, _ => 190, 1), 0, -3, above: 70).Add(Foley.Paper(0.5, 900, 620, 0.8, take.Dice, Drag), 0, -7, above: 200, below: 2600);
      take.Play(harp, 0, N("E4", 0.26, 1.3, 0.55), N("G4", 0.345, 1.2, 0.5), N("D5", 0.437, 1.2, 0.58), N("E5", 0.535, 1.1, 0.62), N("D3", 0.262, 1.3, 0.5));
      take.Play(celesta, -7, N("A6", 0.66, 0.9, 0.40), N("E6", 0.77, 0.8, 0.36), N("D7", 0.90, 0.7, 0.30));
    }) { Room = -3, Echo = 1.9, IsMusic = true };

    yield return new Effect("your_turn", 3, 1.35, -15, (take, i) => {
      // Two steps up, on wood and then on something that shines: whoever was looking out of the window comes back.
      var second = Pick(i, 0.172, 0.178, 0.167);
      take.Hit(Side(0.5), 0, -9, 0.9, 0.05, 250, 3800).Hit(Side(0.1), second, -11, 1, 0.05, 250, 3800).Shake(-9);
      take.Play(guitar, -2, N("D4", 0, 0.8, 0.62), N("A4", 0.011 + (0.003 * i), 0.8, 0.66), N("A4", second, 1.1, 0.72), N("D5", second + 0.012, 1.1, 0.80));
      take.Play(xylophone, -7, N("A5", 0.003, 0.4, 0.55), N("D6", second + 0.004, 0.6, 0.62));
      take.Play(kalimba, -6, N("D6", second + 0.003, 1.1, 0.70));
      // The bell of a hotel, for somebody who isn't there.
      take.Hit(new Thing(0, 34, 0.6), second, -4, 0.48, 1.3, 400, 5500);
    }) { Room = -9, Echo = 0.9, IsMusic = true };

    yield return new Effect("capture", 1, 1.7, -13, (take, _) => {
      foreach (var (at, loud) in ((double, double)[])[(0, -9), (0.046, -8), (0.092, -4), (0.215, -5), (0.258, -10), (0.301, -7), (0.345, 0)])
        take.Hit(new Thing(48, 38, 0.6), at + take.Dice.Spread(0.003), loud - 1, 1, 0.35, 120);
      take.Hit(Drum(75, 0.6), 0.092, -3, 1, 0.4).Hit(Drum(63, 0.6), 0.215, -2, 1, 0.5).Hit(Drum(39, 0.95), 0.345, 0, 1, 0.9).Hit(new Thing(58, 72, 0.5), 0.345, -5, 1, 1.5, 300);
      Strum(take, guitar, -3, 0.082, 0.006, 0.7, "D3 A3 D4 A4", 0.12);
      Strum(take, guitar, -3, 0.205, 0.006, 0.7, "G2 D3 G3 D4 G4", 0.12);
      Strum(take, guitar, 0, 0.332, 0.008, 1, "D3 A3 D4 A4 D5");
      take.Play(horns, -9, N("D4", 0.345, 0.6, 0.6), N("A4", 0.345, 0.6, 0.6));
    }) { Room = -8, Echo = 1.2, IsMusic = true };

    yield return new Effect("victory", 1, 2.0, -12.5, (take, _) => {
      (string, double, double)[] steps = [("A4", 0, 0.62), ("D5", 0.104, 0.68), ("F#5", 0.207, 0.74), ("A5", 0.308, 0.80), ("D6", 0.424, 0.95)];
      foreach (var (name, at, force) in steps) take.Play(xylophone, -5 + (force * 3), N(name, at, 0.6, force)).Play(kalimba, -6 + (force * 3), N(name, at + 0.004, 0.7, force));
      // The thumb goes across all the strings, twice.
      Strum(take, guitar, -1, 0.410, 0.009, 0.85, "D3 A3 D4 F#4 A4", 0.26);
      Strum(take, guitar, 0, 0.700, 0.012, 1, "D3 A3 D4 F#4 A4 D5");
      take.Play(timpani, -4, N("A2", 0.308, 0.1, 0.45), N("D3", 0.424, 0.25, 0.7), N("A2", 0.590, 0.1, 0.5), N("D3", 0.712, 1.2, 0.9));
      take.Hit(new Thing(48, 38, 0.5), 0.560, -9, 1, 0.3, 120).Hit(new Thing(48, 38, 0.5), 0.640, -8, 1, 0.3, 120).Hit(new Thing(48, 38, 0.7), 0.712, -4, 1, 0.4, 120);
      take.Hit(new Thing(58, 72, 0.5), 0.712, -5, 1, 1.9, 300).Hit(Drum(51, 0.95), 0.712, -3, 1, 0.8);
      take.Play(Recorded(9), -10, N("D6", 0.714, 0.9, 0.6), N("F#6", 0.800, 0.9, 0.5), N("A6", 0.892, 0.9, 0.55));
    }) { Room = -8, Echo = 1.3, IsMusic = true };

    yield return new Effect("defeat", 1, 2.0, -15, (take, _) => {
      // A piece tips over. It's the king.
      Fall(take, 1.02, -6, 75, 0.4, 0.95);
      Fall(take, 1.15, -13, 87, 0.4, 1);
      Fall(take, 1.215, -18, 87, 0.95, 1.05);
      take.Shake(-5);
      take.Play(guitar, 0, N("F#4", 0, 0.32, 0.60), N("D4", 0.235, 0.34, 0.54), N("B2", 0.492, 1.4, 0.62), N("F#3", 0.512, 1.4, 0.48), N("B3", 0.534, 1.4, 0.58));
      take.Play(cello, -11, N("B2", 0.492, 1.0, 0.5));
    }) { Room = -8, Echo = 1.3, IsMusic = true };
  }

  /// <summary>A thumb that goes across the strings, from the lowest up.</summary>
  private static void Strum(Take take, Instrument guitar, double loud, double at, double gap, double force, string strings, double length = 1.4) => take.Play(guitar, loud,
    [.. strings.Split(' ').Select((name, i) => N(name, at + (gap * i) + take.Dice.Spread(gap * 0.2), length, (force * 0.9) + take.Dice.Spread(0.06)))]);

  private static Note N(string name, double start, double length, double force = 0.7) => new(start, length, Notation.Pitch(name), force);

  private static double Pick(int take, params double[] choices) => choices[take % choices.Length];
  private static int Pick(int take, params int[] choices) => choices[take % choices.Length];

  /// <summary>Something that grows and fades around a moment, from 0 to 1.</summary>
  private static double Bump(double t, double middle, double width) => Math.Exp(-Math.Pow((t - middle) / width, 2));

  /// <summary>A piece of wood that falls on a board: an edge touches it first, and all of its foot right after.</summary>
  private static Take Fall(Take take, double at, double loud, int size, double force, double speed) => take
    .Hit(Side(force), at, loud - 7, speed * 0.85, 0.06, 250, 4600)
    .Hit(Hoop(size, force), at + 0.003, loud, speed, 0.20, 80, 3900);

  /// <summary>A piece that leaves its place in a hurry.</summary>
  private static Take Swish(Take take, double seconds, double loud) => take
    .Hit(Side(0.1), 0, loud, 0.95, 0.04, 300, 4000)
    .Add(Foley.Air(seconds + 0.02, 1, take.Dice, t => (0.35 + (0.65 * Math.Min(1, t / seconds))) * Math.Min(1, t / 0.006) * (t > seconds ? 0.3 : 1), t => 500 + (1300 * t / seconds)), 0, loud);

  /// <summary>A blow that is meant: wood that cracks, and a drum under it for the arm behind it.</summary>
  private static Take Blow(Take take, double at, int i) => take
    .Hit(Hoop(Pick(i, 51, 39, 63, 51), Pick(i, 0.95, 0.95, 0.95, 0.4)), at, 0, Pick(i, 1, 1.08, 0.88, 1.12), 0.26, 70, 6000)
    .Hit(Stick(Pick(i, 0.9, 0.5, 0.1, 0.5)), at, -3, Pick(i, 0.62, 0.68, 0.58, 0.66), 0.10, 250, 6000)
    .Hit(_shortTaiko, at, -3, Pick(i, 1.05, 0.98, 1.12, 1.02), 0.30, 50, 2500);
}
