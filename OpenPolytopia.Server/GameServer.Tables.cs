namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The tables where people agree on a match, and how it begins.</summary>
public sealed partial class GameServer {
  /// <summary>Nobody looks through a longer list than this to find a table.</summary>
  private const int MOST_TO_CHOOSE = 100;

  private void RegisterTableHandlers() {
    InTheHall<GetLobbiesPacket>((c, _) =>
      SendTo(c.Id, new GetLobbiesResponsePacket { Lobbies = [.. _lobbyManager.FindFor(AccountOf(c), MOST_TO_CHOOSE).Select(_lobbyManager.Look)] }));
    InTheHall<CreateLobbyPacket>((c, p) => {
      if (_lobbyManager.MakeRoom() is { } gone) TellAboutTable(gone, new LobbyDeletedPacket { LobbyId = gone.Id });
      var result = _lobbyManager.Create(p.Rules, SeatFor(_guests[c.Id], p.Tribe, p.TeamId), out var table);
      Answer(c, new CreateLobbyResponsePacket { Result = result, LobbyId = table?.Id ?? 0 });
    });
    OnWish<JoinLobbyPacket, JoinLobbyResponsePacket>((who, p) => _lobbyManager.JoinLobby(p.LobbyId, SeatFor(who, p.Tribe, p.TeamId)));
    OnWish<LeaveLobbyPacket, LeaveLobbyResponsePacket>((who, p) => _lobbyManager.LeaveLobby(p.LobbyId, who.Account));
    OnWish<SetReadyPacket, SetReadyResponsePacket>((who, p) => _lobbyManager.SetReady(p.LobbyId, who.Account, p.Ready));
    OnWish<SetTeamPacket, SetTeamResponsePacket>((who, p) => _lobbyManager.SetTeam(p.LobbyId, who.Account, p.TeamId));
    OnWish<SetTribePacket, SetTribeResponsePacket>((who, p) => _lobbyManager.SetTribe(p.LobbyId, who.Account, p.Tribe));
    OnWish<SetPaintPacket, HostActionResponsePacket>((who, p) => _lobbyManager.SetPaint(p.LobbyId, who.Account, p.PlayerId, p.Paint));
    // Only the host gets any further with these.
    OnWish<ChangeLobbyPacket, HostActionResponsePacket>((who, p) => _lobbyManager.Change(p, who.Account));
    OnWish<ChangeSeatPacket, HostActionResponsePacket>((who, p) => _lobbyManager.ChangeSeat(p, who.Account));
    OnWish<EmptySeatPacket, HostActionResponsePacket>((who, p) => _lobbyManager.EmptySeat(p.LobbyId, who.Account, p.PlayerId));
    OnWish<RollNamePacket, HostActionResponsePacket>((who, p) => _lobbyManager.RollName(p.LobbyId, who.Account));
    OnWish<StartLobbyPacket, HostActionResponsePacket>((who, p) => _lobbyManager.Start(p.LobbyId, who.Account));
    InTheHall<AddBotPacket>((c, p) => {
      var result = _lobbyManager.AddBot(p, AccountOf(c), out var bot);
      Answer(c, new BotActionResponsePacket { Result = result, LobbyId = p.LobbyId, BotSlotId = bot });
    });
    InTheHall<RemoveBotPacket>((c, p) => {
      var result = _lobbyManager.RemoveBot(p.LobbyId, AccountOf(c), p.BotSlotId);
      Answer(c, new BotActionResponsePacket { Result = result, LobbyId = p.LobbyId, BotSlotId = p.BotSlotId });
    });
  }

  private void OnWish<TWish, TAnswer>(Func<Guest, TWish, LobbyActionResult> grant)
    where TWish : ITableWish where TAnswer : ITableAnswer, new() =>
    InTheHall<TWish>((c, p) => Answer(c, new TAnswer { Result = grant(_guests[c.Id], p), LobbyId = p.LobbyId }));

