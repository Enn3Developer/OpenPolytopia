namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// What servers before 0.4.0 wrote down at every turn of a match; the ones that were being played then still have some.
/// </summary>
public sealed record OldReplayFrame(uint Turn, byte[] PackedTiles, int[] Scores);

/// <summary>Wraps a running <see cref="Game"/> with server-side connection and snapshot bookkeeping.</summary>
public partial class GameSession {
  private readonly Dictionary<int, uint> _connections;
  private readonly Dictionary<int, uint> _accounts;
  private readonly Dictionary<uint, int> _playerIdByConnection;
  private readonly Dictionary<int, string> _names;
  private readonly Dictionary<int, byte> _paints;
  private readonly Dictionary<int, Kit> _kits;
  /// <summary>What people call their cities, by tile.</summary>
  private readonly Dictionary<uint, string> _cityNames;
  private readonly ulong[] _tileSnapshot;
  private readonly uint[] _troopSnapshot;
  private readonly byte[] _overlaySnapshot;
  private readonly byte[] _statusSnapshot;
  private readonly uint[] _noteSnapshot;
  private readonly uint[] _builtSnapshot;
  private readonly byte[] _staticTerrain;
  private readonly HashSet<uint> _spectatorConnections = [];
  private readonly List<GameStatePacket> _spectatorSnapshots = [];
  private readonly Dictionary<int, HashSet<uint>> _visibleHiddenTroops = new();
  /// <summary>Tiles each player has been told about: whatever they explore next has to be sent along.</summary>
  private readonly Dictionary<int, HashSet<uint>> _knownTiles = [];
  /// <summary>Tiles of the last update that changed for everybody, and not just for who stands on them.</summary>
  private readonly HashSet<uint> _changedLand = [];
  /// <summary>What the tiles of the last update were like before it.</summary>
  private readonly Dictionary<uint, (ulong Tile, byte Overlay, uint BuiltTurn, uint Troop, byte TroopStatus, uint TroopNote)> _before = [];
  /// <summary>What the last update changed in the eyes of each player: land they had never seen, and whom they had caught hiding until then.</summary>
  private readonly Dictionary<int, (HashSet<uint> FirstSeen, HashSet<uint> Caught, bool HasSmoke)> _sights = [];
  /// <summary>The smoke in the fog that each player knows about.</summary>
  private readonly Dictionary<int, uint[]> _smoke = [];
  /// <summary>The explorer of the last update, if there was one.</summary>
  private ExplorerTrail? _explorer;
  private ReplayRecorder _recorder;

  public ulong Id { get; }
  /// <summary>The one of the table where it was prepared.</summary>
  public string Name { get; init; } = "";
  /// <summary>The day it's the match of, if it is one of those.</summary>
  public int? Day { get; init; }
  public Game Game { get; }
  public TurnClock? Clock { get; internal set; }
  public IReadOnlyDictionary<int, uint> Connections => _connections;
  public IEnumerable<uint> ConnectionIds => _connections.Values;
  public IReadOnlyDictionary<int, uint> Accounts => _accounts;
  public IReadOnlyDictionary<int, string> Names => _names;
  /// <summary>What the pieces of everybody look like. There is nothing about the matches from before 0.5.0.</summary>
  public IReadOnlyDictionary<int, byte> Paints => _paints;
  public IReadOnlyDictionary<int, Kit> Kits => _kits;
  public IReadOnlyDictionary<uint, string> CityNames => _cityNames;
  public IReadOnlyCollection<uint> SpectatorConnections => _spectatorConnections;
  /// <summary>The match so far, see <see cref="Replay"/>.</summary>
  public byte[] Recording => _recorder.ToArray();
  public bool IsSpectatorDelayed => Game.Settings.FogEnabled && Game.Settings.SpectatorDelay && !Game.Over;

  /// <summary>
  /// Everything that can be seen of a match has to be here from the beginning: the first picture for those who watch it with a delay is taken
  /// before anybody else gets hold of it.
  /// </summary>
  internal GameSession(ulong id, Game game, Dictionary<int, uint> connections, Dictionary<int, string> names,
    Dictionary<int, byte>? paints = null, Dictionary<int, Kit>? kits = null, Dictionary<uint, string>? cityNames = null) {
    Id = id;
    Game = game;
    (_paints, _kits, _cityNames) = (paints ?? [], kits ?? [], cityNames ?? []);
    _connections = new(connections);
    _accounts = new(connections);
    _names = names;
    _playerIdByConnection = connections.ToDictionary(p => p.Value, p => p.Key);
    (_tileSnapshot, _troopSnapshot, _overlaySnapshot, _statusSnapshot, _noteSnapshot, _builtSnapshot) = SnapshotGrid();
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    _staticTerrain = new byte[cells];
    for (var i = 0u; i < cells; i++) _staticTerrain[i] = (byte)Game.Grid[i].Kind;
    _recorder = StartRecording();
    _recorder.Add(BoardNow());
    RecordSpectatorSnapshot();
  }

