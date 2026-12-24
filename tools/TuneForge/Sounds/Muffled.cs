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
