namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Owns all the lobbies on the server.</summary>
public class LobbyManager {
  public const uint BOT_ID_BASE = 0x8000_0000u;
  private const byte UNIQUE_TRIBES = 1, MIRROR_MATCH = 2;

  /// <summary>Live matches need people: how long a table waits when all of them have left without a word.</summary>
  public static readonly TimeSpan PATIENCE_LIVE = TimeSpan.FromMinutes(5);
  /// <summary>Who plays one turn a day doesn't have to stay. Whoever hasn't looked in for this long has forgotten about it.</summary>
  public static readonly TimeSpan PATIENCE_DAILY = TimeSpan.FromDays(30);

  private readonly SavedRows<LobbyData> _lobbies = new();
  private uint _nextBotCounter;

  /// <summary>Whether an account is connected right now. With nobody to ask, everybody is.</summary>
  public Func<uint, bool> IsOnline { get; init; } = _ => true;
  /// <summary>Whether everybody is in the same room, where one person sets the table for all.</summary>
  public Func<bool> IsAtHome { get; init; } = () => false;
  /// <summary>Whether a match has already gone away with a name. Two with the same one would be hard to tell apart.</summary>
  public Func<string, bool> IsNameTaken { get; init; } = _ => false;

  public static bool IsBotAccountId(uint accountId) => (accountId & BOT_ID_BASE) != 0;

  public ulong LastId { get; private set; }
  public SavedRows<LobbyData> Rows => _lobbies;
  /// <summary>All the lobbies, to look at them. To change one, take it by its id: otherwise nobody saves it.</summary>
  public IReadOnlyCollection<LobbyData> Lobbies => _lobbies.Values;
  public int LobbiesCount => _lobbies.Values.Count;
  public LobbyData? this[ulong id] => _lobbies[id];

  /// <summary>Looks at who is there: it decides who the host is, and everybody else wants to know.</summary>
  public LobbyData Look(LobbyData lobby) {
    foreach (var player in lobby.Players) player.Online = player.IsBot || IsOnline(player.PlayerId);
    return lobby;
  }

  public void Restore(ulong lastId, IEnumerable<LobbyData> lobbies) {
    LastId = lastId;
    foreach (var lobby in lobbies) {
      if (lobby.Id == 0 || lobby.Id > lastId || !_lobbies.TryAdd(lobby.Id, lobby))
        throw new InvalidDataException("Invalid persisted lobby id");
      if (lobby.Name.Length == 0) lobby.Name = NewName();
      // Everybody at a table from before 0.5.0 gets some paint, too.
      Paints.Settle(lobby.Players);
      // Teams used to be only a number next to each player.
      if (lobby.Teams == 0 && lobby.Players.Any(p => p.TeamId > 0)) lobby.Teams = Math.Max((byte)2, lobby.Players.Max(p => p.TeamId));
      foreach (var p in lobby.Players) {
        if (IsBotAccountId(p.PlayerId)) {
          var num = p.PlayerId & ~BOT_ID_BASE;
          if (num > _nextBotCounter) _nextBotCounter = num;
        }
      }
    }
  }

  /// <summary>Goes back to what the database says.</summary>
  internal void Undo(ulong lastId, Func<string, LobbyData> read) {
    LastId = lastId;
    _lobbies.Undo(read);
  }

  /// <summary>An id for a match that nobody has to prepare.</summary>
  public ulong TakeId() => ++LastId;
  public string NewName() => TableNames.Draw(name => IsNameTaken(name) || _lobbies.Values.Any(lobby => lobby.Name == name));

  public LobbyActionResult CreateLobby(uint maxPlayers, uint worldSize, LobbyPlayerData creator,
    out LobbyData? lobby, uint timerMode = 1, uint gameMode = 0, uint mapType = 0,
    int mapSeed = 0, byte tribeDraftMode = 0, bool fogEnabled = true, bool allowSpectators = true,
    bool spectatorDelay = false, byte teams = 0, HouseRules house = HouseRules.None) {
    if (!house.IsValid() || !AreValidRules(maxPlayers, worldSize, timerMode, gameMode, mapType, tribeDraftMode, teams) || creator.TeamId > LobbyRules.MAX_TEAMS) {
      lobby = null;
      return LobbyActionResult.InvalidParameters;
    }
    lobby = new LobbyData {
      Id = ++LastId, Name = NewName(), MaxPlayers = maxPlayers, WorldSize = worldSize, Players = [creator],
      TimerMode = timerMode, GameMode = gameMode, MapType = mapType,
      MapSeed = mapSeed, TribeDraftMode = tribeDraftMode, FogEnabled = fogEnabled,
      AllowSpectators = allowSpectators, SpectatorDelay = spectatorDelay,
      // Whoever brings a team along wants to play in teams.
      Teams = teams > 0 || creator.TeamId == 0 ? teams : Math.Max((byte)2, creator.TeamId), House = house
    };
    creator.TeamId = TeamFor(lobby, creator.TeamId);
    Paints.Settle(lobby.Players);
    _lobbies.TryAdd(lobby.Id, lobby);
    return LobbyActionResult.Ok;
  }