  // Replay ---------------------------------------------------------------------------------------------------------------

  private ReplayRecorder StartRecording() =>
    new(Game.Grid.Size, Game.Settings.MaxTurns, [.. Game.Players.Select(p => (uint)p.Id)]);

  /// <summary>The whole match as it is now.</summary>
  private ReplayFrame BoardNow() => Board(new GameUpdate {
    Tiles = [.. Enumerable.Range(0, _tileSnapshot.Length).Select(i => ReadTile((uint)i))],
    Players = [.. Game.Players.Select(BuildPlayerData)]
  });

  private ReplayFrame Board(GameUpdate update) => new() {
    Event = ReplayEvent.Board, Player = (uint)Game.CurrentPlayer, Numbers = [Game.Turn], Update = update
  };

  /// <summary>Writes down what has just happened, in the words that everybody was told about it.</summary>
  public void Record(IPacket? news, GameUpdate update) {
    bool KnowsTheTurn() => _recorder.Turn == Game.Turn && _recorder.CurrentPlayer == (uint)Game.CurrentPlayer;
    var frame = news == null ? null : ReplayFrame.Of(news, update);
    _recorder.Add(frame == null || (frame.Event == ReplayEvent.Turn && KnowsTheTurn()) ? Board(update) : frame);
    // Whoever gives up passes the turn without a word.
    if (Game.Over || KnowsTheTurn()) return;
    _recorder.Add(new ReplayFrame {
      Event = ReplayEvent.Turn, Player = (uint)Game.CurrentPlayer, Numbers = [Game.Turn]
    });
  }

  public void RecordEnd(GameUpdate update) => _recorder.Add(new ReplayFrame {
    Event = ReplayEvent.End, Player = (uint)Game.Winner, Numbers = [(uint)Game.Winner], Update = update
  });

  /// <summary>
  /// Picks up the recording of a match that comes back from the database. It may be missing, or in the old form: what it
  /// doesn't know about the present is added at the end.
  /// </summary>
  public void ResumeRecording(byte[]? recording, IReadOnlyList<OldReplayFrame>? oldFrames) {
    try {
      if (recording != null) _recorder = ReplayRecorder.Resume(recording);
      else if (oldFrames is { Count: > 0 }) {
        var players = Game.Players.Select(p => new ReplayPlayerMeta { PlayerId = (uint)p.Id, Tribe = (uint)p.Tribe }).ToList();
        var recorder = StartRecording();
        foreach (var frame in Replay.FromBorders(_staticTerrain, players, [.. oldFrames.Select(f => (f.Turn, f.PackedTiles, f.Scores))]))
          recorder.Add(frame);
        _recorder = recorder;
      }
      else return;
    }
    catch (Exception e) when (e is InvalidDataException or IOException) {
      // A match is worth more than its replay, which starts from here.
      Console.WriteLine($"The recording of game {Id} is lost: {e.Message}");
      return;
    }
    var now = BoardNow();
    if (_recorder.IsNews(now.Update)) _recorder.Add(now);
  }

  public CompletedMatchRecord BuildCompletedMatchRecord(long finishedAtUnixMs) {
    var players = Game.Players
      .Select(p => new CompletedMatchPlayer(
        p.Id,
        _accounts.GetValueOrDefault(p.Id),
        _names.GetValueOrDefault(p.Id, ""),
        (uint)p.Tribe,
        p.TeamId,
        p.Score,
        p.BotDifficulty > 0) { Paint = _paints.GetValueOrDefault(p.Id), Kit = _kits.GetValueOrDefault(p.Id) })
      .ToList();
    var winnerTeamId = Game.Winner > 0 && Game[Game.Winner] is { } winner ? winner.TeamId : (byte)0;
    var replay = ReadRecording();
    return new CompletedMatchRecord(
      Id,
      (uint)Game.Settings.Mode,
      (uint)Game.Settings.MapType,
      Game.Grid.Size,
      Game.Settings.FogEnabled,
      Game.Turn,
      Game.Winner,
      winnerTeamId,
      finishedAtUnixMs,
      Game.Grid.Size,
      _staticTerrain,
      Recording,
      players) { Name = Name, Day = Day, Tale = MatchTale.Of(replay), Feats = ListFeats(replay), House = Game.Settings.House };
  }

