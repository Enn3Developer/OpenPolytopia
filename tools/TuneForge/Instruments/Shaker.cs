namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>A shaker: seeds in a gourd. Every shake throws them around, and each seed that lands makes its own noise.</summary>
public sealed class Shaker : Struck {
  protected override float[] Strike(Note note, Dice dice) {
    var sound = new float[Sound.Samples(0.19)];
    var (shell, husk) = (Filter.Band(3300 + dice.Spread(300), 0.45), Filter.LowPass(5800 + dice.Spread(500), 0.6));
    var hand = 0.034 + dice.Spread(0.006);
    var energy = 0.0;
    for (var i = 0; i < sound.Length; i++) {
      var t = (double)i / Sound.RATE;
      // The hand slows down, the seeds go on for a moment, then pile up against the wall.
      var throwing = t < hand ? Math.Pow(Math.Sin(Math.PI / 2 * t / hand), 2) : Math.Exp(-(t - hand) / 0.026);
      energy *= 0.93;
      if (dice.Next() < 0.10 * throwing) energy += Math.Pow(dice.Next(), 2) * throwing;
      sound[i] = (float)(husk.Next(shell.Next(energy * dice.Spread(1))) * 3 * note.Force);
    }
    Sound.FadeOut(sound, 0.03);
    return sound;
  }
}
