namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Somebody who plays in a match, as the others know them.</summary>
/// <param name="Account">Whose place it is.</param>
/// <param name="Name">What they are called.</param>
/// <param name="Paint">What their pieces are painted with; 0 in the matches from before 0.5.0.</param>
/// <param name="Kit">What their whole set looks like.</param>
public sealed record Seat(uint Account, string Name, byte Paint = 0, Kit Kit = default);

/// <summary>Who is looking at a match.</summary>
/// <param name="Players">The players and their connections.</param>
/// <param name="Spectators">The connections of those who only watch.</param>
internal sealed record Audience(IReadOnlyList<KeyValuePair<int, uint>> Players, IReadOnlyList<uint> Spectators) {
  public static readonly Audience Nobody = new([], []);
}

/// <summary>
/// A match on the server: the <see cref="OpenPolytopia.Common.Gameplay.Game"/> itself, who sits around it, who is looking, and what each of
/// them gets to see.
/// </summary>
public sealed class GameSession {
  private readonly Dictionary<int, Seat> _seats;
  /// <summary>What people call their cities, by tile.</summary>
  private readonly Dictionary<uint, string> _cityNames;
  private readonly Dictionary<int, uint> _connections = [];
  /// <summary>Who isn't looking, and what they will want to know.</summary>
  private readonly Dictionary<int, Absence> _absences = [];
  /// <summary>Ducks that everybody has thrown. Not even a restart of the server is a reason to write them down.</summary>
  private readonly Dictionary<int, int> _ducks = [];
  private readonly Gallery _gallery = new();
  private readonly BoardMemory _memory;
  private readonly Dictionary<int, Eyes> _eyes;
  private readonly Scribe _scribe;
  /// <summary>Who has sent out an explorer in the last update; 0 for nobody.</summary>
  private int _explorer;

  public ulong Id { get; }
  /// <summary>The one of the table where it was prepared.</summary>
  public string Name { get; init; } = "";
  /// <summary>The day it's the match of, if it is one of those.</summary>
  public int? Day { get; init; }
  public Game Game { get; }
  public TurnClock? Clock { get; init; }
  /// <summary>What the bots have to say. It's only kept in memory: after a restart they may tell the same joke again.</summary>
  public BotTalk Talk { get; private set; } = new();

  /// <summary>
  /// Everything that can be seen of a match has to be here from the beginning: the first picture for those who watch it with a delay is
  /// taken before anybody else gets hold of it.
  /// </summary>
  internal GameSession(ulong id, Game game, Dictionary<int, Seat> seats, Dictionary<uint, string>? cityNames = null) {
    (Id, Game, _seats, _cityNames) = (id, game, seats, cityNames ?? []);
    _memory = new BoardMemory(game);
    _eyes = game.Players.ToDictionary(player => player.Id, player => new Eyes(game, player.Id, _memory));
    _scribe = new Scribe(game, WholeBoard());
    TakePicture();
  }

  // Who plays --------------------------------------------------------------------------------------------------------

  /// <summary>Everybody who plays, by their number in the match.</summary>
  public IReadOnlyDictionary<int, Seat> Seats => _seats;
  /// <summary>Who somebody is. In a match that nobody has prepared at a table they don't even have a name.</summary>
  public Seat SeatOf(int player) => _seats.GetValueOrDefault(player) ?? new Seat(0, "");
  /// <summary>Which player somebody is; 0 if they don't play here.</summary>
  public int PlayerIdOfAccount(uint account) => _seats.FirstOrDefault(seat => seat.Value.Account == account).Key;
  public bool HasPeopleBesides(int player) => Game.Players.Any(other => other is { Alive: true, BotDifficulty: 0 } && other.Id != player);
  /// <summary>Whether there is still a person in the match, and not only bots.</summary>
  public bool IsAnybodyLeft => HasPeopleBesides(0);

  internal void Rename(uint account, string name) => Change(account, seat => seat with { Name = name });
  internal void SetKit(uint account, Kit kit) => Change(account, seat => seat with { Kit = kit });
  private void Change(uint account, Func<Seat, Seat> change) {
    var player = PlayerIdOfAccount(account);
    _seats[player] = change(_seats[player]);
  }

  public void CountDuck(int player) => _ducks[player] = DucksOf(player) + 1;
  public int DucksOf(int player) => _ducks.GetValueOrDefault(player);

  // Who is looking ---------------------------------------------------------------------------------------------------

