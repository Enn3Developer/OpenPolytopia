namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What remains of the matches: who has won, how they went, medals, and who beats whom.</summary>
public sealed partial class GameServer {
  private const int MOST_TALES = 16;
  /// <summary>Nobody sits at a table with more people than these.</summary>
  private const int MOST_RIVALS = 16;

  /// <summary>The last matches that somebody has asked about: when one ends, everybody who was there asks at the same time.</summary>
  private readonly List<(ulong GameId, MatchTale Tale)> _tales = [];

  private void RegisterRecordHandlers() {
    InTheCorner<GetLeaderboardPacket>((c, p) =>
      SendTo(c.Id, new LeaderboardPacket { Bracket = p.Bracket, Entries = _store.GetLeaderboard(p.Bracket, p.Limit) }));
    InTheCorner<GetMatchHistoryPacket>((c, p) =>
      SendTo(c.Id, _store.GetMatchHistory(p.AccountId == 0 ? AccountOf(c) : p.AccountId, p.Limit)));
    InTheCorner<GetMatchReplayPacket>((c, p) => {
      var recording = IsSpoiler(p.GameId, AccountOf(c)) ? null : _store.Archive.LoadRecording(p.GameId);
      SendTo(c.Id, recording ?? new MatchReplayPacket { Result = GameActionResult.GameNotFound, GameId = p.GameId });
    });
    InTheCorner<GetEndingPacket>(ManageGetEnding);
    InTheCorner<GetHeadToHeadPacket>((c, p) =>
      SendTo(c.Id, new HeadToHeadPacket { Versus = _store.GetHeadToHead(AccountOf(c), p.AccountIds.Take(MOST_RIVALS)) }));
    InTheCorner<GetMedalsPacket>((c, p) => SendTo(c.Id, _store.Medals.Show(AccountOf(c), Today, p.Looking)));
    InTheCorner<OpenBoxPacket>((c, p) => {
      if (Enum.IsDefined((TribeType)p.Tribe)) _store.Medals.OpenBox(AccountOf(c), (TribeType)p.Tribe);
    });
  }

  private void ManageGetEnding(NetworkConnection c, GetEndingPacket p) {
    var (ending, account) = (new EndingPacket { GameId = p.GameId }, AccountOf(c));
    // As long as somebody is playing, how it's going is nobody's business.
    if (_gameManager.Look(p.GameId) == null && !IsSpoiler(p.GameId, account)) {
      var people = _store.PeopleOf(p.GameId);
      ending.Tale = TaleOf(p.GameId);
      if (people.Contains(account)) ending.Versus = _store.GetHeadToHead(account, people);
      // Around a computer they are all looking at the same window.
      foreach (var person in people.Where(person => person == account || IsAtHome))
        ending.Medals.AddRange(_store.Medals.From(p.GameId, person));
    }
    SendTo(c.Id, ending);
  }

  private MatchTale TaleOf(ulong gameId) {
    var known = _tales.FindIndex(told => told.GameId == gameId);
    if (known >= 0) return _tales[known].Tale;
    // It may still have to be played: there will be something to tell another time.
    if (_store.Archive.LoadRecording(gameId) is not { } recording) return new MatchTale();
    var tale = MatchTale.Of(recording);
    if (_tales.Count == MOST_TALES) _tales.RemoveAt(0);
    _tales.Add((gameId, tale));
    return tale;
  }
}
