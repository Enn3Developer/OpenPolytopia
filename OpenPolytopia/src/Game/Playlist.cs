namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;

/// <summary>What it is like around the table, as far as the music is concerned.</summary>
/// <param name="IsDark">Whether somebody would light a candle, see <see cref="RoomLight.IsDark"/>.</param>
/// <param name="Occasion">What the table is dressed for.</param>
internal readonly record struct Moment(bool IsDark, Occasion Occasion) {
  public static Moment Now => new(RoomLight.IsDark, Occasions.On(TableClock.Now));

  /// <summary>The tunes that belong to it, on top of those that are good at any time.</summary>
  public IEnumerable<string> Tunes {
    get {
      if (Occasion.HasFlag(Occasion.Winter)) yield return Records.WINTER;
      if (IsDark) yield return Records.EVENING;
    }
  }
}

/// <summary>
/// Remembers what has been played. The tunes of the moment go first, and nothing comes back as long as something else hasn't
/// been heard for longer.
/// </summary>
internal sealed class Playlist {
  private readonly Random _random = new();
  /// <summary>The last one is at the end.</summary>
  private readonly List<string> _heard = [];

  /// <summary>The next one, out of those that suit a mood; null when there are none.</summary>
  public string? Next(Mood mood, Moment moment, IReadOnlyList<TribeType>? company = null) {
    var tunes = MusicPlayer.TunesFor(mood, moment, company);
    if (tunes.Length == 0) return null;
    var others = tunes.Where(tune => !_heard.Contains(tune)).ToArray();
    var next = others.Length == 0 ? tunes.MinBy(_heard.IndexOf)! : moment.Tunes.FirstOrDefault(others.Contains) ?? others[_random.Next(others.Length)];
    Hear(next);
    return next;
  }

  /// <summary>Remembers one that somebody else has chosen.</summary>
  public void Hear(string tune) {
    _heard.Remove(tune);
    _heard.Add(tune);
  }

  /// <summary>Whether there is something else to play than the tune that was chosen last.</summary>
  public bool HasMore(Mood mood, Moment moment, IReadOnlyList<TribeType>? company = null) => MusicPlayer.TunesFor(mood, moment, company).Any(tune => tune != _heard.LastOrDefault());
}