  /// <summary>Where it's written down who is looking at which match. Nobody does that for a match that isn't on the server.</summary>
  internal MatchIndex? Viewers { get; set; }
  /// <summary>The players who have the match in front of them, and their connections.</summary>
  public IReadOnlyDictionary<int, uint> Connections => _connections;
  public IEnumerable<uint> ConnectionIds => _connections.Values;
  public IReadOnlyCollection<uint> SpectatorConnections => _gallery.Connections;
  /// <summary>Everybody who sees the match as it is right now.</summary>
  public IEnumerable<uint> LiveAudience => IsSpectatorDelayed ? ConnectionIds : ConnectionIds.Concat(SpectatorConnections);
  public bool IsWatched => _connections.Count > 0 || SpectatorConnections.Count > 0;
  /// <summary>The players who are not looking.</summary>
  public int[] Absent => [.. _absences.Keys];

  public IEnumerable<uint> ConnectionsOf(Func<int, bool> isOne) =>
    _connections.Where(online => isOne(online.Key)).Select(online => online.Value);
  /// <summary>Which player is at a connection; 0 for nobody.</summary>
  public int PlayerIdOf(uint connection) => _connections.FirstOrDefault(online => online.Value == connection).Key;
  public bool IsSpectator(uint connection) => _gallery.Has(connection);
  public bool AddSpectator(uint connection) {
    Viewers?.Add(connection, Id);
    return _gallery.Add(connection);
  }
  public bool RemoveSpectator(uint connection) {
    if (!_gallery.Remove(connection)) return false;
    Viewers?.Remove(connection, Id);
    return true;
  }

  /// <summary>Puts a player in front of the match, and returns what they have missed since they looked at it last.</summary>
  internal Absence? Join(int player, uint connection) {
    if (PlayerIdOf(connection) != player) RemoveConnection(connection);
    if (_connections.TryGetValue(player, out var before)) Viewers?.Remove(before, Id);
    _connections[player] = connection;
    Viewers?.Add(connection, Id);
    return _absences.Remove(player, out var missed) ? missed : null;
  }

  internal void RemoveConnection(uint connection) {
    var player = PlayerIdOf(connection);
    if (player == 0 || !_connections.Remove(player)) return;
    Viewers?.Remove(connection, Id);
    LookAway(player);
  }

  /// <summary>Somebody isn't looking any more. Bots don't miss anything.</summary>
  internal void LookAway(int player) {
    if (Game.Over || Game[player] is not { BotDifficulty: 0 }) _absences.Remove(player);
    else _absences[player] = new Absence(PacketProtocol.FramePacket(BuildState(player)));
  }

  /// <summary>Keeps something that a player would have seen until they come back.</summary>
  public void Miss(int player, IPacket news) {
    if (!_absences.TryGetValue(player, out var absence)) return;
    if (absence.IsTooLong) LookAway(player);
    else absence.Add(news);
  }

  internal Audience Audience => new([.. _connections], [.. SpectatorConnections]);

  /// <summary>Puts everybody back in front of the match as they were before something went wrong.</summary>
  internal void Reconnect(Audience before) {
    ForgetViewers();
    _connections.Clear();
    foreach (var (player, connection) in before.Players) Join(player, connection);
    _gallery.Restore(before.Spectators);
    foreach (var spectator in before.Spectators) Viewers?.Add(spectator, Id);
  }

  /// <summary>From here on nobody is looking at this one any more, whatever it says itself.</summary>
  internal void ForgetViewers() {
    foreach (var viewer in ConnectionIds.Concat(SpectatorConnections)) Viewers?.Remove(viewer, Id);
  }

  /// <summary>What has to be remembered while the match is asleep.</summary>
  internal Sleeper FallAsleep() => new(Describe(), Game.Settings.AllowSpectators ? DescribeToSpectators() : null, Day,
    _absences.Where(absence => absence.Value.Count > 0).ToDictionary(absence => absence.Key, absence => absence.Value.Fold()),
    new Dictionary<int, int>(_ducks), Talk);

  /// <summary>Somebody has come, and nobody can tell that the match has been asleep.</summary>
  internal void WakeUp(Sleeper note) {
    foreach (var (player, missed) in note.Missed) _absences[player] = Absence.Unfold(missed);
    foreach (var (player, ducks) in note.Ducks) _ducks[player] = ducks;
    Talk = note.Talk;
  }

  // What happens -----------------------------------------------------------------------------------------------------

  /// <summary>Everything that has changed since the last time that somebody asked.</summary>
  public GameUpdate TakeUpdate() {
    var update = new GameUpdate { Tiles = _memory.TakeChanges(), Players = [.. Game.Players.Select(Describe)] };
    var explorer = Game.TakeExplorerTrail();
    _explorer = explorer?.Player ?? 0;
    if (explorer != null) update.ExplorerTrail = [.. explorer.Tiles.Select(Game.Grid.GridPositionToIndex)];
    update.Bangs = [.. Game.TakeBangs().Select(Game.Grid.GridPositionToIndex)];
    return update;
  }

