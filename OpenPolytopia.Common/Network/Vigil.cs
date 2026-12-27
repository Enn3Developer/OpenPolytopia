namespace OpenPolytopia.Common.Network;

/// <summary>
/// Somebody who listens whether there is still anybody at the other end of a line. They look at regular intervals, ask now and then, and know
/// when it's time to hang up.
/// </summary>
/// <param name="begin">When the line was opened.</param>
public sealed class Vigil(DateTime begin) {
  /// <summary>However little somebody has to say, after this long there is nobody.</summary>
  public static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(30);
  /// <summary>
  /// How many looks go by from one question to the next one, and after how many without a word nobody is there any more. Whatever gets lost
  /// on the way comes back sooner than that, and on a line that is dead every order would wait for nothing.
  /// </summary>
  public const int LOOKS_PER_QUESTION = 2, SILENT_LOOKS = 7;

  private readonly DateTime _begin = begin;
  private DateTime _heard = begin;
  private int _looks, _silent;

  /// <summary>Has another look.</summary>
  /// <param name="heard">When the last word came.</param>
  /// <param name="now">What time it is.</param>
  /// <param name="answers">Whether whoever is there has ever answered a question. Servers before 0.5.1 don't: they say something on their own, every ten seconds.</param>
  /// <returns>Whether it's over, and if not whether it's time for another question.</returns>
  public (bool IsOver, bool Asks) Look(DateTime heard, DateTime now, bool answers) {
    // Only the time counts when somebody was awake to hear something. After a long sleep the server has given up anyway.
    _silent = heard == _heard ? _silent + 1 : 0;
    _heard = heard;
    // Everybody answers a greeting.
    var isPrompt = answers || heard == _begin;
    return ((isPrompt && _silent >= SILENT_LOOKS) || now - heard > TIMEOUT, _looks++ % LOOKS_PER_QUESTION == 0);
  }
}