  public bool AddSpectator(uint connectionId) => _spectatorConnections.Add(connectionId);
  public bool RemoveSpectator(uint connectionId) => _spectatorConnections.Remove(connectionId);
  public bool IsSpectator(uint connectionId) => _spectatorConnections.Contains(connectionId);

  public bool RecordSpectatorSnapshot() {
    if (!Game.Settings.FogEnabled || !Game.Settings.SpectatorDelay) return false;
    if (_spectatorSnapshots.Any(s => s.Turn == Game.Turn)) return false;
    _spectatorSnapshots.Add(BuildState());
    _spectatorSnapshots.Sort((a, b) => a.Turn.CompareTo(b.Turn));
    while (_spectatorSnapshots.Count > 4) _spectatorSnapshots.RemoveAt(0);
    return true;
  }

  public GameStatePacket BuildSpectatorState() {
    if (!IsSpectatorDelayed) {
      var live = BuildState();
      live.IsSpectator = true;
      live.SpectatorDelayed = false;
      live.FogEnabled = Game.Settings.FogEnabled;
      return live;
    }
    GameStatePacket? chosen = null;
    for (var i = _spectatorSnapshots.Count - 1; i >= 0; i--) {
      if (_spectatorSnapshots[i].Turn + 2 <= Game.Turn) {
        chosen = _spectatorSnapshots[i];
        break;
      }
    }
    chosen ??= _spectatorSnapshots.FirstOrDefault() ?? BuildState();
    return new GameStatePacket {
      Result = chosen.Result, GameId = chosen.GameId, WorldSize = chosen.WorldSize,
      Turn = chosen.Turn, CurrentPlayer = chosen.CurrentPlayer, MaxTurns = chosen.MaxTurns,
      Over = chosen.Over, Winner = chosen.Winner,
      Players = chosen.Players, Tiles = chosen.Tiles, Troops = chosen.Troops, FogMask = chosen.FogMask,
      FogEnabled = Game.Settings.FogEnabled, IsSpectator = true, SpectatorDelayed = true,
      TileOverlays = chosen.TileOverlays, TroopStatuses = chosen.TroopStatuses, TroopNotes = chosen.TroopNotes,
      BuiltTurns = chosen.BuiltTurns, House = chosen.House, CityNames = chosen.CityNames
    };
  }

  public int PlayerIdOf(uint connectionId) => _playerIdByConnection.GetValueOrDefault(connectionId);
  public int PlayerIdOfAccount(uint accountId) => _accounts.FirstOrDefault(p => p.Value == accountId).Key;
  internal void Rename(uint accountId, string name) => _names[PlayerIdOfAccount(accountId)] = name;

  internal int RemoveConnection(uint connectionId) {
    if (!_playerIdByConnection.Remove(connectionId, out var playerId)) return 0;
    _connections.Remove(playerId);
    LookAway(playerId);
    return playerId;
  }

  public bool Join(uint accountId, uint connectionId) => Join(accountId, connectionId, out _);

  /// <summary>Puts a player in front of the match.</summary>
  /// <param name="accountId">Who.</param>
  /// <param name="connectionId">Where from.</param>
  /// <param name="missed">What has happened since they looked at it last.</param>
  public bool Join(uint accountId, uint connectionId, out Absence? missed) {
    missed = null;
    var playerId = PlayerIdOfAccount(accountId);
    if (playerId == 0) return false;
    RemoveConnection(connectionId);
    if (_connections.TryGetValue(playerId, out var old)) RemoveConnection(old);
    _connections[playerId] = connectionId;
    _playerIdByConnection[connectionId] = playerId;
    _absences.Remove(playerId, out missed);
    return true;
  }

