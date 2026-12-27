namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The tables where people agree on a match: who may sit down, who decides about what, and when it's time to begin.</summary>
public class LobbyManager {
  public const uint BOT_ID_BASE = 0x8000_0000u;
  /// <summary>What somebody asks for who doesn't mind which tribe a bot plays.</summary>
  private const uint ANY_TRIBE = uint.MaxValue;
  private const byte MOST_DIFFICULT = 4;
  /// <summary>How many matches somebody can play at the same time. With more of them they would only be collecting.</summary>
  private const int MOST_MATCHES_EACH = 50;
  /// <summary>How many tables there is room for, and how many of them somebody can have for themselves.</summary>
  private const int MOST_TABLES = 1000, MOST_TABLES_EACH = 10;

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
  /// <summary>Hears about a table that has had to make room for another one.</summary>
  public Action<LobbyData>? OnCleared { get; init; }
  /// <summary>How many matches an account is playing. With nobody to ask, none.</summary>
  public Func<uint, int> MatchesOf { get; init; } = _ => 0;
  /// <summary>The tribes that there are to choose from.</summary>
  public IReadOnlyList<uint> Tribes { get; init; } = [.. GameData.Current.Tribes.Types.Select(tribe => (uint)tribe).Order()];

  public ulong LastId { get; private set; }
  public SavedRows<LobbyData> Rows => _lobbies;
  /// <summary>All the lobbies, to look at them. To change one, take it by its id: otherwise nobody saves it.</summary>
  public IReadOnlyCollection<LobbyData> Lobbies => _lobbies.Values;
  public int LobbiesCount => _lobbies.Values.Count;
  public LobbyData? this[ulong id] => _lobbies[id];

