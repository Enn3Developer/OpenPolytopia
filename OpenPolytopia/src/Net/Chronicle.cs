namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>What the server remembers of the matches that are over: what hangs on the shelf, and who has beaten whom.</summary>
public sealed class Chronicle(Session session) {
  /// <summary>How the matches with somebody have gone, by account: it goes on being true until the next one ends.</summary>
  private readonly Dictionary<uint, HeadToHead> _versus = [];

  /// <summary>What is on the shelf of the player, as the server has told it last.</summary>
  public MedalsPacket? Medals { get; private set; }
  /// <summary>The match of the day.</summary>
  public DailyPacket? Daily { get; private set; }

  /// <param name="looking">Whether the shelf is in front of the player: the next time nothing that is there now will be new.</param>
  public void RequestMedals(bool looking = false) => session.Send(new GetMedalsPacket { Looking = looking });

  /// <summary>Tells the server that the key to the box of a tribe has been turned.</summary>
  public void OpenBox(TribeType tribe) {
    if (Medals is not { } medals || medals.Medals.Find(medal => medal.Medal == Editions.KeyOf(tribe)) is not { } key) return;
    key.IsNew = false;
    session.Send(new OpenBoxPacket { Tribe = (uint)tribe });
    session.News.Tell(medals);
  }

  /// <summary>Asks how a match that is over went, and waits for the answer.</summary>
  /// <param name="gameId">Which match.</param>
  /// <param name="tree">Whose time counts.</param>
  /// <param name="seconds">For how long to wait.</param>
  /// <returns>Null when there is nothing to ask about, or nobody answers.</returns>
  public async Task<EndingPacket?> AskForEndingAsync(ulong gameId, SceneTree tree, double seconds) {
    if (gameId == 0 || !session.Authenticated) return null;
    var answer = new TaskCompletionSource<EndingPacket?>();
    var stop = session.News.On<EndingPacket>(ending => { if (ending.GameId == gameId) answer.TrySetResult(ending); });
    tree.CreateTimer(seconds).Timeout += () => answer.TrySetResult(null);
    session.RequestEnding(gameId);
    try { return await answer.Task; }
    finally { stop(); }
  }

  /// <summary>How the matches with somebody have gone, if they have ever played one that one of the two has won.</summary>
  public HeadToHead? Against(uint accountId) => _versus.TryGetValue(accountId, out var versus) && versus.Won + versus.Lost > 0 ? versus : null;

  /// <summary>Asks about whoever is not known yet.</summary>
  public void MeetPeople(IEnumerable<uint> accountIds) {
    var strangers = accountIds.Where(id => id != session.PlayerId && !_versus.ContainsKey(id)).Distinct().ToArray();
    if (strangers.Length == 0 || !session.Authenticated) return;
    // Nobody has to ask twice while the answer is on its way.
    foreach (var stranger in strangers) _versus[stranger] = new HeadToHead { AccountId = stranger };
    session.Send(new GetHeadToHeadPacket { AccountIds = strangers });
  }

  internal void Hear(IPacket packet) {
    switch (packet) {
      case MedalsPacket medals: Medals = medals; break;
      case DailyPacket daily: Daily = daily; break;
      case DailyReadyPacket ready when Daily is { } today: today.GameId = ready.GameId; break;
      case HeadToHeadPacket people:
        foreach (var versus in people.Versus) _versus[versus.AccountId] = versus;
        break;
      case EndingPacket ending:
        // Whatever was known about the others is not true any more.
        _versus.Clear();
        if (ending.Medals.Count > 0) RequestMedals();
        break;
    }
  }

  /// <summary>Somebody else sits down at the same computer. They have keys of their own, and other people to settle a score with.</summary>
  internal void ChangeHands() {
    Medals = null;
    _versus.Clear();
    RequestMedals();
  }

  /// <summary>Somebody else is going to play, or on another server.</summary>
  internal void Forget() {
    (Medals, Daily) = (null, null);
    _versus.Clear();
  }
}
