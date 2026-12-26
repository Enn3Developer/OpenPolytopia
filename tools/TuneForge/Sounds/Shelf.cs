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

  public static IEnumerable<Effect> All(SoundFont font) => [.. OnTheTable(new Band(font)), .. Around(), .. Company(), .. InTheMatch(font, new Band(font))];

  /// <summary>What touches the table: wood on wood.</summary>
  private static IEnumerable<Effect> OnTheTable(Band band) {
    var guitar = band.Guitar(0.45).Instrument;

    yield return new Effect("click", 4, 0.25, -25, (take, i) => take
      .Hit(Stick(Pick(i, 0.1, 0.5, 0.9, 0.3)), 0, -3, Pick(i, 0.80, 0.74, 0.84, 0.70), 0.05, 250, 4500)
      .Hit(Hoop(87, Pick(i, 0.4, 0.95, 0.4, 0.95)), 0.002, 0, Pick(i, 1.2, 1.12, 1.26, 1.16), 0.08, 150, 3200)
      .Hit(Side(Pick(i, 0.1, 0.5, 0.95, 0.5)), 0.041 + (0.004 * i), -14, 1.2, 0.05, 300, 4000)
      .Shake(-4)) { Room = -10 };

    yield return new Effect("knock", 4, 0.50, -23, (take, i) => Fall(take, 0, 0, Pick(i, 87, 75, 87, 75), Pick(i, 0.95, 0.4, 0.4, 0.95), Pick(i, 1, 1.06, 0.94, 1.12))
      .Hit(Hoop(87, 0.4), 0.060 + (0.006 * i), -14, 1.2, 0.08, 150, 3500)
      .Shake(-1));

    yield return new Effect("select", 3, 0.42, -18, (take, i) => {
      // A finger on a piece, and the piece that comes up.
      var up = Pick(i, 0.062, 0.067, 0.058);
      take.Hit(Stick(Pick(i, 0.1, 0.5, 0.9)), 0, -2, Pick(i, 0.55, 0.53, 0.57), 0.06, 200, 3200).Hit(Hoop(87, 0.4), 0, -3, 1, 0.07, 120, 2600);
      take.Hit(Stick(Pick(i, 0.5, 0.9, 0.1)), up, 0, Pick(i, 0.68, 0.66, 0.70), 0.06, 200, 3600).Hit(Hoop(87, 0.95), up, -2, 1.22, 0.07, 150, 3000);
      take.Shake(-3);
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

    yield return new Effect("kill", 3, 1.15, -14, (take, i) => {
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

    yield return new Effect("build", 3, 0.85, -15.5, (take, i) => {
      // Three blows of a hammer, and the nail gets shorter every time.
      double[] blows = [.. Enumerable.Range(0, 3).Select(k => (k * Pick(i, 0.172, 0.166, 0.178)) + (k == 0 ? 0 : take.Dice.Spread(0.006)))];
      foreach (var (at, k) in blows.Select((at, k) => (at, k))) {
        take.Hit(Hoop(75, Pick(i + k, 0.95, 0.4, 0.95)), at, 0, Pick(k, 0.90, 0.95, 1.02), 0.18, 80, 4500);
        take.Hit(Handle(Pick(k, 0.9, 0.4, 0.9)), at, -4, 0.95 + (0.10 * k), 0.10, 200, 5500);
      }
      take.Shake(1);
      foreach (var (at, k) in blows.Select((at, k) => (at, k))) take.Add(Foley.Bell(2350 + (260 * k), take.Dice), at, -12 + k, 0.09, 1500, 8000);
    });

    yield return new Effect("train", 2, 1.15, -14.5, (take, i) => {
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

    yield return new Effect("error", 2, 0.60, -17.5, (take, i) => take
      // Everybody knows these two notes: they mean that it's better not to.
      .Hit(Block(59, Pick(i, 0.5, 0.9)), 0, -3, 0.84, 0.12, 120, 2600).Hit(Hoop(63, 0.4), 0, -3, 0.85, 0.12, 80, 2400)
      .Hit(Block(58, Pick(i, 0.5, 0.9)), Pick(i, 0.158, 0.163), -3, 0.76, 0.16, 100, 2400).Hit(Hoop(51, 0.4), Pick(i, 0.158, 0.163), -3, 0.8, 0.16, 80, 2200)
      .Shake(-2)
      .Play(new Muffled(guitar, 0.20), 0, N("G2", 0, 0.09, 0.8), N("E2", Pick(i, 0.158, 0.163), 0.13, 0.8)));

  }

  /// <summary>A sheet of paper has nothing to say below this. What there is on the recordings are hands, and a street outside.</summary>
  private const double PAPER = 340;

  /// <summary>What isn't made of wood, in front of a real microphone: paper, cards, water, dishes, metal, and an alarm clock.</summary>
  private static IEnumerable<Effect> Around() {
    yield return new Effect("splash", 4, 1.2, -18.5, (take, i) => {
      // Something flat goes into the water, and a few drops come back later.
      var (name, from, to) = (Pick(i, "splash_1", "splash_2", "splash_3", "splash_4"), Pick(i, 0.010, 0.020, 0.040, 0.005), Pick(i, 0.62, 0.85, 0.60, 0.46));
      take.Roll(name, from, to, fade: 0.14);
    }) { Room = -15 };

    yield return new Effect("clink", 3, 0.6, -20.5, (take, i) =>
      // Glazed china that is put down on wood by somebody in a hurry.
      take.Roll(Pick(i, "china_1", "china_3", "china_2"), Pick(i, 0.284, 0.096, 0.150), Pick(i, 0.66, 0.44, 0.50), fade: 0.16).Shake(-14)) { Room = -15 };

    yield return new Effect("glass", 3, 0.8, -21, (take, i) =>
      // Two of them, and no two glasses have the same voice.
      take.Roll(Pick(i, "glass_1", "glass_2", "glass_1"), Pick(i, 0.086, 0.134, 0.086), 0.80, fade: 0.25, speed: Pick(i, 1, 1, 1.12))
        .Roll(Pick(i, "glass_2", "glass_1", "glass_2"), Pick(i, 0.134, 0.086, 0.134), 0.80, 0.004, -5, Pick(i, 1.06, 0.94, 0.90), 0.25)) { Room = -14 };

    yield return new Effect("tinkle", 3, 0.6, -21.5, (take, i) =>
      // Medals are coins that nobody can spend.
      take.Roll(Pick(i, "coins_2", "coins_1", "coins_2"), Pick(i, 0.030, 0.130, 0.160), Pick(i, 0.16, 0.36, 0.32), fade: 0.08, above: 400)
        .Roll("bell_1", 0.008, 0.45, 0.003, -9, Pick(i, 1.10, 1.22, 1.02), 0.25, 800)) { Room = -14 };

    yield return new Effect("rustle", 3, 0.75, -21.5, (take, i) =>
      take.Roll(Pick(i, "paper_1", "paper_2", "paper_3"), Pick(i, 0.03, 0.02, 0.02), 0.62, fade: 0.10, above: 180)) { Room = -15 };

    yield return new Effect("card", 3, 0.95, -20.5, (take, i) => {
      // It is pulled off the deck, turned over in the air, and put down with the others.
      take.Roll(Pick(i, "card_slide_1", "card_slide_2", "card_slide_3"), Pick(i, 0.165, 0.040, 0.102), Pick(i, 0.40, 0.17, 0.22), 0, -4, fade: 0.06, above: 200);
      take.Roll(Pick(i, "card_place_1", "card_place_2", "card_place_3"), Pick(i, 0.095, 0.03, 0.245), Pick(i, 0.26, 0.24, 0.42), Pick(i, 0.525, 0.45, 0.515), 0, fade: 0.07);
    }) { Room = -15 };

    yield return new Effect("page", 4, 1.05, -21, (take, i) => {
      // The sheet goes through the air, and what is left of it snaps down on the others: 0.47 seconds later, which is when it gets there.
      // Whoever turns it has already got hold of it when the recordings begin, and that isn't heard.
      if (i == 2) take.Roll("page_3", 0.20, 0.53, above: PAPER, rise: 0.03).Roll("page_3", 0.735, 1.06, 0.415, above: PAPER);
      else take.Roll(Pick(i, "page_1", "page_2", "", "page_4"), Pick(i, 0.170, 0.160, 0, 0.240), Pick(i, 0.82, 0.90, 0, 1.0), above: PAPER, rise: 0.03);
    }) { Room = -16 };

    yield return new Effect("book", 3, 0.6, -20, (take, i) =>
      // All of it lands on the table, and its pages a moment later than its cover.
      take.Roll(Pick(i, "book_1", "book_2", "book_3"), Pick(i, 0.020, 0.030, 0.008), 0.34, 0.075, 0, fade: 0.10, above: 90).Roll("page_2", 0.060, 0.30, 0, -13, fade: 0.12, above: 500).Shake(-8)) { Room = -14 };

    yield return new Effect("shut", 1, 0.5, -21, (take, _) => take.Roll("book_shut", 0.055, 0.22, fade: 0.07, above: 90).Shake(-8)) { Room = -14 };

    yield return new Effect("match", 2, 0.8, -23, (take, i) => {
      // It scratches along the box, takes, and flares up for a moment.
      take.Roll("tear", Pick(i, 0.0, 0.10), Pick(i, 0.16, 0.30), 0, 0, Pick(i, 1.15, 0.95), 0.05, 1400);
      take.Roll("air", 0.0, 0.62, Pick(i, 0.10, 0.13), -7, Pick(i, 0.62, 0.56), 0.45, 300, 3800);
    }) { Room = -16 };

    yield return new Effect("breath", 2, 0.7, -22, (take, i) => {
      // Lips that open all at once, and as much air as it takes for one candle.
      double Puff(double t) => Math.Min(1, t / 0.016) * (t < 0.10 ? 1 - (1.5 * t) : 0.85 * Math.Exp(-(t - 0.10) / Pick(i, 0.075, 0.090)));
      take.Hit(_breath, 0, 0, Pick(i, 0.74, 0.66), above: 160, below: 4200, force: Puff);
    }) { Room = -16 };

    yield return new Effect("ring", 1, 1.6, -16.5, (take, _) => {
      // The hammer goes from one bell to the other. It takes a moment to get going, and never hits twice as hard.
      for (var (i, at) = (0, 0.0); i < 17; i++) {
        take.Roll("bell_1", 0.006, 0.50, at, take.Dice.Spread(2) - (i < 2 ? 3 : 0), (i % 2 == 0 ? 0.80 : 0.94) + take.Dice.Spread(0.002), 0.30, 500);
        take.Roll("metal_1", 0.0, 0.12, at, -13 + take.Dice.Spread(3), 1 + take.Dice.Spread(0.05), 0.08, 1500);
        at += (i is < 2 or > 14 ? 0.056 : 0.0465) + take.Dice.Spread(0.003);
      }
      take.Shake(-16);
    }) { Room = -11, HoldsNotes = true };
  }

  /// <summary>Who keeps everybody company without playing: a gramophone, and a cat.</summary>
  private static IEnumerable<Effect> Company() {
    yield return new Effect("purr", 2, 1.7, -23, (take, i) => take
      // In, and then out, which takes longer and is lower.
      .Add(Cat.Purr(Pick(i, 0.64, 0.60), 27, 26, 1.18, 1, 0.4, take.Dice), 0, -3)
      .Add(Cat.Purr(Pick(i, 0.80, 0.85), 25.5, 22, 0.95, 0.7, 0.3, take.Dice), Pick(i, 0.70, 0.66), 0)) { Room = -18, HoldsNotes = true };

    yield return new Effect("needle", 2, 0.8, -23, (take, i) => {
      // It is put down with care, which is always a bit too much, and finds the dust in the groove.
      double Dust(double t) => t < 0.48 ? 1 : Math.Exp(-(t - 0.48) / 0.08);
      take.Roll("book_shut", 0.055, 0.20, 0, 0, Pick(i, 0.85, 0.79), 0.08, 60, 520).Shake(-7);
      take.Add(Foley.Paper(0.74, Pick(i, 19, 16), 3400, 0.6, take.Dice, Dust), Pick(i, 0.060, 0.045), -11, above: 800, below: 8000);
      take.Add(Foley.Paper(0.78, 420, 3000, 0.4, take.Dice, Dust), 0, -23, above: 700, below: 7000);
      take.Add(Foley.Air(0.78, 0.5, take.Dice, Dust, _ => 2600), 0, -17, above: 300, below: 7000);
    }) { Room = -20 };

    yield return new Effect("crank", 1, 0.6, -21, (take, _) => {
      // A piece of wood that falls from a tooth onto the next, and a spring that likes it less every time.
      double Turn(double t) => 0.35 + (0.65 * Math.Pow(Math.Sin(Math.PI * Math.Min(1, t / 0.36) * 2.15), 2));
      take.Add(Foley.Paper(0.36, 900, 620, 0.7, take.Dice, Turn), 0, -19, above: 180, below: 2400);
      foreach (var (at, k) in ((double[])[0, 0.171, 0.322]).Select((at, k) => (at, k))) {
        take.Hit(Stick(Pick(k, 0.5, 0.9, 0.1)), at, -5 + k, 0.80 + (0.05 * k), 0.05, 300, 5000).Hit(Hoop(Pick(k, 87, 75, 87), Pick(k, 0.4, 0.95, 0.95)), at + 0.002, -2 + k, 1.02 + (0.06 * k), 0.10, 120, 3200);
        take.Hit(Side(Pick(k, 0.1, 0.5, 0.9)), at + Pick(k, 0.024, 0.029, 0.021), -12 + k, 1.2, 0.03, 350, 4500);
        take.Roll("metal_1", 0, 0.12, at + 0.001, -23 + k, 1.12 + (0.07 * k), 0.08, 1000, 6000);
      }
      take.Shake(-5);
    }) { Room = -11 };
  }

  /// <summary>What happens in the match, told by whoever is playing in the corner.</summary>
  private static IEnumerable<Effect> InTheMatch(SoundFont font, Band band) {
    // One guitar was built in this program, and the other one was recorded.
    var guitar = new Duet(band.Guitar(0.45).Instrument, new Sampled(font, 24));
    var (marimba, harp, celesta) = (band.Marimba().Instrument, band.Harp().Instrument, band.Celesta().Instrument);
    var (flute, cello, shivers) = (band.Flute().Instrument, band.Cello().Instrument, band.Shivers().Instrument);
    var (xylophone, pizzicato) = (new Sampled(font, 13), new Sampled(font, 45));

    yield return new Effect("convert", 1, 1.25, -14, (take, _) => {
      // The hand runs up the strings, faster and faster, and doesn't care about being precise.
      string[] strings = ["A3", "D4", "E4", "G4", "A4", "D5", "E5", "G5", "A5", "D6"];
      take.Play(harp, 0, [.. strings.Select((name, i) =>
        N(name, (0.50 * Math.Pow(i / 9.0, 0.74)) + (i == 0 ? 0 : take.Dice.Spread(0.013)), 0.6, 0.38 + (0.040 * i) + take.Dice.Spread(0.13)))]);
      take.Play(guitar, -7, N("D3", 0.004, 1, 0.5)).Play(celesta, -14, N("A6", 0.60, 0.5, 0.36));
      take.Play(shivers, -15, N("A4", 0.1, 0.5, 0.5), N("E5", 0.1, 0.5, 0.5));
    }) { Room = -9, Echo = 0.7, HoldsNotes = true };

    yield return new Effect("tech", 2, 1.25, -14, (take, i) => take
      .Hit(_finger, Pick(i, 0.215, 0.228), -20, 1.1, 0.10, 900, 6000)
      .Play(guitar, 0, N("D4", 0, 0.8, 0.48), N("G4", Pick(i, 0.112, 0.104), 0.8, 0.54), N("A4", Pick(i, 0.196, 0.206), 0.8, 0.60), N("D5", Pick(i, 0.312, 0.301), 1, 0.84))
      .Play(pizzicato, -7, N("D3", Pick(i, 0.302, 0.309), 0.4, 0.7))
      .Play(celesta, -11, N("D6", Pick(i, 0.318, 0.309), 0.7, 0.44), N("A6", Pick(i, 0.438, 0.425), 0.6, 0.34))) { Room = -8, Echo = 0.65, HoldsNotes = true };

    yield return new Effect("level_up", 2, 1.15, -13.5, (take, i) => {
      // One wooden step after the other, up to the top.
      (string, double, double)[] steps = [("D4", 0, 0.52), ("E4", 0.079, 0.60), ("G4", 0.146, 0.56), ("A4", 0.226, 0.72), ("D5", 0.306, 0.92)];
      foreach (var (name, at, force) in steps) {
        var now = Math.Max(0, at + take.Dice.Spread(0.008));
        take.Play(marimba, -4 + (force * 3), N(name, now, 0.5, force)).Play(xylophone, -11 + (force * 3), N(name, now + 0.002, 0.4, force).Up(12));
        take.Hit(Side(force), now, -9, 0.95, 0.05, 250, 3500);
      }
      Strum(take, guitar, 0, 0.292, 0.013, 0.85, "D3 A3 D4 A4 D5");
    }) { Room = -9, Echo = 0.65, HoldsNotes = true };

    yield return new Effect("ruin", 1, 1.6, -14.5, (take, _) => {
      // A stone is moved for the first time in a thousand years, and something glitters in the dark behind it.
      double Drag(double t) => Bump(t, 0.17, 0.11);
      take.Hit(Hoop(51, 0.4), 0, -7, 0.62, 0.10, 80, 900);
      take.Add(Foley.Air(0.5, 1, take.Dice, Drag, _ => 200, 0.8), 0, -5, above: 90).Add(Foley.Paper(0.5, 2600, 560, 0.55, take.Dice, Drag), 0, -9, above: 180, below: 2000);
      take.Play(harp, 0, N("E4", 0.25, 1.2, 0.52), N("A4", 0.395, 1.1, 0.42), N("D5", 0.560, 1.0, 0.50), N("G5", 0.755, 0.8, 0.42));
      take.Play(guitar, -4, N("E3", 0.240, 1.2, 0.5), N("A3", 0.262, 1.2, 0.4)).Play(shivers, -13, N("E4", 0.2, 0.9, 0.4), N("A4", 0.2, 0.9, 0.4));
      take.Play(celesta, -11, N("E6", 0.96, 0.5, 0.34));
    }) { Room = -3, Echo = 1.7, HoldsNotes = true };

    yield return new Effect("your_turn", 3, 1.30, -14, (take, i) => {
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

    yield return new Effect("capture", 1, 1.6, -12.5, (take, _) => {
      // Drums from the smallest to the largest, and all the strings of a guitar when the flag is up.
      foreach (var (at, loud) in ((double, double)[])[(0, -9), (0.051, -8), (0.097, -4), (0.226, -5), (0.271, -10), (0.312, -7), (0.361, -2)])
        take.Hit(Snare(0.6), Math.Max(0, at + take.Dice.Spread(0.006)), loud - 1, 0.94, 0.35, 120, 6000);
      take.Hit(Drum(75, 0.6), 0.099, -5, 1, 0.4, 60).Hit(Drum(63, 0.6), 0.224, -4, 1, 0.5, 60).Hit(Drum(51, 0.95), 0.358, -3, 1, 0.7, 60).Hit(_cymbals, 0.364, -10, 1, 1.3, 400, 7000);
      take.Hit(_finger, 0.285, -20, 1, 0.10, 900, 6000);
      Strum(take, guitar, -5, 0.090, 0.009, 0.62, "D3 A3 D4 A4", 0.11);
      Strum(take, guitar, -5, 0.216, 0.009, 0.64, "G2 D3 G3 D4", 0.11);
      Strum(take, guitar, 0, 0.360, 0.018, 0.95, "D3 A3 D4 A4 D5");
    }) { Room = -8, Echo = 0.7, HoldsNotes = true };

    yield return new Effect("victory", 1, 1.9, -12, (take, _) => {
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

    yield return new Effect("defeat", 1, 2.0, -14, (take, _) => {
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
  private static string Pick(int take, params string[] choices) => choices[take % choices.Length];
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