  /// <summary>Puts everybody back in front of the match, players and spectators, as they were before something went wrong.</summary>
  internal void Reconnect(IEnumerable<KeyValuePair<int, uint>> players, IEnumerable<uint> spectators) {
    _connections.Clear();
    _playerIdByConnection.Clear();
    _spectatorConnections.Clear();
    foreach (var (playerId, connectionId) in players) {
      _connections[playerId] = connectionId;
      _playerIdByConnection[connectionId] = playerId;
      _absences.Remove(playerId);
    }
    _spectatorConnections.UnionWith(spectators);
  }

  /// <summary>Whose unit was on a tile before the last update; 0 if nobody's, or if nothing has changed there.</summary>
  public uint OwnerBefore(Godot.Vector2I position) =>
    new TroopData { Raw = _before.GetValueOrDefault(Game.Grid.GridPositionToIndex(position)).Troop } is { } before && before.IsValid() ? before.Player : 0;

  /// <summary>Who has no idea that somebody is hiding on a tile. Whoever is away counts too: they are told later, but not more.</summary>
  internal HashSet<int> UnawareOf(Godot.Vector2I position) =>
    [.. Game.Players.Select(player => player.Id).Where(id => Game.IsTroopHiddenFrom(id, position))];

  public GameUpdate TakeUpdate() {
    var update = new GameUpdate();
    _changedLand.Clear();
    _before.Clear();
    for (var i = 0u; i < _tileSnapshot.Length; i++) {
      var tile = ReadTile(i);
      if (tile.Tile == _tileSnapshot[i] && tile.Troop == _troopSnapshot[i] && tile.Overlay == _overlaySnapshot[i] &&
          tile.TroopStatus == _statusSnapshot[i] && tile.TroopNote == _noteSnapshot[i] &&
          tile.BuiltTurn == _builtSnapshot[i])
        continue;
      update.Tiles.Add(tile);
      _before[i] = (_tileSnapshot[i], _overlaySnapshot[i], _builtSnapshot[i], _troopSnapshot[i], _statusSnapshot[i], _noteSnapshot[i]);
      // Somebody unseen gives nothing away, unless they came out of nowhere or left something behind.
      if (tile.Tile != _tileSnapshot[i] || tile.Overlay != _overlaySnapshot[i] || tile.BuiltTurn != _builtSnapshot[i] ||
          tile.Troop == 0 || !WasHereBefore(_troopSnapshot[i], tile.Troop))
        _changedLand.Add(i);
      _tileSnapshot[i] = tile.Tile;
      _troopSnapshot[i] = tile.Troop;
      _overlaySnapshot[i] = tile.Overlay;
      _statusSnapshot[i] = tile.TroopStatus;
      _noteSnapshot[i] = tile.TroopNote;
      _builtSnapshot[i] = tile.BuiltTurn;
    }
    foreach (var player in Game.Players) update.Players.Add(BuildPlayerData(player));
    _explorer = Game.TakeExplorerTrail();
    if (_explorer != null) update.ExplorerTrail = [.. _explorer.Tiles.Select(Game.Grid.GridPositionToIndex)];
    update.Bangs = [.. Game.TakeBangs().Select(Game.Grid.GridPositionToIndex)];
    return update;
  }

  private static bool WasHereBefore(uint before, uint after) =>
    before != 0 && new TroopData { Raw = before }.Player == new TroopData { Raw = after }.Player &&
    new TroopData { Raw = before }.Type == new TroopData { Raw = after }.Type;

  /// <summary>
  /// A tile in the eyes of a player. How many units a city feeds is only for those who live there and their friends: it would tell
  /// about whoever is hiding. So are the books of an ice bank, that know about ice where nobody has been.
  /// </summary>
  private ulong InTheEyesOf(int viewerPlayerId, ulong raw) {
    var tile = new Tile { Raw = raw };
    bool IsPrivate(int owner) => owner != viewerPlayerId && !Game.AreTeammates(viewerPlayerId, owner);
    if (tile.Kind == TileKind.Village && tile.GetCustomData<CityData>() is { Troops: > 0 } city && IsPrivate(city.Owner)) {
      city.Troops = 0;
      tile.SetCustomData(city);
    }
    else if (Construction.IsIceBank(tile) && tile.GetCustomData<SiteData>() is { Frozen: > 0 } site && IsPrivate(tile.Owner)) {
      site.Frozen = 0;
      tile.SetCustomData(site);
    }
    return tile.Raw;
  }