  public static bool IsBotAccountId(uint accountId) => (accountId & BOT_ID_BASE) != 0;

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
      foreach (var bot in lobby.Players.Where(p => IsBotAccountId(p.PlayerId)))
        _nextBotCounter = Math.Max(_nextBotCounter, bot.PlayerId & ~BOT_ID_BASE);
    }
  }

  /// <summary>Goes back to what the database says.</summary>
  internal void Undo(ulong lastId, Func<string, LobbyData> read) {
    LastId = lastId;
    _lobbies.Undo((_, row) => read(row));
  }

  /// <summary>An id for a match that nobody has to prepare.</summary>
  public ulong TakeId() => ++LastId;
  public string NewName() => TableNames.Draw(name => IsNameTaken(name) || _lobbies.Values.Any(lobby => lobby.Name == name));

  /// <summary>
  /// The tables for somebody who is looking for one: all of them, unless there are more than anybody would read. Then first their own, and
  /// those where somebody is waiting, the newest before the others.
  /// </summary>
  public IEnumerable<LobbyData> FindFor(uint account, int most) => LobbiesCount <= most ? Lobbies : Lobbies
    .OrderByDescending(table => table[account] != null).ThenByDescending(table => table.EmptySince == null)
    .ThenByDescending(table => table.Id).Take(most);

  /// <summary>
  /// Whether there is room for another table. If there isn't, the one goes away where nobody has been for the longest time.
  /// </summary>
  private bool MakeRoom() {
    if (LobbiesCount < MOST_TABLES) return true;
    if (Lobbies.Where(table => table is { EmptySince: not null, Starting: false }).MinBy(table => table.EmptySince) is not { } loneliest) return false;
    _lobbies.Remove(loneliest.Id);
    OnCleared?.Invoke(loneliest);
    return true;
  }

  // The table itself -------------------------------------------------------------------------------------------------

  public LobbyActionResult Create(TableRules rules, LobbyPlayerData creator, out LobbyData? lobby) {
    lobby = null;
    if (!rules.IsValid(IsAtHome()) || !IsValid(creator)) return LobbyActionResult.InvalidParameters;
    var theirs = _lobbies.Values.Count(table => table.Players.FirstOrDefault()?.PlayerId == creator.PlayerId);
    if (theirs >= MOST_TABLES_EACH || PlaysTooMuch(creator) || !MakeRoom()) return LobbyActionResult.TooManyLobbies;
    // Whoever brings a team along wants to play in teams.
    if (rules.Teams == 0 && creator.TeamId > 0) rules = rules with { Teams = Math.Max((byte)2, creator.TeamId) };
    lobby = new LobbyData { Id = ++LastId, Name = NewName(), Rules = rules, Players = [creator] };
    creator.TeamId = TeamFor(lobby, creator.TeamId);
    Paints.Settle(lobby.Players);
    _lobbies.TryAdd(lobby.Id, lobby);
    return LobbyActionResult.Ok;
  }

  /// <summary>
  /// The host changes the rules. Whoever was ready was ready for another match, so they have to say it again; only the number of seats
  /// makes no difference to them.
  /// </summary>
  public LobbyActionResult Change(ChangeLobbyPacket change, uint requesterId) {
    if (!TryGetHostedLobby(change.LobbyId, requesterId, out var lobby, out var error)) return error;
    // Nobody can choose this one, so nobody has chosen to take it back either.
    var (before, rules) = (lobby.Rules, change.Rules with { DelaysSpectators = lobby.SpectatorDelay });
    if (LobbyRules.IsValidWorldSize(rules.WorldSize) &&
        lobby.PlayersCount > Math.Min(rules.MaxPlayers, LobbyRules.MaxPlayersFor(rules.WorldSize)))
      return LobbyActionResult.NoRoom;
    if (!rules.IsValid(IsAtHome())) return LobbyActionResult.InvalidParameters;
    if (rules.Draft == TribeDraft.Unique && lobby.PlayersCount > Tribes.Count) return LobbyActionResult.NoRoom;

    lobby.Rules = rules;
    if (rules.Draft != before.Draft) SettleTribes(lobby);
    if (rules.Teams != before.Teams) SettleTeams(lobby);
    if (rules != before with { MaxPlayers = rules.MaxPlayers } && !IsAtHome()) AskAgain(lobby);
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  /// <summary>Makes the tribes at the table agree with the draft. People keep theirs before bots, whoever sat down first before the others.</summary>
  private void SettleTribes(LobbyData lobby) {
    if (lobby.Rules.Draft == TribeDraft.Mirror) {
      var tribe = lobby.Host!.Tribe;
      foreach (var player in lobby.Players) player.Tribe = tribe;
    }
    if (lobby.Rules.Draft != TribeDraft.Unique) return;
    var taken = new HashSet<uint>();
    foreach (var player in lobby.Players.OrderBy(p => p.IsBot).Where(p => !taken.Add(p.Tribe)).ToList()) {
      player.Tribe = AnyOf([.. Tribes.Where(tribe => !taken.Contains(tribe))]);
      taken.Add(player.Tribe);
    }
  }

  private static void SettleTeams(LobbyData lobby) {
    for (var i = 0; i < lobby.Players.Count; i++) lobby.Players[i].TeamId = lobby.Teams == 0 ? (byte)0 : (byte)((i % lobby.Teams) + 1);
  }

  private static void AskAgain(LobbyData lobby) {
    foreach (var player in lobby.Players.Where(player => !player.IsBot)) player.Ready = false;
  }

  private bool IsValid(LobbyPlayerData player) => Tribes.Contains(player.Tribe) && player.TeamId <= LobbyRules.MAX_TEAMS;
  private bool PlaysTooMuch(LobbyPlayerData player) => !IsAtHome() && MatchesOf(player.PlayerId) >= MOST_MATCHES_EACH;
  private static uint AnyOf(IReadOnlyList<uint> tribes) => tribes[Random.Shared.Next(tribes.Count)];

  public LobbyActionResult RollName(ulong lobbyId, uint requesterId) {
    if (!TryGetHostedLobby(lobbyId, requesterId, out var lobby, out var error)) return error;
    lobby.Name = NewName();
    return LobbyActionResult.Ok;
  }

  /// <summary>
  /// Clears away the tables that everybody has left without a word, and returns which ones they were.
  /// </summary>
  public List<LobbyData> RemoveAbandoned(DateTimeOffset now) {
    List<LobbyData> gone = [];
    foreach (var lobby in _lobbies.Values) {
      var isEmpty = !lobby.Starting && !lobby.Players.Any(p => !p.IsBot && IsOnline(p.PlayerId));
      if (isEmpty && lobby.EmptySince is { } since) {
        if (now - since >= (lobby.Rules.Timer == TurnTimerMode.Live ? PATIENCE_LIVE : PATIENCE_DAILY)) gone.Add(lobby);
      }
      else if (isEmpty != (lobby.EmptySince != null)) _lobbies[lobby.Id]!.EmptySince = isEmpty ? now : null;
    }
    foreach (var table in gone) _lobbies.Remove(table.Id);
    return gone;
  }

  // The match begins -------------------------------------------------------------------------------------------------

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
    var isFull = lobby.PlayersCount == lobby.MaxPlayers && lobby.PlayersCount >= LobbyRules.MIN_PLAYERS;
    if (isFull && lobby.ReadyCount == lobby.PlayersCount && !lobby.IsOneTeam) lobby.Starting = true;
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
    if (!IsAtHome()) AskAgain(lobby);
    return lobby;
  }

  // Who sits at it ---------------------------------------------------------------------------------------------------

  public LobbyActionResult JoinLobby(ulong lobbyId, LobbyPlayerData player) {
    if (!IsValid(player)) return LobbyActionResult.InvalidParameters;
    if (PlaysTooMuch(player)) return LobbyActionResult.TooManyLobbies;
    if (!TryGetOpenLobby(lobbyId, out var lobby, out var error)) return error;
    if (lobby[player.PlayerId] != null) return LobbyActionResult.AlreadyJoinedLobby;
    if (lobby.PlayersCount >= lobby.MaxPlayers) return LobbyActionResult.LobbyFull;
    if (lobby.Rules.Draft == TribeDraft.Unique && lobby.Players.Any(p => p.Tribe == player.Tribe)) return LobbyActionResult.TribeTaken;
    if (lobby.Rules.Draft == TribeDraft.Mirror && lobby.Players.Count > 0) player.Tribe = lobby.Players[0].Tribe;
    player.TeamId = TeamFor(lobby, player.TeamId);
    player.Online = true;
    lobby.Players.Add(player);
    Paints.Settle(lobby.Players);
    return LobbyActionResult.Ok;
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

  public LobbyActionResult LeaveLobby(ulong lobbyId, uint playerId) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    // At home the friends at a table are only there because of the host: they can't stay alone.
    var isLast = IsAtHome() && lobby.Host == player;
    RemovePlayer(lobby, player);
    if (isLast || lobby.Players.All(p => p.IsBot)) _lobbies.Remove(lobby.Id);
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
    if (!lobby.Starting && lobby.PlayersCount >= lobby.MaxPlayers && lobby.Players.LastOrDefault(p => p.IsBot) is { } bot)
      RemovePlayer(lobby, bot);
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

  /// <summary>
  /// The host changes the team of anybody, and also the tribe and the difficulty of a bot. At home everybody tells the host what they want.
  /// </summary>
  public LobbyActionResult ChangeSeat(ChangeSeatPacket seat, uint requesterId) {
    if (!TryGetHostedLobby(seat.LobbyId, requesterId, out var lobby, out var error)) return error;
    if (lobby[seat.PlayerId] is not { } player) return LobbyActionResult.NotInLobby;
    if (seat.TeamId > lobby.Teams) return LobbyActionResult.InvalidParameters;
    if (player.IsBot || (IsAtHome() && player != lobby.Host)) {
      if ((player.IsBot ? seat.BotDifficulty is < 1 or > MOST_DIFFICULT : seat.BotDifficulty != 0) || !Tribes.Contains(seat.Tribe))
        return LobbyActionResult.InvalidParameters;
      if (seat.Tribe != player.Tribe) {
        if (lobby.Rules.Draft == TribeDraft.Mirror) return LobbyActionResult.InvalidParameters;
        if (lobby.Rules.Draft == TribeDraft.Unique && lobby.Players.Any(p => p.Tribe == seat.Tribe)) return LobbyActionResult.TribeTaken;
      }
      (player.Tribe, player.BotDifficulty) = (seat.Tribe, seat.BotDifficulty);
    }
    player.TeamId = seat.TeamId;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  public LobbyActionResult SetReady(ulong lobbyId, uint playerId, bool ready) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    player.Ready = ready;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  public LobbyActionResult SetTeam(ulong lobbyId, uint playerId, byte teamId) {
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    if (teamId > lobby.Teams) return LobbyActionResult.InvalidParameters;
    player.TeamId = teamId;
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  /// <summary>
  /// Changes the tribe of somebody already in the lobby. In a mirror match everybody plays what the host picks, so only the host has a say;
  /// where tribes are unique the new one has to be free.
  /// </summary>
  public LobbyActionResult SetTribe(ulong lobbyId, uint playerId, uint tribe) {
    if (!Tribes.Contains(tribe)) return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    if (player.Tribe == tribe) return LobbyActionResult.Ok;
    if (lobby.Rules.Draft == TribeDraft.Unique && lobby.Players.Any(p => p.Tribe == tribe)) return LobbyActionResult.TribeTaken;
    if (lobby.Rules.Draft == TribeDraft.Mirror && lobby.Host != player) return LobbyActionResult.InvalidParameters;
    foreach (var other in lobby.Rules.Draft == TribeDraft.Mirror ? lobby.Players : [player]) other.Tribe = tribe;
    return LobbyActionResult.Ok;
  }

  /// <summary>The tribe that somebody has asked for if they can have it, or else one that nobody at the table plays.</summary>
  public uint FreeTribe(LobbyData lobby, uint wanted) {
    var free = Tribes.Where(tribe => lobby.Players.All(p => p.Tribe != tribe)).ToList();
    if (Tribes.Contains(wanted) && (lobby.Rules.Draft != TribeDraft.Unique || free.Contains(wanted))) return wanted;
    return AnyOf(free.Count > 0 ? free : Tribes);
  }

  /// <summary>
  /// Changes the pot of paint of somebody at a table: everybody does it for themselves, and the host for the bots, or for everybody at
  /// home. People can't take it from each other, but a bot looks for another one.
  /// </summary>
  public LobbyActionResult SetPaint(ulong lobbyId, uint requesterId, uint playerId, byte paint) {
    if (paint is 0 or > Paints.COUNT) return LobbyActionResult.InvalidParameters;
    if (!TryGetOpenLobbyPlayer(lobbyId, playerId, out var lobby, out var player, out var error)) return error;
    if (playerId != requesterId && (lobby.Host?.PlayerId != requesterId || !(player.IsBot || IsAtHome()))) return LobbyActionResult.NotHost;
    if (lobby.Players.Any(other => other != player && (!other.IsBot || player.IsBot) && Paints.AreAlike(other.Paint, paint)))
      return LobbyActionResult.PaintTaken;
    player.Paint = paint;
    // Whoever has just chosen comes first, even before the people who sat down earlier: none of them has anything like it.
    Paints.Settle(lobby.Players);
    return LobbyActionResult.Ok;
  }

  /// <summary>
  /// Somebody has painted their set again. Where they sit they get their new favorite, if nobody has taken it in the meantime; as long as
  /// it's still the old one, what they have chosen for a table stays. Returns the tables that look different now.
  /// </summary>
  public List<LobbyData> Repaint(uint playerId, Kit kit) {
    var tables = _lobbies.Take(lobby => lobby[playerId] != null && !lobby.Starting);
    foreach (var lobby in tables) {
      var player = lobby[playerId]!;
      var isNewFavorite = kit.Paint != 0 && kit.Paint != player.Kit.Paint;
      player.Kit = kit;
      if (isNewFavorite && !lobby.Players.Any(other => other != player && !other.IsBot && Paints.AreAlike(other.Paint, kit.Paint)))
        player.Paint = kit.Paint;
      Paints.Settle(lobby.Players);
    }
    return tables;
  }

  /// <summary>Somebody has another name. Returns the tables where they sit.</summary>
  public List<LobbyData> Rename(uint playerId, string name) {
    var tables = _lobbies.Take(lobby => lobby[playerId] != null);
    foreach (var lobby in tables) lobby[playerId]!.Name = name;
    return tables;
  }

  // Bots -------------------------------------------------------------------------------------------------------------

  /// <summary>The host calls a bot to the table.</summary>
  public LobbyActionResult AddBot(AddBotPacket wish, uint requesterId, out uint botSlotId) {
    botSlotId = 0;
    if (wish.Difficulty is < 1 or > MOST_DIFFICULT || wish.TeamId > LobbyRules.MAX_TEAMS) return LobbyActionResult.InvalidParameters;
    if (!TryGetHostedLobby(wish.LobbyId, requesterId, out var lobby, out var error)) return error;
    if (lobby.PlayersCount >= lobby.MaxPlayers) return LobbyActionResult.LobbyFull;
    var tribes = lobby.Rules.Draft switch {
      TribeDraft.Mirror => [lobby.Players[0].Tribe],
      TribeDraft.Unique => Tribes.Where(tribe => lobby.Players.All(p => p.Tribe != tribe)).ToList(),
      _ => Tribes
    };
    var isPicky = wish.Tribe != ANY_TRIBE && lobby.Rules.Draft != TribeDraft.Mirror;
    if (tribes.Count == 0 || (isPicky && !tribes.Contains(wish.Tribe))) return LobbyActionResult.InvalidParameters;

    do _nextBotCounter = (_nextBotCounter + 1) & ~BOT_ID_BASE;
    while (_nextBotCounter == 0 || lobby[BOT_ID_BASE | _nextBotCounter] != null);
    botSlotId = BOT_ID_BASE | _nextBotCounter;
    var name = BotCast.Invite(name => lobby.Players.Any(p => p.Name == name));
    lobby.Players.Add(new LobbyPlayerData {
      PlayerId = botSlotId, Name = name, Tribe = isPicky ? wish.Tribe : AnyOf(tribes), Ready = true, IsBot = true,
      BotDifficulty = wish.Difficulty, TeamId = TeamFor(lobby, wish.TeamId), Online = true, Kit = BotCast.KitOf(name)
    });
    Paints.Settle(lobby.Players);
    StartIfReady(lobby);
    return LobbyActionResult.Ok;
  }

  public LobbyActionResult RemoveBot(ulong lobbyId, uint requesterId, uint botSlotId) {
    if (!TryGetHostedLobby(lobbyId, requesterId, out var lobby, out var error)) return error;
    if (lobby[botSlotId] is not { IsBot: true } bot) return LobbyActionResult.InvalidParameters;
    lobby.Players.Remove(bot);
    return LobbyActionResult.Ok;
  }

  // Who may do what --------------------------------------------------------------------------------------------------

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

  private bool TryGetOpenLobbyPlayer(ulong lobbyId, uint playerId, out LobbyData lobby, out LobbyPlayerData player,
    out LobbyActionResult error) {
    player = null!;
    if (!TryGetOpenLobby(lobbyId, out lobby, out error)) return false;
    player = lobby[playerId]!;
    if (player != null) return true;
    error = LobbyActionResult.NotInLobby;
    return false;
  }
}
