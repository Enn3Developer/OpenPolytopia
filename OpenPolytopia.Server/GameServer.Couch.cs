namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Several people around the same computer: they take turns in front of it, and each of them only sees what is theirs.</summary>
public sealed partial class GameServer {
  /// <summary>
  /// The password of everybody, where everybody is in the same room: a server that has one lets whoever is at the computer be any of them.
  /// It's for the one inside the game, which nobody else can reach.
  /// </summary>
  public string? HousePassword { get; init; }
  /// <summary>Whether everybody is in the same room.</summary>
  private bool IsAtHome => HousePassword != null;

  private void RegisterCouchHandlers() {
    _dispatcher.Register<SeatFriendPacket>(ManageSeatFriendAsync);
    _dispatcher.Register<SitDownPacket>(ManageSitDown);
  }

  private async Task ManageSeatFriendAsync(NetworkConnection c, SeatFriendPacket p) {
    var result = LobbyActionResult.InvalidParameters;
    if (HousePassword is { } password && _lobbyManager[p.LobbyId] is { } table) {
      if (table.Host?.PlayerId != AccountOf(c)) result = LobbyActionResult.NotHost;
      else if (await Task.Run(() => _store.Accounts.Meet(p.Name, password)) is { } friend) {
        if (table[friend.Id] == null) LobbyManager.MakeRoom(table);
        var guest = new Guest { Account = friend.Id, Name = friend.DisplayName };
        var seat = SeatFor(guest, _lobbyManager.FreeTribe(table, p.Tribe), team: 0);
        seat.Ready = true;
        result = _lobbyManager.JoinLobby(p.LobbyId, seat);
      }
    }
    Answer(c, new HostActionResponsePacket { Result = result, LobbyId = p.LobbyId });
  }

  /// <summary>Whoever has to play and is doing something else hears about it. At home everybody is at the same computer.</summary>
  private void CallBack(GameSession match, int player) {
    if (match.Connections.ContainsKey(player) || match.Game[player] is not { BotDifficulty: 0 }) return;
    var called = match.Seats[player].Account;
    BroadcastTo(_guests.ConnectionsOf(account => IsAtHome || account == called),
      new YourTurnPacket { GameId = match.Id, GameName = match.Name, PlayerName = match.Seats[player].Name });
  }

  /// <summary>Somebody else sits down in front of the computer, to play in a match; or whoever it belongs to comes back.</summary>
  private void ManageSitDown(NetworkConnection c, SitDownPacket p) {
    if (!IsAtHome) return;
    var guest = _guests[c.Id];
    var owner = guest.Owner ?? (guest.Account, guest.Name);
    var match = _gameManager.Look(p.GameId);
    var seat = match?.Game[(int)p.PlayerId] is { BotDifficulty: 0 } player ? match.Seats[player.Id] : null;
    var (account, name) = seat != null ? (seat.Account, seat.Name) : owner;
    _gameManager.Disconnect(c.Id);
    _guests.Know(c.Id, guest with { Account = account, Name = name, Owner = owner });
    var (kit, changedAt) = KitOf(account);
    SendTo(c.Id, new SatDownPacket { GameId = p.GameId, AccountId = account, Name = name, Kit = kit, KitChangedAt = changedAt });
    if (match != null) PutInFrontOf(c, p.GameId);
  }
}