  /// <summary>A unit in the eyes of a player: which city it comes from is only for those who live there and their friends, too.</summary>
  private uint UnitInTheEyesOf(int viewerPlayerId, uint raw) {
    var troop = new TroopData { Raw = raw };
    if (!troop.IsValid() || troop.City == 0 || (int)troop.Player == viewerPlayerId || Game.AreTeammates(viewerPlayerId, (int)troop.Player)) return raw;
    troop.City = 0;
    return troop.Raw;
  }

  /// <summary>
  /// Whether a player can't tell that something has changed on a tile. Then they don't hear about it either: that a bank has written
  /// something down, or that a city feeds somebody else, would already say too much.
  /// </summary>
  private bool IsPrivateNews(int viewerPlayerId, TileUpdate tile, bool hidesTroop) {
    if (!_before.TryGetValue(tile.Index, out var before)) return false;
    if ((InTheEyesOf(viewerPlayerId, before.Tile), before.Overlay, before.BuiltTurn) != (InTheEyesOf(viewerPlayerId, tile.Tile), tile.Overlay, tile.BuiltTurn)) return false;
    return hidesTroop
      ? before.Troop == 0
      : (UnitInTheEyesOf(viewerPlayerId, before.Troop), before.TroopStatus, before.TroopNote) == (UnitInTheEyesOf(viewerPlayerId, tile.Troop), tile.TroopStatus, tile.TroopNote);
  }

  /// <summary>How the troop on a tile is doing, with a word about the ground below it.</summary>
  private byte StatusOf(uint index) {
    var cover = Game.IsCovered(Game.Grid.IndexToGridPosition(index)) ? TroopStatusFlags.Covered : TroopStatusFlags.None;
    return (byte)(Game.Board.GetTroopStatus(index) | cover);
  }

  /// <summary>The players in the eyes of one of them, who only knows what the own people have researched, and the team mates.</summary>
  private List<GamePlayerData> PlayersInTheEyesOf(int viewerPlayerId, IEnumerable<GamePlayerData> players) =>
    [.. players.Select(player => (int)player.PlayerId == viewerPlayerId || KnowsLessonsOf(viewerPlayerId, (int)player.PlayerId) ? player : player.WithoutSecrets())];

  /// <summary>Whether somebody gets to know what another player has researched.</summary>
  public bool KnowsLessonsOf(int viewerPlayerId, int playerId) =>
    Game.Over || Game.AreTeammates(viewerPlayerId, playerId);

  /// <summary>That somebody has learned something, in the words for a viewer (0 is whoever writes it all down). Opponents have to find out on their own.</summary>
  public TechResearchedPacket? TellOfLesson(int playerId, string techId, int viewerPlayerId, GameUpdate update) =>
    viewerPlayerId == 0 || viewerPlayerId == playerId || KnowsLessonsOf(viewerPlayerId, playerId)
      ? new TechResearchedPacket { GameId = Id, PlayerId = (uint)playerId, TechId = techId, Update = update } : null;

  /// <summary>A tile as it is now; <paramref name="hidesTroop"/> leaves out whoever is lurking on it.</summary>
  private TileUpdate ReadTile(uint index, bool hidesTroop = false) => new() {
    Index = index,
    Tile = Game.Grid[index].Raw,
    Troop = hidesTroop ? 0u : Game.Troops[index].Raw,
    Overlay = (byte)Game.Board.GetOverlay(index),
    TroopStatus = hidesTroop ? (byte)0 : StatusOf(index),
    TroopNote = hidesTroop ? 0u : Game.Board.GetTroopNote(index).Raw,
    BuiltTurn = Game.Board.GetBuiltTurn(index),
  };