  /// <inheritdoc cref="Eyes.Filter"/>
  public GameUpdate FilterUpdateFor(int viewer, GameUpdate update) {
    if (!_eyes.TryGetValue(viewer, out var eyes)) return new GameUpdate { Players = update.Players };
    var seen = eyes.Filter(update, _explorer);
    seen.CityNames = NamesOf(seen.Tiles);
    return seen;
  }

  /// <inheritdoc cref="Eyes.TracesOf"/>
  public LandChangedPacket? TracesFor(int viewer, GameUpdate seen) {
    if (_eyes.GetValueOrDefault(viewer)?.TracesOf(seen) is not { } traces) return null;
    traces.CityNames = NamesOf(traces.Tiles);
    return new LandChangedPacket { GameId = Id, Update = traces };
  }

  /// <summary>Who has no idea that somebody is hiding on a tile. Whoever is away counts too: they are told later, but not more.</summary>
  internal HashSet<int> UnawareOf(Vector2I position) =>
    [.. Game.Players.Select(player => player.Id).Where(player => Game.IsTroopHiddenFrom(player, position))];
  /// <inheritdoc cref="Eyes.KnowsLessonsOf"/>
  public bool KnowsLessonsOf(int viewer, int player) => _eyes[viewer].KnowsLessonsOf(player);
  public bool HasExplored(int viewer, Vector2I position) =>
    Game.IsInside(position) && Game.GetVisibleTiles(viewer).Contains(Game.Grid.GridPositionToIndex(position));

  /// <summary>Whose unit was on a tile before the last update; 0 if nobody's, or if nothing has changed there.</summary>
  public uint OwnerBefore(Vector2I position) =>
    _memory.Before(Game.Grid.GridPositionToIndex(position)) is { } look && new TroopData { Raw = look.Troop } is var troop &&
      troop.IsValid()
      ? troop.Player : 0;

  /// <summary>Gives a city another name, or the one it had in the beginning if there is none. Only its owner has a say in it.</summary>
  public GameActionResult RenameCity(int player, Vector2I position, string name) {
    if (name.Length > OpenPolytopia.Common.CityNames.LONGEST || name.Any(char.IsControl)) return GameActionResult.InvalidParameters;
    if (Game.Over) return GameActionResult.GameOver;
    // The cities of whoever has given up are still theirs, until somebody takes them.
    if (Game[player] is not { Alive: true }) return GameActionResult.PlayerEliminated;
    var place = Game.CheckOwnCity(player, position);
    if (place != GameActionResult.Ok) return place;
    var index = Game.Grid.GridPositionToIndex(position);
    if (name.Length == 0) _cityNames.Remove(index);
    else _cityNames[index] = name;
    return GameActionResult.Ok;
  }

  // What is written down ---------------------------------------------------------------------------------------------

  /// <summary>The match so far, see <see cref="Replay"/>.</summary>
  public byte[] Recording => _scribe.Recording;
  /// <inheritdoc cref="ReplayRecorder.TakePages"/>
  internal List<ReplayPage> TakePages() => _scribe.TakePages();
  /// <summary>What kind of land there was in the beginning.</summary>
  internal byte[] Land => _scribe.Land;
  /// <inheritdoc cref="Scribe.Write"/>
  public void Record(IPacket? news, GameUpdate update) => _scribe.Write(news, update);
  /// <inheritdoc cref="Scribe.Finish"/>
  public void RecordEnd(GameUpdate update) => _scribe.Finish(update);
  /// <inheritdoc cref="Scribe.Resume"/>
  public void ResumeRecording(IReadOnlyList<ReplayPage> pages, IReadOnlyList<OldReplayFrame>? oldFrames) =>
    _scribe.Resume(pages, oldFrames, WholeBoard());

  /// <summary>Every tile as if it had just changed.</summary>
  private GameUpdate WholeBoard() => new() {
    Tiles = [.. Enumerable.Range(0, (int)(Game.Grid.Size * Game.Grid.Size))
      .Select(index => TileLook.At(Game, (uint)index).ToUpdate((uint)index))],
    Players = [.. Game.Players.Select(Describe)]
  };

  // What there is to see ---------------------------------------------------------------------------------------------

  /// <summary>The whole match, for whoever may see everything.</summary>
  public GameStatePacket BuildState() {
    var state = Cover();
    TileLook.MakeRoom(state);
    for (var index = 0u; index < state.Tiles.Length; index++) TileLook.At(Game, index).PutInto(state, index);
    state.CityNames = NamesOf(_ => true);
    return state;
  }

  /// <summary>The match in the eyes of a player. When it's over nobody has any secrets left.</summary>
  public GameStatePacket BuildState(int viewer) {
    if (Game.Over || !_eyes.TryGetValue(viewer, out var eyes)) return BuildState();
    var state = Cover();
    eyes.Look(state);
    state.CityNames = NamesOf(state.IsTileExplored);
    return state;
  }

