namespace TuneForge.Sounds;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>What is heard when something happens in the game.</summary>
/// <param name="Name">The name of its file. When there is more than one take, each has its number after it.</param>
/// <param name="Takes">How many times it's recorded: nobody wants to hear the same knock twice in a row.</param>
/// <param name="Seconds">How long it can be, until the room is quiet again.</param>
/// <param name="Loud">How loud its loudest fifth of a second is, in LUFS.</param>
/// <param name="Perform">What is done in each take, counting from 0.</param>
public sealed record Effect(string Name, int Takes, double Seconds, double Loud, Action<Take, int> Perform) {
  /// <summary>How loud the table answers, in decibels, for what touches it; null for what doesn't.</summary>
  public double? Table { get; init; }
  /// <summary>How much of the room is heard, in decibels under what is close to the microphone.</summary>
  public double Room { get; init; } = -13;
  /// <summary>Seconds for the echoes to fade away.</summary>
  public double Echo { get; init; } = 0.5;
  /// <summary>Whether it's played by musicians: chords that are pushed like a blow would growl.</summary>
  public bool IsMusic { get; init; }

  public IEnumerable<string> Files => Takes == 1 ? [Name] : Enumerable.Range(1, Takes).Select(i => $"{Name}_{i}");
}

/// <summary>
/// Where the effects are recorded: at the same table where the music is played, with the microphone much closer. All of them
/// go through here, which is what makes them things of the same room.
/// </summary>
public static class Booth {
  private const double CEILING = -3;
  // How much the loudest peaks can be rounded off, before it's heard.
  private const double MOST_PRESS = 7;
  private const double QUIET = -62;
  private static readonly Seat _seat = new(0.22, 0.62);

  /// <summary>
  /// The table. Whatever falls on it shakes all of it, and it answers with its own voice: that of a thick board, a cloth and
  /// four legs.
  /// </summary>
  private static readonly Body _table = new(2026, [
    (92, 8, 0.6), (131, 10, 1.0), (178, 11, 0.95), (247, 12, 0.8), (305, 13, 0.65), (392, 14, 0.55),
  ], from: 460, gap: 58, turn: 750, slope: 1.35, sharpness: 13);

  /// <summary>Records one take, with a single microphone.</summary>
  public static float[] Record(Effect effect, SoundFont font, int number) {
    var take = new Take(font, effect.Seconds, new Dice(effect.Name.Aggregate((uint)number + 1, (hash, c) => (hash * 31) + c)));
    effect.Perform(take, number);
    if (effect.Table is { } answer) take.Add(Fourier.Convolve(take.Tape, _table.Answer, loops: false), 0, answer);
    var (near, _) = Room.Place(take.Tape, _seat, loops: false);
    var (far, _) = Room.Echo(take.Tape, take.Tape, effect.Echo, loops: false);
    var room = effect.Room + Loudness.Loudest(near, 0.2) - Loudness.Loudest(far, 0.2);
    Sound.Add(near, far, 0, Sound.FromDecibels(room), loops: false);

    // Nothing on a table is that deep, and small speakers would only choke on it.
    Filter[] tone = [Filter.HighPass(55), Filter.HighShelf(9000, -1.5)];
    Sound.Pass(near, false, x => tone[1].Next(tone[0].Next(x)));
    Sound.FadeOut(near, effect.Seconds * 0.3);
    return Trim(Level(near, effect.Loud, effect.IsMusic));
  }

  /// <summary>
  /// Makes it as loud as it has to be. The peaks of a blow are over before anybody hears them, and can be rounded off, as tape
  /// does; when a chord sticks out, somebody has to lean on the volume.
  /// </summary>
  private static float[] Level(float[] sound, double loud, bool isMusic) {
    var ceiling = Sound.FromDecibels(CEILING);
    var gain = Sound.FromDecibels(loud - Loudness.Loudest(sound, 0.2));
    var most = ceiling / sound.Max(Math.Abs) * Sound.FromDecibels(MOST_PRESS);
    var result = sound;
    for (var i = 0; i < 6; i++) {
      gain = Math.Min(gain, most);
      result = Array.ConvertAll(sound, x => (float)(isMusic ? x * gain : Press(x * gain, ceiling)));
      if (isMusic) Lean(result, ceiling);
      gain *= Sound.FromDecibels(loud - Loudness.Loudest(result, 0.2));
    }
    return result;
  }

  private static double Press(double x, double ceiling) {
    var knee = ceiling * 0.5;
    var over = Math.Abs(x) - knee;
    return over <= 0 ? x : Math.Sign(x) * (knee + ((ceiling - knee) * Math.Tanh(over / (ceiling - knee))));
  }

  /// <summary>Turns the volume down around the peaks, a moment before they come and as slowly as it can.</summary>
  private static void Lean(float[] sound, double ceiling) {
    var bell = Sound.Push(0.024);
    var reach = bell.Length / 2;
    var lowest = new double[sound.Length];
    for (var i = 0; i < sound.Length; i++) {
      lowest[i] = 1;
      for (var j = Math.Max(0, i - reach); j <= Math.Min(sound.Length - 1, i + reach); j++) lowest[i] = Math.Min(lowest[i], ceiling / Math.Max(ceiling, Math.Abs(sound[j])));
    }
    for (var i = 0; i < sound.Length; i++) {
      var hand = 0.0;
      for (var j = 0; j < bell.Length; j++) hand += bell[j] * lowest[Math.Clamp(i + j - reach, 0, sound.Length - 1)];
      sound[i] *= (float)hand;
    }
  }

  /// <summary>Takes away the silence at both ends: an effect has to start when it is asked to.</summary>
  private static float[] Trim(float[] sound) {
    var peak = sound.Max(Math.Abs);
    var start = Array.FindIndex(sound, x => Math.Abs(x) > peak * 0.01);
    var end = Array.FindLastIndex(sound, x => Math.Abs(x) > peak * Sound.FromDecibels(QUIET)) + 1;
    var result = sound[start..end];
    for (var i = 0; i < Math.Min(16, result.Length); i++) result[i] *= (i + 1) / 17f;
    Sound.FadeOut(result, 0.012);
    return result;
  }
}