  public GameUpdate FilterUpdateFor(int viewerPlayerId, GameUpdate fullUpdate) {
    if (Game[viewerPlayerId] is not { }) return new GameUpdate { Players = fullUpdate.Players };
    var visible = Game.GetVisibleTiles(viewerPlayerId);
    var filtered = new GameUpdate {
      Players = PlayersInTheEyesOf(viewerPlayerId, fullUpdate.Players), SensedRuins = [.. Game.SensedRuins(viewerPlayerId)],
      Smoke = [.. Game.SmokeInTheFog(viewerPlayerId)], HeldTiles = [.. Game.TilesHeldFromFog(viewerPlayerId)], UnseenUnits = [.. Game.UnseenUnits(viewerPlayerId)],
      Bangs = [.. fullUpdate.Bangs.Where(visible.Contains)]
    };
    var hasSmoke = !filtered.Smoke.SequenceEqual(_smoke.GetValueOrDefault(viewerPlayerId, []));
    _smoke[viewerPlayerId] = filtered.Smoke;
    // Only who sees through the eyes of an explorer gets to know where it went.
    if (_explorer is { } explorer &&
        (explorer.Player == viewerPlayerId || Game.AreTeammates(explorer.Player, viewerPlayerId)))
      filtered.ExplorerTrail = fullUpdate.ExplorerTrail;
    HashSet<uint> included = [];
    foreach (var tile in fullUpdate.Tiles) {
      if (!visible.Contains(tile.Index)) continue;
      var pos = Game.Grid.IndexToGridPosition(tile.Index);
      var isHidden = Game.IsTroopHiddenFrom(viewerPlayerId, pos);
      if ((isHidden && !_changedLand.Contains(tile.Index)) || IsPrivateNews(viewerPlayerId, tile, isHidden)) continue;
      filtered.Tiles.Add(isHidden
        ? new TileUpdate {
          Index = tile.Index, Tile = tile.Tile, Overlay = tile.Overlay, BuiltTurn = tile.BuiltTurn
        }
        : tile);
      included.Add(tile.Index);
    }

    HashSet<uint> firstSeen = [];
    if (!_knownTiles.TryGetValue(viewerPlayerId, out var known)) _knownTiles[viewerPlayerId] = known = [.. visible];
    if (known.Count < visible.Count) {
      foreach (var index in visible) {
        if (!known.Add(index)) continue;
        firstSeen.Add(index);
        if (included.Add(index))
          filtered.Tiles.Add(ReadTile(index,
            Game.IsTroopHiddenFrom(viewerPlayerId, Game.Grid.IndexToGridPosition(index))));
      }
    }

    _visibleHiddenTroops.TryGetValue(viewerPlayerId, out var prevRevealed);
    _sights[viewerPlayerId] = (firstSeen, prevRevealed ?? [], hasSmoke);
    HashSet<uint>? nowRevealed = null;

    foreach (var (idx, troop) in Game.Troops.Troops()) {
      if (!troop.IsValid()) continue;
      var ownerId = (int)troop.Player;
      if (ownerId == viewerPlayerId || Game.AreTeammates(viewerPlayerId, ownerId)) continue;
      if (!Game.Troops[troop.Type].Skills.HasSkill(Skill.Hide)) continue;
      if (!visible.Contains(idx)) continue;

      var pos = Game.Grid.IndexToGridPosition(idx);
      if (Game.IsTroopHiddenFrom(viewerPlayerId, pos)) continue;

      nowRevealed ??= [];
      nowRevealed.Add(idx);
      if ((prevRevealed == null || !prevRevealed.Contains(idx)) && included.Add(idx))
        filtered.Tiles.Add(ReadTile(idx));
    }

    if (prevRevealed != null) {
      foreach (var prevIdx in prevRevealed) {
        if (nowRevealed != null && nowRevealed.Contains(prevIdx)) continue;
        if (!visible.Contains(prevIdx) || !included.Add(prevIdx)) continue;
        var pos = Game.Grid.IndexToGridPosition(prevIdx);
        if (Game.Troops[prevIdx].IsValid() && Game.IsTroopHiddenFrom(viewerPlayerId, pos))
          filtered.Tiles.Add(ReadTile(prevIdx, hidesTroop: true));
      }
    }

    if (nowRevealed != null) _visibleHiddenTroops[viewerPlayerId] = nowRevealed;
    else _visibleHiddenTroops.Remove(viewerPlayerId);

    for (var i = 0; i < filtered.Tiles.Count; i++) {
      var tile = filtered.Tiles[i];
      // The others get to see the same one: it's not to be written on.
      var (seen, unit) = (InTheEyesOf(viewerPlayerId, tile.Tile), UnitInTheEyesOf(viewerPlayerId, tile.Troop));
      if (seen != tile.Tile || unit != tile.Troop)
        filtered.Tiles[i] = new TileUpdate {
          Index = tile.Index, Tile = seen, Troop = unit, Overlay = tile.Overlay, TroopStatus = tile.TroopStatus,
          TroopNote = tile.TroopNote, BuiltTurn = tile.BuiltTurn
        };
    }
    filtered.CityNames = NamesSeenBy(index => filtered.Tiles.Exists(tile => tile.Index == index));
    return filtered;
  }

