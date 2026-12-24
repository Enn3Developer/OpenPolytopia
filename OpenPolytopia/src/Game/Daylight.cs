namespace OpenPolytopia;

using System;
using System.Linq;
using Godot;

/// <summary>
/// The day and the hour on the table, which are the ones of the computer. To see it on another day, start the game with
/// <c>-- --date=2026-10-31T21:00</c>.
/// </summary>
internal static class TableClock {
  private const string FLAG = "--date=";
  private static TimeSpan _ahead = AskedFor() is { } moment ? moment - DateTime.Now : TimeSpan.Zero;

  public static DateTime Now => DateTime.Now + _ahead;

  /// <summary>Goes on from another moment; null for the real one.</summary>
  public static void Set(DateTime? moment) => _ahead = moment is { } other ? other - DateTime.Now : TimeSpan.Zero;

  private static DateTime? AskedFor() =>
    OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith(FLAG, StringComparison.Ordinal)) is { } asked &&
    DateTime.TryParse(asked[FLAG.Length..], System.Globalization.CultureInfo.InvariantCulture, out var moment) ? moment : null;
}

/// <summary>The four lights of a day; the rest of the time it's between two of them.</summary>
public enum DayPart { Morning, Day, Evening, Night }

/// <summary>What there is outside of the window: how far it is from one part of the day to the next.</summary>
internal readonly record struct Daylight(DayPart From, DayPart To, float Share) {
  /// <summary>Nobody notices smaller steps than these, and each of them is some work.</summary>
  private const float STEPS = 48f;
  /// <summary>Nobody knows where the player is, but most people live about this far from the equator.</summary>
  private const float LATITUDE = 43f;
  private const float NOON = 12.2f;

  /// <summary>How much of the night there is in it.</summary>
  public float Darkness => (From == DayPart.Night ? 1f - Share : 0f) + (To == DayPart.Night ? Share : 0f);

  public static Daylight Always(DayPart part) => new(part, part, 0f);

  public static Daylight At(DateTime now, TimeZoneInfo zone) {
    var (rise, set) = Sun(now, zone);
    var hour = (float)now.TimeOfDay.TotalHours;
    ReadOnlySpan<(float Hour, DayPart Part)> day = [
      (rise - 1.2f, DayPart.Night), (rise + 0.6f, DayPart.Morning), (rise + 2.5f, DayPart.Day),
      (set - 2.6f, DayPart.Day), (set - 0.6f, DayPart.Evening), (set + 0.8f, DayPart.Night),
    ];
    for (var i = 1; i < day.Length; i++) {
      var (before, after) = (day[i - 1], day[i]);
      if (hour < before.Hour || hour >= after.Hour) continue;
      if (before.Part == after.Part) return Always(before.Part);
      var share = Mathf.SmoothStep(0f, 1f, (hour - before.Hour) / (after.Hour - before.Hour));
      return new Daylight(before.Part, after.Part, Mathf.Round(share * STEPS) / STEPS);
    }
    return Always(DayPart.Night);
  }

  /// <summary>When the sun comes up and goes down, in hours: in December it's dark before dinner, and in June it isn't.</summary>
  internal static (float Rise, float Set) Sun(DateTime day, TimeZoneInfo zone) {
    // Where the clocks are ahead in January, it's summer in January.
    var isUpsideDown = zone.GetUtcOffset(new DateTime(day.Year, 1, 1)) > zone.GetUtcOffset(new DateTime(day.Year, 7, 1));
    var tilt = Mathf.DegToRad(isUpsideDown ? -23.44f : 23.44f) * Mathf.Sin(Mathf.Tau * (day.DayOfYear - 81) / 365.25f);
    var half = Mathf.RadToDeg(Mathf.Acos(-Mathf.Tan(Mathf.DegToRad(LATITUDE)) * Mathf.Tan(tilt))) / 15f;
    var noon = NOON + (zone.IsDaylightSavingTime(day) ? 1f : 0f);
    return (noon - half, noon + half);
  }
}
