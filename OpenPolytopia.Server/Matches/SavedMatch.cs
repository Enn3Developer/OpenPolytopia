namespace OpenPolytopia.Server;

using System.Text.Json;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What goes into the rows of the database, and comes out of them again.</summary>
internal static class Row {
  private static readonly JsonSerializerOptions _options = new() { IncludeFields = true };

  public static string Write<T>(T thing) => JsonSerializer.Serialize(thing, _options);
  public static T Read<T>(string row) =>
    JsonSerializer.Deserialize<T>(row, _options) ?? throw new InvalidDataException("Empty saved state");
}

/// <summary>What the server knows apart from the lobbies and the matches.</summary>
/// <param name="Version">1 if it's from before there were clocks.</param>
/// <param name="NextLobbyId">The last id that was given to a table.</param>
/// <param name="Box">What the matches of the day come out of, see <see cref="DailyMatch"/>.</param>
internal sealed record SavedServer(int Version, ulong NextLobbyId, int Box = 0);

/// <summary>
/// A match as it's written down. The names of what is in it are in the database of every server, so they stay. Whatever can be null wasn't
/// there yet in some older version, except for the clock: a match that is over doesn't have one. The recording has pages of its own, see
/// <see cref="ReplayPage"/>.
/// </summary>
internal sealed record SavedSession(ulong Id, GameSnapshot Game, Dictionary<int, uint> Accounts, Dictionary<int, string> Names,
  TurnClockState? Clock, List<OldReplayFrame>? ReplayFrames = null, string? Name = null, int? Day = null,
  Dictionary<int, byte>? Paints = null, Dictionary<int, Kit>? Kits = null, Dictionary<uint, string>? CityNames = null) {
  public static SavedSession Of(GameSession match) {
    Dictionary<int, T> Each<T>(Func<Seat, T> what) => match.Seats.ToDictionary(seat => seat.Key, seat => what(seat.Value));
    return new SavedSession(match.Id, match.Game.ToSnapshot(), Each(seat => seat.Account), Each(seat => seat.Name),
      match.Clock?.ToSnapshot(), Name: match.Name, Day: match.Day, Paints: Each(seat => seat.Paint), Kits: Each(seat => seat.Kit),
      CityNames: new(match.CityNames));
  }

  /// <summary>The match itself, with nobody in front of it yet.</summary>
  /// <param name="data">What there is in the game.</param>
  /// <param name="pages">What has been recorded so far. Without any of it the recording begins here.</param>
  public GameSession Restore(GameData data, IReadOnlyList<ReplayPage>? pages = null) {
    var game = OpenPolytopia.Common.Gameplay.Game.Restore(Game, data);
    if (Clock == null && !game.Over) throw new InvalidDataException("Missing saved turn clock");
    var seats = Accounts.ToDictionary(seat => seat.Key, seat => new Seat(seat.Value, Names.GetValueOrDefault(seat.Key, ""),
      Paints?.GetValueOrDefault(seat.Key) ?? 0, Kits?.GetValueOrDefault(seat.Key) ?? default));
    var match = new GameSession(Id, game, seats, CityNames) {
      Name = Name ?? "", Day = Day, Clock = Clock == null ? null : TurnClock.FromSnapshot(Clock)
    };
    match.ResumeRecording(pages ?? [], ReplayFrames);
    foreach (var player in Accounts.Keys) match.LookAway(player);
    return match;
  }
}
