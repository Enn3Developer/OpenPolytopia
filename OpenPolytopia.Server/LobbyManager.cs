namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Owns all the lobbies on the server.</summary>
public class LobbyManager {
  private readonly Dictionary<ulong, LobbyData> _lobbies = new();
  private ulong _nextId;

  public ulong LastId => _nextId;
  public IReadOnlyCollection<LobbyData> Lobbies => _lobbies.Values;
  public int LobbiesCount => _lobbies.Count;
  public LobbyData? this[ulong id] => _lobbies.GetValueOrDefault(id);
  public bool IsPlayerInAnyLobby(uint playerId) => _lobbies.Values.Any(l => l[playerId] != null);
  public void RemoveLobby(ulong lobbyId) => _lobbies.Remove(lobbyId);

  public void Restore(ulong lastId, IEnumerable<LobbyData> lobbies) {
    _lobbies.Clear();
    _nextId = lastId;
    foreach (var lobby in lobbies)
      if (lobby.Id == 0 || lobby.Id > lastId || !_lobbies.TryAdd(lobby.Id, lobby))
        throw new InvalidDataException("Invalid persisted lobby id");
  }

  public LobbyActionResult CreateLobby(uint maxPlayers, uint worldSize, LobbyPlayerData creator,
    out LobbyData? lobby, uint timerMode = 1, uint gameMode = 0, uint mapType = 0,
    int mapSeed = 0, byte tribeDraftMode = 0, bool fogEnabled = true, bool allowSpectators = true,
    bool spectatorDelay = false) {
    if (!LobbyRules.IsValidLobby(maxPlayers, worldSize) || timerMode > 1 || gameMode > 2 || mapType > 3 ||
        tribeDraftMode > 2 || creator.TeamId > 4) {
      lobby = null;
      return LobbyActionResult.InvalidParameters;
    }
    lobby = new LobbyData {
      Id = ++_nextId, MaxPlayers = maxPlayers, WorldSize = worldSize, Players = [creator],
      TimerMode = timerMode, GameMode = gameMode, MapType = mapType,
      MapSeed = mapSeed, TribeDraftMode = tribeDraftMode, FogEnabled = fogEnabled,
      AllowSpectators = allowSpectators, SpectatorDelay = spectatorDelay
    };
    _lobbies[lobby.Id] = lobby;
    return LobbyActionResult.Ok;
  }

  public LobbyActionResult JoinLobby(ulong lobbyId, LobbyPlayerData player) {
    if (player.TeamId > 4) return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby[player.PlayerId] != null) return LobbyActionResult.AlreadyJoinedLobby;
    if (lobby.PlayersCount >= lobby.MaxPlayers) return LobbyActionResult.LobbyFull;
    if (lobby.TribeDraftMode == 1 && lobby.Players.Any(p => p.Tribe == player.Tribe))
      return LobbyActionResult.InvalidParameters;
    if (lobby.TribeDraftMode == 2 && lobby.Players.Count > 0)
      player.Tribe = lobby.Players[0].Tribe;
    lobby.Players.Add(player);
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult SetTeam(ulong lobbyId, uint playerId, byte teamId) {
    if (teamId > 4) return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out _, out var player, out var error)) return error;
    player.TeamId = teamId;
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult LeaveLobby(ulong lobbyId, uint playerId) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    lobby.Players.Remove(player);
    if (lobby.PlayersCount == 0) _lobbies.Remove(lobby.Id);
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult SetReady(ulong lobbyId, uint playerId, bool ready) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    player.Ready = ready;
    if (lobby.PlayersCount == lobby.MaxPlayers && lobby.PlayersCount >= LobbyRules.MIN_PLAYERS &&
        lobby.ReadyCount == lobby.PlayersCount)
      lobby.Starting = true;
    return LobbyActionResult.Ok;
  }
  public void RenamePlayerInLobbies(uint playerId, string name, List<LobbyData> updated) {
    foreach (var lobby in _lobbies.Values) {
      if (lobby[playerId] is not { } player) continue;
      player.Name = name;
      updated.Add(lobby);
    }
  }
  public void RemovePlayerFromAllLobbies(uint playerId, List<LobbyData> updated, List<ulong> deleted) {
    foreach (var lobby in _lobbies.Values.ToArray()) {
      if (lobby[playerId] is not { } player) continue;
      lobby.Players.Remove(player);
      if (lobby.PlayersCount == 0) {
        _lobbies.Remove(lobby.Id);
        deleted.Add(lobby.Id);
      }
      else {
        lobby.Starting = false;
        updated.Add(lobby);
      }
    }
  }
  public List<LobbyData> TakeStartingLobbies() {
    List<LobbyData> starting = [];
    foreach (var lobby in _lobbies.Values.Where(l => l.Starting).ToArray()) {
      lobby.Started = true;
      _lobbies.Remove(lobby.Id);
      starting.Add(lobby);
    }
    return starting;
  }
  private bool TryGetOpenLobby(ulong lobbyId, out LobbyData lobby, out LobbyActionResult error) {
    lobby = this[lobbyId]!;
    error = lobby == null ? LobbyActionResult.LobbyNotFound
      : lobby.Starting ? LobbyActionResult.LobbyAlreadyStarted : LobbyActionResult.Ok;
    return error == LobbyActionResult.Ok;
  }
  private bool TryGetOpenLobbyPlayer(ulong lobbyId, uint playerId, out LobbyData lobby,
    out LobbyPlayerData player, out LobbyActionResult error) {
    player = null!;
    if (!TryGetOpenLobby(lobbyId, out lobby, out error)) return false;
    player = lobby[playerId]!;
    if (player != null) return true;
    error = LobbyActionResult.NotInLobby;
    return false;
  }
}
