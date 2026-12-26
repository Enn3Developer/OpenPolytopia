namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What remains of the matches: medals, how they went, and who beats whom.</summary>
public partial class GameServer {
  private const int MOST_TALES = 16;
  /// <summary>Nobody sits at a table with more people than these.</summary>
  private const int MOST_RIVALS = 16;

  /// <summary>The last matches that somebody has asked about: when one ends, everybody who was there asks at the same time.</summary>
  private readonly List<(ulong GameId, MatchTale Tale)> _tales = [];

  private void RegisterMedalHandlers() {
    _dispatcher.Register<GetMedalsPacket>((c, p) => SendTo(c.Id, _store.GetMedals(AccountId(c), Today, p.Looking)));
    _dispatcher.Register<OpenBoxPacket>((c, p) => {
      if (Enum.IsDefined((TribeType)p.Tribe)) _store.OpenBox(AccountId(c), (TribeType)p.Tribe);
    });
    _dispatcher.Register<GetEndingPacket>(ManageGetEnding);
    _dispatcher.Register<GetHeadToHeadPacket>((c, p) => SendTo(c.Id, new HeadToHeadPacket { Versus = _store.GetHeadToHead(AccountId(c), p.AccountIds.Take(MOST_RIVALS)) }));
  }

  private void ManageGetEnding(NetworkConnection c, GetEndingPacket p) {
    var ending = new EndingPacket { GameId = p.GameId };
    // As long as somebody is playing, how it's going is nobody's business.
    if (_gameManager.Look(p.GameId) == null && !IsSpoiler(p.GameId, AccountId(c))) {
      var (account, people) = (AccountId(c), _store.PeopleOf(p.GameId));
      ending.Tale = TaleOf(p.GameId);
      if (people.Contains(account)) ending.Versus = _store.GetHeadToHead(account, people);
      // Around a computer they are all looking at the same window.
      foreach (var person in people.Where(person => person == account || HousePassword != null)) ending.Medals.AddRange(_store.GetMedalsOf(p.GameId, person));
    }
    SendTo(c.Id, ending);
  }

  private MatchTale TaleOf(ulong gameId) {
    var known = _tales.FindIndex(told => told.GameId == gameId);
    if (known >= 0) return _tales[known].Tale;
    // It may still have to be played: there will be something to tell another time.
    if (_store.LoadMatchReplay(gameId) is not { } recording) return new MatchTale();
    var tale = MatchTale.Of(recording);
    if (_tales.Count == MOST_TALES) _tales.RemoveAt(0);
    _tales.Add((gameId, tale));
    return tale;
  }
}