  /// <summary>What is the same for everybody.</summary>
  private GameStatePacket Cover() => new() {
    Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn, CurrentPlayer = (uint)Game.CurrentPlayer,
    MaxTurns = Game.Settings.MaxTurns, Over = Game.Over, Winner = (uint)Game.Winner, FogEnabled = Game.Settings.FogEnabled,
    House = Game.Settings.House, Players = [.. Game.Players.Select(Describe)]
  };

  private bool HasLateSpectators => Game.Settings.FogEnabled && Game.Settings.SpectatorDelay;
  /// <summary>Whether those who only watch see everything later. When it's over they can see how it has ended.</summary>
  public bool IsSpectatorDelayed => HasLateSpectators && !Game.Over;

  /// <summary>Takes a picture of a turn that has just begun, for those who see it later. Returns whether there is a new one.</summary>
  public bool TakePicture() {
    if (!HasLateSpectators || _gallery.HasPictureOf(Game.Turn)) return false;
    _gallery.Keep(BuildState());
    return true;
  }

  /// <summary>What whoever only watches gets to see now.</summary>
  public GameStatePacket BuildSpectatorState() {
    if (IsSpectatorDelayed) return _gallery.PictureFor(Game.Turn);
    var state = BuildState();
    state.IsSpectator = true;
    return state;
  }

  private List<CityName> NamesOf(List<TileUpdate> tiles) =>
    _cityNames.Count == 0 ? [] : NamesOf(index => tiles.Exists(tile => tile.Index == index));
  private List<CityName> NamesOf(Func<uint, bool> isSeen) =>
    [.. _cityNames.Where(city => isSeen(city.Key)).Select(city => new CityName { Index = city.Key, Name = city.Value })];
  public IReadOnlyDictionary<uint, string> CityNames => _cityNames;

  private GamePlayerData Describe(PlayerState player) {
    var (seat, treaties) = (SeatOf(player.Id), Game.Diplomacy);
    return new GamePlayerData {
      PlayerId = (uint)player.Id, AccountId = seat.Account, Name = seat.Name, Paint = seat.Paint, Kit = seat.Kit,
      Tribe = (uint)player.Tribe, TeamId = player.TeamId, IsBot = player.BotDifficulty > 0, BotDifficulty = player.BotDifficulty,
      Alive = player.Alive, Stars = player.Stars, Score = player.Score, ResearchedTechs = [.. player.TechTree.ResearchedIds()],
      Embassies = [.. treaties.EmbassiesOf(player.Id)], PeaceAllies = [.. treaties.FriendsOf(player.Id)],
      PendingPeaceFrom = [.. treaties.OffersTo(player.Id)], AttackLockedTargets = [.. treaties.LockedTargetsOf(player.Id)],
      Kills = player.Kills, PeacefulTurns = player.PeacefulTurns, Converts = player.Converts, Lighthouses = player.Lighthouses,
      MonumentsReady = player.MonumentsReady, MonumentsBuilt = player.MonumentsBuilt
    };
  }

  /// <summary>What somebody needs to know to find a match of theirs, and to see whether they are next.</summary>
  public MyGameInfo Describe() => new() {
    GameId = Id, Name = Name, Turn = Game.Turn, WorldSize = Game.Grid.Size, GameMode = (uint)Game.Settings.Mode,
    MapType = (uint)Game.Settings.MapType, TimerMode = (uint)(Clock?.Mode ?? TurnTimerMode.Daily), CurrentPlayer = (uint)Game.CurrentPlayer,
    DeadlineUnixMilliseconds = Clock?.DeadlineUtc?.ToUnixTimeMilliseconds() ?? 0,
    Players = [
      .. from player in Game.Players let seat = SeatOf(player.Id) select new GamePlayerInfo {
        PlayerId = (uint)player.Id, AccountId = seat.Account, Name = seat.Name, Tribe = (uint)player.Tribe, TeamId = player.TeamId,
        Alive = player.Alive, IsBot = player.BotDifficulty > 0, Paint = seat.Paint, Kit = seat.Kit
      }
    ]
  };

  /// <summary>The same for those who only want to watch.</summary>
  public ActiveGameInfo DescribeToSpectators() => new() {
    GameId = Id, Name = Name, Turn = Game.Turn, WorldSize = Game.Grid.Size, GameMode = (uint)Game.Settings.Mode,
    MapType = (uint)Game.Settings.MapType, PlayerCount = (uint)Game.Players.Count,
    AliveCount = (uint)Game.Players.Count(player => player.Alive), FogEnabled = Game.Settings.FogEnabled,
    SpectatorDelayed = IsSpectatorDelayed
  };
}