  /// <summary>
  /// Tells somebody whether they get what they want at a table. If they do, everybody sees what the table looks like now.
  /// </summary>
  private void Answer(NetworkConnection c, ITableAnswer answer) {
    SendTo(c.Id, answer);
    if (answer.Result != LobbyActionResult.Ok) return;
    if (_lobbyManager[answer.LobbyId] is { } table) BroadcastTable(table);
    else BroadcastTo(_guests.Connections.Where(IsFree).Union([c.Id]), new LobbyDeletedPacket { LobbyId = answer.LobbyId });
  }

  private LobbyPlayerData SeatFor(Guest guest, uint tribe, byte team) => new() {
    PlayerId = guest.Account, Name = guest.Name, Tribe = tribe, TeamId = team, Kit = KitOf(guest.Account).Kit
  };

  /// <summary>Whether somebody has no match in front of them.</summary>
  private bool IsFree(uint connection) => !_gameManager.IsWatching(connection);
  private IEnumerable<uint> ConnectionsAt(LobbyData table) => _guests.ConnectionsOf(table.Players.Select(player => player.PlayerId));

  /// <summary>
  /// News about a table are for whoever is looking for one, and for its own people, wherever they are. In the middle of a match nobody else
  /// wants to know, and whoever comes back from there asks for all of the tables anyway.
  /// </summary>
  private IEnumerable<uint> ListenersOf(LobbyData table) => _guests.Connections.Where(IsFree).Union(ConnectionsAt(table));
  private void TellAboutTable(LobbyData table, IPacket news) => BroadcastTo(ListenersOf(table), news);
  private void BroadcastTable(LobbyData table) => TellAboutTable(table, new LobbyUpdatedPacket { Lobby = _lobbyManager.Look(table) });

  /// <summary>Tells everybody that somebody has come or gone, if they have a seat somewhere.</summary>
  private void BroadcastPresence(uint account) {
    foreach (var table in _lobbyManager.Lobbies.Where(table => table[account] != null)) BroadcastTable(table);
  }

  // The match begins -------------------------------------------------------------------------------------------------

  /// <summary>
  /// Lays out a match, and lets it begin. The first part takes a while, and nobody has to wait for it: at a table that is about to begin
  /// nobody can change anything but their name, and then it's laid out once more in the next round.
  /// </summary>
  private async Task BeginMatchAsync(string row) {
    var table = Row.Read<LobbyData>(row);
    GameSession? match = null;
    try { match = await GameManager.LayAsync(table, _gameData); }
    catch (Exception e) {
      Console.Error.WriteLine($"The match of table {table.Id} can't be laid out, and its people have to agree on something else: {e}");
    }
    await WithStateAsync("a match that begins", () => {
      var now = _lobbyManager.Lobbies.FirstOrDefault(other => other.Id == table.Id);
      if (now == null || Write(now) != row) return;
      if (match != null) SitDown(_lobbyManager.Begin(table.Id), match);
      else BroadcastTable(_lobbyManager.CallOff(table.Id));
    });
  }

  /// <summary>Everybody at a table moves on to the match that has been laid out for them.</summary>
  private void SitDown(LobbyData table, GameSession match) {
    var here = ConnectionsAt(table).ToList();
    // Whoever is in the middle of another match stays there, and is called when it's their turn like everybody who is away.
    // At home the same person can be in two windows: any of them will do.
    var free = new Dictionary<uint, uint>();
    foreach (var connection in here.Where(IsFree)) free[_guests[connection].Account] = connection;
    var listeners = ListenersOf(table).ToList();
    _gameManager.Open(match, free, Now);
    Console.WriteLine($"Starting game for lobby {table.Id} with {table.PlayersCount} players");
    BroadcastTo(here, new GameStartedPacket { LobbyId = table.Id, Players = table.Players });
    foreach (var (player, connection) in match.Connections) SendTo(connection, match.BuildState(player));
    SendClock(match, match.ConnectionIds);
    CallBack(match, match.Game.CurrentPlayer);
    _bots.Wake(match);
    BroadcastTo(listeners, new LobbyDeletedPacket { LobbyId = table.Id });
  }
}
