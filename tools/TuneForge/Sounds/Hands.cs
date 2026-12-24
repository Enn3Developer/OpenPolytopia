namespace TuneForge.Sounds;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>An instrument with a hand on it: each of its notes is gone after a while, instead of ringing for as long as it could.</summary>
/// <param name="instrument">What is played.</param>
/// <param name="seconds">Time after which nothing is left of a note.</param>
public sealed class Muffled(Instrument instrument, double seconds) : Instrument {
  public override void Play(IReadOnlyList<Note> notes, float[] buffer, bool loops, Dice dice) {
    foreach (var (note, i) in notes.Select((note, i) => (note, i))) {
      var sound = new float[Sound.Samples(seconds)];
      instrument.Play([note with { Start = 0, Length = Math.Min(note.Length, seconds) }], sound, false, dice.Branch(i));
      for (var k = 0; k < sound.Length; k++) sound[k] *= (float)Math.Pow(10, -3.0 * k / sound.Length);
      Sound.Add(buffer, sound, Sound.Samples(note.Start), 1, loops);
    }
  }
}

/// <summary>
/// Two people who play the same thing on two instruments of the same kind. They agree about the notes, not about the
/// thousandths of a second, and that is what makes them two people.
/// </summary>
public sealed class Duet(Instrument one, Instrument other) : Instrument {
  private const double APART = 0.007;

  public override void Play(IReadOnlyList<Note> notes, float[] buffer, bool loops, Dice dice) {
    foreach (var (player, i) in ((Instrument[])[one, other]).Select((player, i) => (player, i))) {
      var hand = dice.Branch(i);
      var sound = new float[buffer.Length];
      player.Play([.. notes.Select(note => note with {
        Start = Math.Max(0, note.Start + (i * APART * hand.Next())), Pitch = note.Pitch + (i * 0.04), Force = Math.Clamp(note.Force + hand.Spread(0.06), 0.05, 1),
      })], sound, loops, hand.Branch(1));
      Sound.Add(buffer, sound, 0, Sound.FromDecibels((i * -2) - Loudness.Loudest(sound, 0.2)), loops: false);
    }
  }
}
