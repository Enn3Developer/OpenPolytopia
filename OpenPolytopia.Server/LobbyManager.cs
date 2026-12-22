namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Owns all the lobbies on the server.</summary>
public class LobbyManager {
  public const uint BOT_ID_BASE = 0x8000_0000u;

  private readonly Dictionary<ulong, LobbyData> _lobbies = new();
  private ulong _nextId;
  private uint _nextBotCounter;

  public static bool IsBotAccountId(uint accountId) => (accountId & BOT_ID_BASE) != 0;

  public static string BotDisplayName(byte difficulty) => difficulty switch {
    1 => "Bot (Easy)",
    2 => "Bot (Normal)",
    3 => "Bot (Hard)",
    4 => "Bot (Crazy)",
    _ => "Bot"
  };

  public ulong LastId => _nextId;
  public IReadOnlyCollection<LobbyData> Lobbies => _lobbies.Values;
  public int LobbiesCount => _lobbies.Count;
  public LobbyData? this[ulong id] => _lobbies.GetValueOrDefault(id);
  public bool IsPlayerInAnyLobby(uint playerId) => _lobbies.Values.Any(l => l[playerId] != null);
  public void RemoveLobby(ulong lobbyId) => _lobbies.Remove(lobbyId);

  public void Restore(ulong lastId, IEnumerable<LobbyData> lobbies) {
    _lobbies.Clear();
    _nextId = lastId;
    _nextBotCounter = 0;
    foreach (var lobby in lobbies) {
      if (lobby.Id == 0 || lobby.Id > lastId || !_lobbies.TryAdd(lobby.Id, lobby))
        throw new InvalidDataException("Invalid persisted lobby id");
      foreach (var p in lobby.Players) {
        if (IsBotAccountId(p.PlayerId)) {
          var num = p.PlayerId & ~BOT_ID_BASE;
          if (num > _nextBotCounter) _nextBotCounter = num;
        }
      }
    }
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
      return LobbyActionResult.TribeTaken;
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
  /// <summary>
  /// Changes the tribe of somebody already in the lobby. In a mirror match everybody plays what the host picks, so only
  /// the host has a say; where tribes are unique the new one has to be free.
  /// </summary>
  public LobbyActionResult SetTribe(ulong lobbyId, uint playerId, uint tribe) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    if (player.Tribe == tribe) return LobbyActionResult.Ok;
    switch (lobby.TribeDraftMode) {
      case 1 when lobby.Players.Any(p => p != player && p.Tribe == tribe):
        return LobbyActionResult.TribeTaken;
      case 2 when lobby.Players[0] != player:
        return LobbyActionResult.InvalidParameters;
      case 2:
        foreach (var other in lobby.Players) other.Tribe = tribe;
        return LobbyActionResult.Ok;
      default:
        player.Tribe = tribe;
        return LobbyActionResult.Ok;
    }
  }
  /// <summary>Takes a player out. The first in the list is the host, and a bot can't be one: the next person steps up.</summary>
  private static void RemovePlayer(LobbyData lobby, LobbyPlayerData player) {
    lobby.Players.Remove(player);
    var host = lobby.Players.FindIndex(p => !p.IsBot);
    if (host <= 0) return;
    var next = lobby.Players[host];
    lobby.Players.RemoveAt(host);
    lobby.Players.Insert(0, next);
  }
  public LobbyActionResult LeaveLobby(ulong lobbyId, uint playerId) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    RemovePlayer(lobby, player);
    if (lobby.PlayersCount == 0 || lobby.Players.All(p => p.IsBot)) _lobbies.Remove(lobby.Id);
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult AddBot(ulong lobbyId, uint requesterId, byte difficulty, uint tribe, byte teamId,
    IReadOnlyList<uint> validTribes, out uint botSlotId) {
    botSlotId = 0;
    if (difficulty is < 1 or > 4 || teamId > 4 || validTribes.Count == 0)
      return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby.Players.Count == 0 || lobby.Players[0].PlayerId != requesterId)
      return LobbyActionResult.InvalidParameters;
    if (lobby.PlayersCount >= lobby.MaxPlayers) return LobbyActionResult.LobbyFull;

    uint chosenTribe;
    if (lobby.TribeDraftMode == 2) {
      chosenTribe = lobby.Players[0].Tribe;
    }
    else if (lobby.TribeDraftMode == 1) {
      var taken = lobby.Players.Select(p => p.Tribe).ToHashSet();
      if (tribe == uint.MaxValue) {
        var available = validTribes.Where(t => !taken.Contains(t)).ToList();
        if (available.Count == 0) return LobbyActionResult.InvalidParameters;
        chosenTribe = available[Random.Shared.Next(available.Count)];
      }
      else {
        if (!validTribes.Contains(tribe) || taken.Contains(tribe))
          return LobbyActionResult.InvalidParameters;
        chosenTribe = tribe;
      }
    }
    else {
      if (tribe == uint.MaxValue) {
        chosenTribe = validTribes[Random.Shared.Next(validTribes.Count)];
      }
      else {
        if (!validTribes.Contains(tribe)) return LobbyActionResult.InvalidParameters;
        chosenTribe = tribe;
      }
    }

    uint slotId;
    do {
      _nextBotCounter = (_nextBotCounter + 1) & 0x7FFF_FFFFu;
      if (_nextBotCounter == 0) _nextBotCounter = 1;
      slotId = BOT_ID_BASE | _nextBotCounter;
    } while (lobby[slotId] != null);

    lobby.Players.Add(new LobbyPlayerData {
      PlayerId = slotId,
      Name = BotDisplayName(difficulty),
      Tribe = chosenTribe,
      Ready = true,
      TeamId = teamId,
      IsBot = true,
      BotDifficulty = difficulty
    });
    botSlotId = slotId;

    if (lobby.PlayersCount == lobby.MaxPlayers && lobby.PlayersCount >= LobbyRules.MIN_PLAYERS &&
        lobby.ReadyCount == lobby.PlayersCount)
      lobby.Starting = true;
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult RemoveBot(ulong lobbyId, uint requesterId, uint botSlotId) {
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby.Players.Count == 0 || lobby.Players[0].PlayerId != requesterId)
      return LobbyActionResult.InvalidParameters;
    if (lobby[botSlotId] is not { IsBot: true } bot)
      return LobbyActionResult.InvalidParameters;
    lobby.Players.Remove(bot);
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
      RemovePlayer(lobby, player);
      if (lobby.PlayersCount == 0 || lobby.Players.All(p => p.IsBot)) {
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
