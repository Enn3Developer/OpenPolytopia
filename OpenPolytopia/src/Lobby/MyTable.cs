namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;

/// <summary>
/// The table on show, and everything that has been asked for there and that nobody has answered yet. Whoever changes several things in a row is faster
/// than the server, and what it says in between is about a moment ago.
/// </summary>
internal sealed class MyTable {
  private readonly Session _session = Session.Current;
  private int _asked, _readyAsked;
  /// <summary>How many seats there will be when everything has been answered.</summary>
  private uint _seats;

  /// <summary>0 while the list of tables is on show.</summary>
  public ulong Id { get; private set; }

  /// <summary>The table as it was the last time that somebody looked, to tell what has changed.</summary>
  public LobbyData? Before { get; set; }

  /// <summary>Whether the player has pressed the button that starts the match.</summary>
  public bool IsStarting { get; private set; }

  /// <summary>The table as it is now, if the player has a seat there.</summary>
  public LobbyData? Now => Id == 0 ? null : _session.Lobbies.FirstOrDefault(table => table.Id == Id && table[_session.PlayerId] != null);

  public uint Me => _session.PlayerId;
  public bool IsMe(LobbyPlayerData player) => player.PlayerId == Me;
  /// <summary>Whether the player is the host.</summary>
  public bool Decides(LobbyData table) => table.Host?.PlayerId == Me;
  /// <summary>Whoever decides for the bots, and for everybody at this computer.</summary>
  public bool SpeaksFor(LobbyData table, LobbyPlayerData player) => IsMe(player) || (Decides(table) && (player.IsBot || _session.AtHome));

  /// <summary>Whether everything that the host has asked for has been answered: only then what the server says is what the player wants.</summary>
  public bool IsSettled => _asked == 0;
  /// <summary>The same for those who aren't sure whether they are ready.</summary>
  public bool KnowsWhoIsReady => _readyAsked == 0;

  /// <summary>Goes to another table, or away from this one.</summary>
  /// <returns>Whether that's somewhere else than before.</returns>
  public bool GoTo(ulong id) {
    if (id == Id) return false;
    (Id, Before) = (id, null);
    Forget();
    return true;
  }

  /// <summary>Nobody answers any more.</summary>
  public void Forget() => (_asked, _readyAsked, _seats, IsStarting) = (0, 0, 0, false);

  /// <summary>Asks for something that only the host can do. There is one answer for each of them.</summary>
  public void Ask(Action ask) {
    _asked++;
    ask();
  }

  public void Answered() {
    _asked = Math.Max(0, _asked - 1);
    if (_asked == 0) (IsStarting, _seats) = (false, 0);
  }

  public void Start() {
    if (Now is not { } table) return;
    IsStarting = true;
    Ask(() => _session.StartLobby(table.Id));
  }

  public void SayReady(bool isReady) {
    if (Now is not { } table) return;
    _readyAsked++;
    _session.SetReady(table.Id, isReady);
  }

  public void HeardReady() => _readyAsked = Math.Max(0, _readyAsked - 1);

  /// <summary>Changes something about somebody who doesn't do it on their own.</summary>
  public void ChangeSeat(LobbyPlayerData player, Action<LobbyPlayerData> change) {
    if (Now is not { } table) return;
    var seat = new LobbyPlayerData { PlayerId = player.PlayerId, TeamId = player.TeamId, Tribe = player.Tribe, BotDifficulty = player.BotDifficulty };
    change(seat);
    Ask(() => _session.ChangeSeat(table.Id, seat));
  }

  /// <summary>How many seats there have to be: two more in a row are two more, also when the server has only heard of the first one.</summary>
  /// <param name="table">The table as the server knows it.</param>
  /// <param name="more">How many to add, or to take away.</param>
  /// <param name="size">The map, that has room for so many.</param>
  public uint Seats(LobbyData table, int more, uint size) =>
    _seats = Math.Max(table.PlayersCount, Math.Min((uint)((_asked > 0 && _seats > 0 ? _seats : table.MaxPlayers) + more), LobbyRules.MaxPlayersFor(size)));
}
