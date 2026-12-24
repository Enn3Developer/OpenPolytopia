namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Several people around the same computer: they take turns in front of it, and each of them only sees what is theirs.</summary>
public partial class GameServer {
  /// <summary>
  /// The password of everybody, where everybody is in the same room: a server that has one lets whoever is at the computer be
  /// any of them. It's for the one inside the game, which nobody else can reach.
  /// </summary>
  public string? HousePassword { get; init; }

  /// <summary>Whose connection it is, for those where somebody else is sitting.</summary>
  private readonly Dictionary<uint, (uint AccountId, string Name)> _owners = [];

  private void RegisterCouchHandlers() {
    _dispatcher.Register<SeatFriendPacket>(ManageSeatFriendAsync);
    _dispatcher.Register<SitDownPacket>(ManageSitDown);
  }

  private async Task ManageSeatFriendAsync(NetworkConnection c, SeatFriendPacket p) {
    var result = LobbyActionResult.InvalidParameters;
    if (HousePassword is { } password && _lobbyManager[p.LobbyId] is { } lobby) {
      if (lobby.Host?.PlayerId != AccountId(c)) result = LobbyActionResult.NotHost;
      else if (await Task.Run(() => _store.Meet(p.Name, password)) is { } friend) {
        if (lobby[friend.Id] == null) LobbyManager.MakeRoom(lobby);
        result = _lobbyManager.JoinLobby(p.LobbyId, new LobbyPlayerData {
          PlayerId = friend.Id, Name = friend.DisplayName, Tribe = _lobbyManager.FreeTribe(lobby, p.Tribe, PlayableTribes()), Ready = true
        });
      }
    }
    AnswerHost(c, p.LobbyId, result);
  }

  private void ManageSitDown(NetworkConnection c, SitDownPacket p) {
    if (HousePassword == null) return;
    var session = _gameManager[p.GameId];
    var (account, name) = (0u, "");
    if (session?.Game[(int)p.PlayerId] is { BotDifficulty: 0 } player) (account, name) = (session.Accounts[player.Id], session.Names[player.Id]);
    else if (!_owners.TryGetValue(c.Id, out var owner)) (account, name) = (AccountId(c), _playerNames[c.Id]);
    else (account, name) = owner;

    _owners.TryAdd(c.Id, (AccountId(c), _playerNames[c.Id]));
    _gameManager.Disconnect(c.Id);
    (_authenticated[c.Id], _playerNames[c.Id]) = (account, name);
    SendTo(c.Id, new SatDownPacket { GameId = p.GameId, AccountId = account, Name = name });
    if (session != null) ManageJoinGame(c, new JoinGamePacket { GameId = p.GameId });
  }
}