  /// <summary>
  /// What is left in front of a player of something that they weren't told about: land around a village in the fog that has a
  /// new owner, a unit that was hit by a stone from there, smoke that goes up far away. Null when there is nothing, or only somebody who wants to stay unseen.
  /// </summary>
  /// <param name="viewerPlayerId">Who is looking.</param>
  /// <param name="filtered">What <see cref="FilterUpdateFor"/> has let through for them.</param>
  public LandChangedPacket? TracesFor(int viewerPlayerId, GameUpdate filtered) {
    var (firstSeen, caught, hasSmoke) = _sights.GetValueOrDefault(viewerPlayerId, ([], [], false));
    bool IsSeen(TileUpdate tile) {
      // Where nothing has changed, it's their eyes that have.
      if (tile.Troop != 0 || firstSeen.Contains(tile.Index) || !_before.TryGetValue(tile.Index, out var before)) return true;
      if ((InTheEyesOf(viewerPlayerId, before.Tile), before.Overlay, before.BuiltTurn) != (tile.Tile, tile.Overlay, tile.BuiltTurn)) return true;
      var gone = new TroopData { Raw = before.Troop };
      return gone.IsValid() && ((int)gone.Player == viewerPlayerId || Game.AreTeammates(viewerPlayerId, (int)gone.Player) ||
                                !Game.Troops[gone.Type].Skills.HasSkill(Skill.Hide) || caught.Contains(tile.Index));
    }
    var tiles = filtered.Tiles.Where(IsSeen).ToList();
    return tiles.Count == 0 && !hasSmoke ? null : new LandChangedPacket {
      GameId = Id, Update = new GameUpdate {
        Players = filtered.Players, SensedRuins = filtered.SensedRuins, Smoke = filtered.Smoke, HeldTiles = filtered.HeldTiles, UnseenUnits = filtered.UnseenUnits, Tiles = tiles,
        CityNames = filtered.CityNames.FindAll(city => tiles.Exists(tile => tile.Index == city.Index))
      }
    };
  }

  public bool HasExplored(int viewerPlayerId, Godot.Vector2I position) =>
    Game[viewerPlayerId] is not null &&
    (uint)position.X < Game.Grid.Size && (uint)position.Y < Game.Grid.Size &&
    Game.GetVisibleTiles(viewerPlayerId).Contains(Game.Grid.GridPositionToIndex(position));