  /// <summary>Only who sits in the same room can do without a clock: anywhere else somebody would go away, and nobody could go on.</summary>
  private bool AreValidRules(uint maxPlayers, uint worldSize, uint timerMode, uint gameMode, uint mapType, byte tribeDraftMode, byte teams) =>
    LobbyRules.IsValidLobby(maxPlayers, worldSize) && timerMode <= (uint)(IsAtHome() ? TurnTimerMode.None : TurnTimerMode.Daily) && gameMode <= 2 && Enum.IsDefined((MapType)mapType) && tribeDraftMode <= 2 && LobbyRules.IsValidTeams(teams);

  /// <summary>
  /// The host changes the rules. Whoever was ready was ready for another match, so they have to say it again; only the
  /// number of seats makes no difference to them.
  /// </summary>
  public LobbyActionResult Change(ChangeLobbyPacket rules, uint requesterId, IReadOnlyList<uint> validTribes) {
    if (!TryGetHostedLobby(rules.LobbyId, requesterId, out var lobby, out var error)) return error;
    if (LobbyRules.IsValidWorldSize(rules.WorldSize) && lobby.PlayersCount > Math.Min(rules.MaxPlayers, LobbyRules.MaxPlayersFor(rules.WorldSize)))
      return LobbyActionResult.NoRoom;
    if (!((HouseRules)rules.House).IsValid() || !AreValidRules(rules.MaxPlayers, rules.WorldSize, rules.TimerMode, rules.GameMode, rules.MapType, rules.TribeDraftMode, rules.Teams))
      return LobbyActionResult.InvalidParameters;
    if (rules.TribeDraftMode == UNIQUE_TRIBES && lobby.PlayersCount > validTribes.Count) return LobbyActionResult.NoRoom;

    var same = (lobby.WorldSize, lobby.TimerMode, lobby.GameMode, lobby.MapType, lobby.MapSeed, lobby.TribeDraftMode, lobby.FogEnabled, lobby.AllowSpectators, lobby.Teams, (uint)lobby.House) ==
               (rules.WorldSize, rules.TimerMode, rules.GameMode, rules.MapType, rules.MapSeed, rules.TribeDraftMode, rules.FogEnabled, rules.AllowSpectators, rules.Teams, rules.House);
    var (draft, teams) = (lobby.TribeDraftMode, lobby.Teams);
    (lobby.MaxPlayers, lobby.WorldSize, lobby.TimerMode, lobby.GameMode, lobby.MapType) = (rules.MaxPlayers, rules.WorldSize, rules.TimerMode, rules.GameMode, rules.MapType);
    (lobby.MapSeed, lobby.TribeDraftMode, lobby.FogEnabled, lobby.AllowSpectators, lobby.Teams) = (rules.MapSeed, rules.TribeDraftMode, rules.FogEnabled, rules.AllowSpectators, rules.Teams);
    lobby.House = (HouseRules)rules.House;
    if (draft != lobby.TribeDraftMode) SettleTribes(lobby, validTribes);
    if (teams != lobby.Teams)
      for (var i = 0; i < lobby.Players.Count; i++) lobby.Players[i].TeamId = lobby.Teams == 0 ? (byte)0 : (byte)((i % lobby.Teams) + 1);
    if (!same && !IsAtHome())
      foreach (var player in lobby.Players.Where(p => !p.IsBot)) player.Ready = false;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  /// <summary>Makes the tribes at the table agree with the draft. People keep theirs before bots, whoever sat down first before the others.</summary>
  private static void SettleTribes(LobbyData lobby, IReadOnlyList<uint> validTribes) {
    if (lobby.TribeDraftMode == MIRROR_MATCH) {
      var tribe = lobby.Host!.Tribe;
      foreach (var player in lobby.Players) player.Tribe = tribe;
    }
    if (lobby.TribeDraftMode != UNIQUE_TRIBES) return;
    var taken = new HashSet<uint>();
    foreach (var player in lobby.Players.OrderBy(p => p.IsBot).Where(p => !taken.Add(p.Tribe)).ToList()) {
      var free = validTribes.Where(t => !taken.Contains(t)).ToList();
      player.Tribe = free[Random.Shared.Next(free.Count)];
      taken.Add(player.Tribe);
    }
  }

  /// <summary>The host changes the team of anybody, and also the tribe and the difficulty of a bot. At home everybody tells the host what they want.</summary>
  public LobbyActionResult ChangeSeat(ChangeSeatPacket seat, uint requesterId, IReadOnlyList<uint> validTribes) {
    if (!TryGetHostedLobby(seat.LobbyId, requesterId, out var lobby, out var error)) return error;
    if (lobby[seat.PlayerId] is not { } player) return LobbyActionResult.NotInLobby;
    if (seat.TeamId > lobby.Teams) return LobbyActionResult.InvalidParameters;
    if (player.IsBot || (IsAtHome() && player != lobby.Host)) {
      if ((player.IsBot ? seat.BotDifficulty is < 1 or > 4 : seat.BotDifficulty != 0) || !validTribes.Contains(seat.Tribe)) return LobbyActionResult.InvalidParameters;
      if (seat.Tribe != player.Tribe) {
        if (lobby.TribeDraftMode == MIRROR_MATCH) return LobbyActionResult.InvalidParameters;
        if (lobby.TribeDraftMode == UNIQUE_TRIBES && lobby.Players.Any(p => p.Tribe == seat.Tribe)) return LobbyActionResult.TribeTaken;
      }
      (player.Tribe, player.BotDifficulty) = (seat.Tribe, seat.BotDifficulty);
    }
    player.TeamId = seat.TeamId;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  /// <summary>The host sends somebody away. Leaving the table is something else, and everybody does it for themselves.</summary>
  public LobbyActionResult EmptySeat(ulong lobbyId, uint requesterId, uint playerId) {
    if (!TryGetHostedLobby(lobbyId, requesterId, out var lobby, out var error)) return error;
    if (playerId == requesterId) return LobbyActionResult.InvalidParameters;
    if (lobby[playerId] is not { } player) return LobbyActionResult.NotInLobby;
    RemovePlayer(lobby, player);
    return LobbyActionResult.Ok;
  }

  /// <summary>If the table is full a bot stands up, the last one that came.</summary>
  public static void MakeRoom(LobbyData lobby) {
    if (!lobby.Starting && lobby.PlayersCount >= lobby.MaxPlayers && lobby.Players.LastOrDefault(p => p.IsBot) is { } bot) RemovePlayer(lobby, bot);
  }

  public LobbyActionResult RollName(ulong lobbyId, uint requesterId) {
    if (!TryGetHostedLobby(lobbyId, requesterId, out var lobby, out var error)) return error;
    lobby.Name = NewName();
    return LobbyActionResult.Ok;
  }

  /// <summary>The host starts the match with whoever is there, without waiting for the free seats.</summary>
  public LobbyActionResult Start(ulong lobbyId, uint requesterId) {
    if (!TryGetHostedLobby(lobbyId, requesterId, out var lobby, out var error)) return error;
    if (lobby.PlayersCount < LobbyRules.MIN_PLAYERS) return LobbyActionResult.NotEnoughPlayers;
    if (lobby.Players.Any(p => !p.Ready && p.PlayerId != requesterId)) return LobbyActionResult.NotEverybodyReady;
    if (lobby.IsOneTeam) return LobbyActionResult.OneTeam;
    lobby[requesterId]!.Ready = true;
    lobby.MaxPlayers = lobby.PlayersCount;
    lobby.Starting = true;
    return LobbyActionResult.Ok;
  }

  /// <summary>A full table where everybody is ready, the host too, waits for nobody.</summary>
  private static void StartIfReady(LobbyData lobby) {
    if (lobby.PlayersCount == lobby.MaxPlayers && lobby.PlayersCount >= LobbyRules.MIN_PLAYERS && lobby.ReadyCount == lobby.PlayersCount && !lobby.IsOneTeam)
      lobby.Starting = true;
  }

  /// <summary>
  /// The team that somebody has asked for, or else the one with the fewest people. How many there are is a rule of the table: where
  /// everybody plays alone nobody brings one along, and the others couldn't see it either.
  /// </summary>
  private static byte TeamFor(LobbyData lobby, byte wanted) {
    if (lobby.Teams == 0) return 0;
    if (wanted > 0 && wanted <= lobby.Teams) return wanted;
    return (byte)Enumerable.Range(1, lobby.Teams).MinBy(team => lobby.Players.Count(p => p.TeamId == team));
  }

  /// <summary>
  /// Clears away the tables that everybody has left without a word, and returns which ones they were. There is only room for so many:
  /// without this, one day nobody could set a new one.
  /// </summary>
  public List<ulong> RemoveAbandoned(DateTimeOffset now) {
    List<ulong> gone = [];
    foreach (var lobby in _lobbies.Values) {
      var isEmpty = !lobby.Starting && !lobby.Players.Any(p => !p.IsBot && IsOnline(p.PlayerId));
      if (isEmpty && lobby.EmptySince is { } since) {
        if (now - since >= (lobby.TimerMode == (uint)TurnTimerMode.Live ? PATIENCE_LIVE : PATIENCE_DAILY)) gone.Add(lobby.Id);
      }
      else if (isEmpty != (lobby.EmptySince != null)) _lobbies[lobby.Id]!.EmptySince = isEmpty ? now : null;
    }
    foreach (var id in gone) _lobbies.Remove(id);
    return gone;
  }

  public LobbyActionResult JoinLobby(ulong lobbyId, LobbyPlayerData player) {
    if (player.TeamId > LobbyRules.MAX_TEAMS) return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby[player.PlayerId] != null) return LobbyActionResult.AlreadyJoinedLobby;
    if (lobby.PlayersCount >= lobby.MaxPlayers) return LobbyActionResult.LobbyFull;
    if (lobby.TribeDraftMode == UNIQUE_TRIBES && lobby.Players.Any(p => p.Tribe == player.Tribe))
      return LobbyActionResult.TribeTaken;
    if (lobby.TribeDraftMode == MIRROR_MATCH && lobby.Players.Count > 0)
      player.Tribe = lobby.Players[0].Tribe;
    player.TeamId = TeamFor(lobby, player.TeamId);
    player.Online = true;
    lobby.Players.Add(player);
    Paints.Settle(lobby.Players);
    return LobbyActionResult.Ok;
  }

  /// <summary>
  /// Changes the pot of paint of somebody at a table: everybody does it for themselves, and the host for the bots, or for everybody at home. People
  /// can't take it from each other, but a bot looks for another one.
  /// </summary>
  public LobbyActionResult SetPaint(ulong lobbyId, uint requesterId, uint playerId, byte paint) {
    if (paint is 0 or > Paints.COUNT) return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    if (playerId != requesterId && (lobby.Host?.PlayerId != requesterId || !(player.IsBot || IsAtHome()))) return LobbyActionResult.NotHost;
    if (lobby.Players.Any(other => other != player && (!other.IsBot || player.IsBot) && Paints.AreAlike(other.Paint, paint))) return LobbyActionResult.PaintTaken;
    player.Paint = paint;
    // Whoever has just chosen comes first, even before the people who sat down earlier: none of them has anything like it.
    Paints.Settle(lobby.Players);
    return LobbyActionResult.Ok;
  }

  /// <summary>
  /// Somebody has painted their set again. Where they sit they get their new favorite, if nobody has taken it in the meantime; as long as it's
  /// still the old one, what they have chosen for a table stays. Returns the tables that look different now.
  /// </summary>
  public List<LobbyData> Repaint(uint playerId, Kit kit) {
    var tables = _lobbies.Take(lobby => lobby[playerId] != null && !lobby.Starting);
    foreach (var lobby in tables) {
      var player = lobby[playerId]!;
      var isNewFavorite = kit.Paint != 0 && kit.Paint != player.Kit.Paint;
      player.Kit = kit;
      if (isNewFavorite && !lobby.Players.Any(other => other != player && !other.IsBot && Paints.AreAlike(other.Paint, kit.Paint))) player.Paint = kit.Paint;
      Paints.Settle(lobby.Players);
    }
    return tables;
  }
  /// <summary>The tribe that somebody has asked for if they can have it, or else one that nobody at the table plays.</summary>
  public uint FreeTribe(LobbyData lobby, uint wanted, IReadOnlyList<uint> validTribes) {
    var free = validTribes.Where(tribe => lobby.Players.All(p => p.Tribe != tribe)).ToList();
    if (validTribes.Contains(wanted) && (lobby.TribeDraftMode != UNIQUE_TRIBES || free.Contains(wanted))) return wanted;
    return free.Count > 0 ? free[Random.Shared.Next(free.Count)] : validTribes[Random.Shared.Next(validTribes.Count)];
  }

  public LobbyActionResult SetTeam(ulong lobbyId, uint playerId, byte teamId) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    if (teamId > lobby.Teams) return LobbyActionResult.InvalidParameters;
    player.TeamId = teamId;
    StartIfReady(lobby);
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
      case UNIQUE_TRIBES when lobby.Players.Any(p => p != player && p.Tribe == tribe):
        return LobbyActionResult.TribeTaken;
      case MIRROR_MATCH when lobby.Host != player:
        return LobbyActionResult.InvalidParameters;
      case MIRROR_MATCH:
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
    // At home the friends at a table are only there because of the host: they can't stay alone.
    var isLast = IsAtHome() && lobby.Host == player;
    RemovePlayer(lobby, player);
    if (isLast || lobby.PlayersCount == 0 || lobby.Players.All(p => p.IsBot)) _lobbies.Remove(lobby.Id);
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult AddBot(ulong lobbyId, uint requesterId, byte difficulty, uint tribe, byte teamId,
    IReadOnlyList<uint> validTribes, out uint botSlotId) {
    botSlotId = 0;
    if (difficulty is < 1 or > 4 || teamId > LobbyRules.MAX_TEAMS || validTribes.Count == 0)
      return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby.Host?.PlayerId != requesterId) return LobbyActionResult.InvalidParameters;
    if (lobby.PlayersCount >= lobby.MaxPlayers) return LobbyActionResult.LobbyFull;

    uint chosenTribe;
    if (lobby.TribeDraftMode == MIRROR_MATCH) {
      chosenTribe = lobby.Players[0].Tribe;
    }
    else if (lobby.TribeDraftMode == UNIQUE_TRIBES) {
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
      Name = BotCast.Invite(name => lobby.Players.Any(p => p.Name == name)),
      Tribe = chosenTribe,
      Ready = true,
      IsBot = true,
      BotDifficulty = difficulty,
      TeamId = TeamFor(lobby, teamId),
      Online = true
    });
    lobby[slotId]!.Kit = BotCast.KitOf(lobby[slotId]!.Name);
    Paints.Settle(lobby.Players);
    botSlotId = slotId;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult RemoveBot(ulong lobbyId, uint requesterId, uint botSlotId) {
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby.Host?.PlayerId != requesterId) return LobbyActionResult.InvalidParameters;
    if (lobby[botSlotId] is not { IsBot: true } bot)
      return LobbyActionResult.InvalidParameters;
    lobby.Players.Remove(bot);
    return LobbyActionResult.Ok;
  }
  public LobbyActionResult SetReady(ulong lobbyId, uint playerId, bool ready) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    player.Ready = ready;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }
  public void RenamePlayerInLobbies(uint playerId, string name, List<LobbyData> updated) {
    foreach (var lobby in _lobbies.Take(lobby => lobby[playerId] != null)) {
      lobby[playerId]!.Name = name;
      updated.Add(lobby);
    }
  }
  /// <summary>Takes a table away because its match begins.</summary>
  public LobbyData Begin(ulong lobbyId) {
    var lobby = this[lobbyId]!;
    lobby.Started = true;
    _lobbies.Remove(lobbyId);
    return lobby;
  }

  /// <summary>
  /// The match of a table can't begin after all. Its people have to say again that they are ready, maybe for other rules; at home nobody
  /// has to ask them.
  /// </summary>
  public LobbyData CallOff(ulong lobbyId) {
    var lobby = this[lobbyId]!;
    lobby.Starting = false;
    if (!IsAtHome()) foreach (var player in lobby.Players.Where(player => !player.IsBot)) player.Ready = false;
    return lobby;
  }
  private bool TryGetOpenLobby(ulong lobbyId, out LobbyData lobby, out LobbyActionResult error) {
    lobby = this[lobbyId]!;
    error = lobby == null ? LobbyActionResult.LobbyNotFound
      : lobby.Starting ? LobbyActionResult.LobbyAlreadyStarted : LobbyActionResult.Ok;
    if (lobby != null) Look(lobby);
    return error == LobbyActionResult.Ok;
  }
  private bool TryGetHostedLobby(ulong lobbyId, uint requesterId, out LobbyData lobby, out LobbyActionResult error) {
    if (!TryGetOpenLobby(lobbyId, out lobby, out error)) return false;
    if (lobby.Host?.PlayerId == requesterId) return true;
    error = LobbyActionResult.NotHost;
    return false;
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
