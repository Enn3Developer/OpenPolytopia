namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>
/// A wet finger that goes round and round on the rim of a glass. It sticks and slips hundreds of times in a second, and the glass
/// has no choice but to sing along: almost a pure note, which takes a while to be there and is a bit stronger wherever the
/// finger presses harder.
/// </summary>
public sealed class RubbedGlass : Struck {
  private const int BLOCK = 32;
  private const double RISE = 0.7, FALL = 0.9;
  /// <summary>How strong its overtones are when the finger is light, and how much more when it isn't.</summary>
  private static readonly (double Level, double More)[] _overtones = [(1, 0), (0.05, 0.10), (0.022, 0.06), (0.008, 0.03), (0.004, 0.015)];

  protected override float[] Strike(Note note, Dice dice) {
    var hertz = Sound.Hertz(note.Pitch) * Math.Pow(2, dice.Bell(1.6) / 1200);
    var sound = new float[Sound.Samples(note.Length + (FALL * 1.6))];
    var (hand, press, height) = (new Smoother(0.9), new Smoother(3), new Smoother(0.7));
    var (turn, speed) = (dice.Next(), 1.35 + dice.Spread(0.25));
    var skin = Filter.Band(Math.Min(hertz * 2.4, 7000), 0.6);
    var phase = 0.0;
    var gain = 0.0;
    for (var i = 0; i < sound.Length; i += BLOCK) {
      var t = (double)i / Sound.RATE;
      turn += speed * (1 + (3 * hand.Next(dice.Spread(1)))) * BLOCK / Sound.RATE;
      var rise = t < RISE ? 0.5 - (0.5 * Math.Cos(Math.PI * t / RISE)) : 1;
      var fall = t > note.Length ? Math.Pow(10, -3 * (t - note.Length) / FALL) : 1;
      // The glass swings in four places, which follow the finger around: they pass by the listener twice in every turn.
      var force = 1 + (0.16 * Math.Sin(2 * Math.PI * turn)) + (0.09 * Math.Sin((4 * Math.PI * turn) + 1)) + (3.5 * press.Next(dice.Spread(1)));
      var step = 2 * Math.PI * hertz * Math.Pow(2, 40 * height.Next(dice.Spread(1)) / 1200) / Sound.RATE;
      var target = rise * fall * force;
      for (var k = 0; k < BLOCK && i + k < sound.Length; k++) {
        phase += step;
        var level = gain + ((target - gain) * (k + 1) / BLOCK);
        var value = 0.0;
        for (var n = 0; n < _overtones.Length; n++) value += (_overtones[n].Level + (_overtones[n].More * note.Force * level)) * Math.Sin(phase * (n + 1));
        sound[i + k] = (float)((value + (skin.Next(dice.Spread(1)) * 0.035)) * level * note.Force * 0.5);
      }
      gain = target;
    }
    Sound.FadeOut(sound, 0.05);
    return sound;
  }
}