  public GameStatePacket BuildState() {
    var (tiles, troops, overlays, statuses, notes, built) = SnapshotGrid();
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops,
      FogEnabled = Game.Settings.FogEnabled, TileOverlays = overlays, TroopStatuses = statuses, TroopNotes = notes,
      BuiltTurns = built, House = Game.Settings.House, CityNames = NamesSeenBy(_ => true)
    };
  }

  private List<CityName> NamesSeenBy(Func<uint, bool> knows) => [.. _cityNames.Where(city => knows(city.Key)).Select(city => new CityName { Index = city.Key, Name = city.Value })];

  /// <summary>Gives a city another name, or the one it had in the beginning if there is none. Only its owner has a say in it.</summary>
  public GameActionResult RenameCity(int playerId, Vector2I position, string name) {
    if (name.Length > OpenPolytopia.Common.CityNames.LONGEST || name.Any(char.IsControl)) return GameActionResult.InvalidParameters;
    if (Game.Over) return GameActionResult.GameOver;
    // The cities of whoever has given up are still theirs, until somebody takes them.
    if (Game[playerId] is not { Alive: true }) return GameActionResult.PlayerEliminated;
    var place = Game.CheckOwnCity(playerId, position);
    if (place != GameActionResult.Ok) return place;
    var index = Game.Grid.GridPositionToIndex(position);
    if (name.Length == 0) _cityNames.Remove(index);
    else _cityNames[index] = name;
    return GameActionResult.Ok;
  }

  internal void SetKit(uint accountId, Kit kit) => _kits[PlayerIdOfAccount(accountId)] = kit;

  public GameStatePacket BuildState(int viewerPlayerId) {
    if (Game.Over || Game[viewerPlayerId] is not { }) return BuildState();
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    var overlays = new byte[cells];
    var statuses = new byte[cells];
    var notes = new uint[cells];
    var built = new uint[cells];
    var fogMask = new byte[(cells + 7) / 8];
    var visible = Game.GetVisibleTiles(viewerPlayerId);
    _knownTiles[viewerPlayerId] = [.. visible];
    HashSet<uint>? revealedHidden = null;
    foreach (var idx in visible) {
      if (idx >= (uint)cells) continue;
      fogMask[idx >> 3] |= (byte)(1 << (int)(idx & 7));
      tiles[idx] = InTheEyesOf(viewerPlayerId, Game.Grid[idx].Raw);
      overlays[idx] = (byte)Game.Board.GetOverlay(idx);
      var pos = Game.Grid.IndexToGridPosition(idx);
      var troop = Game.Troops[idx];
      var hidden = Game.IsTroopHiddenFrom(viewerPlayerId, pos);
      troops[idx] = hidden ? 0u : UnitInTheEyesOf(viewerPlayerId, troop.Raw);
      statuses[idx] = hidden ? (byte)0 : StatusOf(idx);
      notes[idx] = hidden ? 0u : Game.Board.GetTroopNote(idx).Raw;
      built[idx] = Game.Board.GetBuiltTurn(idx);
      if (!hidden && troop.IsValid() && (int)troop.Player != viewerPlayerId &&
          !Game.AreTeammates(viewerPlayerId, (int)troop.Player) &&
          Game.Troops[troop.Type].Skills.HasSkill(Skill.Hide)) {
        revealedHidden ??= [];
        revealedHidden.Add(idx);
      }
    }
    if (revealedHidden != null) _visibleHiddenTroops[viewerPlayerId] = revealedHidden;
    else _visibleHiddenTroops.Remove(viewerPlayerId);
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = PlayersInTheEyesOf(viewerPlayerId, Game.Players.Select(BuildPlayerData)), Tiles = tiles, Troops = troops, FogMask = fogMask,
      FogEnabled = Game.Settings.FogEnabled, IsSpectator = false, SpectatorDelayed = false,
      TileOverlays = overlays, TroopStatuses = statuses, TroopNotes = notes, BuiltTurns = built,
      SensedRuins = [.. Game.SensedRuins(viewerPlayerId)], Smoke = _smoke[viewerPlayerId] = [.. Game.SmokeInTheFog(viewerPlayerId)], HeldTiles = [.. Game.TilesHeldFromFog(viewerPlayerId)],
      UnseenUnits = [.. Game.UnseenUnits(viewerPlayerId)],
      House = Game.Settings.House, CityNames = NamesSeenBy(index => (fogMask[index >> 3] & (1 << (int)(index & 7))) != 0)
    };
  }

  private (ulong[] Tiles, uint[] Troops, byte[] Overlays, byte[] Statuses, uint[] Notes, uint[] Built) SnapshotGrid() {
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    var overlays = Game.Board.CopyOverlays();
    var statuses = new byte[cells];
    var notes = new uint[cells];
    var built = new uint[cells];
    for (var i = 0u; i < cells; i++) {
      tiles[i] = Game.Grid[i].Raw;
      troops[i] = Game.Troops[i].Raw;
      statuses[i] = StatusOf(i);
      notes[i] = Game.Board.GetTroopNote(i).Raw;
      built[i] = Game.Board.GetBuiltTurn(i);
    }
    return (tiles, troops, overlays, statuses, notes, built);
  }

  private GamePlayerData BuildPlayerData(PlayerState p) => new() {
    PlayerId = (uint)p.Id, AccountId = _accounts.GetValueOrDefault(p.Id), Name = _names.GetValueOrDefault(p.Id, ""),
    Tribe = (uint)p.Tribe, Stars = p.Stars, Score = p.Score, Alive = p.Alive,
    ResearchedTechs = [.. p.TechTree.ResearchedIds()],
    TeamId = p.TeamId,
    Embassies = [.. Game.Diplomacy.EmbassiesOf(p.Id)],
    PeaceAllies = [.. Game.Diplomacy.FriendsOf(p.Id)],
    PendingPeaceFrom = [.. Game.Diplomacy.OffersTo(p.Id)],
    AttackLockedTargets = [.. Game.Diplomacy.LockedTargetsOf(p.Id)],
    IsBot = p.BotDifficulty > 0,
    BotDifficulty = p.BotDifficulty,
    Kills = p.Kills,
    PeacefulTurns = p.PeacefulTurns,
    Converts = p.Converts,
    Lighthouses = p.Lighthouses,
    MonumentsReady = p.MonumentsReady,
    MonumentsBuilt = p.MonumentsBuilt,
    Paint = _paints.GetValueOrDefault(p.Id),
    Kit = _kits.GetValueOrDefault(p.Id)
  };
}
