namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Client-side mirror of a running match. It answers the same questions as the server's game, so every preview comes from the very rules that will be
/// applied. What can be done with it is in <see cref="Choices"/> and <see cref="Foresight"/>.
/// </summary>
public sealed class ClientGameState : IMatch {
  /// <summary>Everything about a tile that can be seen from outside.</summary>
  private readonly record struct TileLook(ulong Tile, uint Troop, byte Cover, byte Status, string? Name, bool IsExplored);

  private static readonly GameData _data = GameData.Current;

  private readonly List<GamePlayerData> _players = [];
  private readonly Dictionary<uint, Vector2I> _cityPositions = [];
  private readonly Dictionary<uint, (int Known, TechTree Tree)> _techTrees = [];
  private readonly Dictionary<TribeType, TechTreeDefinition> _tribeTrees = [];
  /// <summary>What people call their cities, by tile.</summary>
  private readonly Dictionary<uint, string> _cityNames = [];
  private readonly Fog _fog = new();
  private byte[] _overlays = [], _statuses = [];
  private TroopNote[] _notes = [];
  private uint[] _builtTurns = [];
  private List<(uint Player, TradeNetwork Network)>? _networks;
  private List<(uint Player, TradeRoute Route)>? _tradeRoutes;

  public ulong GameId { get; private set; }
  public uint WorldSize { get; private set; }
  public uint Turn { get; private set; }
  public uint CurrentPlayerId { get; private set; }
  public uint MaxTurns { get; private set; }
  public bool Over { get; private set; }
  public uint Winner { get; private set; }
  public uint MyAccountId { get; private set; }
  public uint MyPlayerId { get; private set; }
  public bool FogEnabled { get; private set; } = true;
  /// <summary>What the table has agreed on.</summary>
  public HouseRules House { get; private set; }
  public bool IsSpectator { get; private set; }
  public bool SpectatorDelayed { get; private set; }
  /// <summary>How many units of the player still have something to do in this turn.</summary>
  public int UnactedUnitCount { get; private set; }

  public Grid Grid { get; private set; }
  public TroopManager Troops { get; private set; }
  public BuildingCatalog Buildings => _data.Buildings;
  /// <summary>What lies on the tiles, and what has happened to the units on them.</summary>
  internal byte[] Overlays => _overlays;
  internal byte[] Statuses => _statuses;
  /// <summary>How units get around.</summary>
  internal TroopMovement Movement { get; private set; }

  public IReadOnlyList<GamePlayerData> Players => _players;
  public GamePlayerData? MyPlayer => GetPlayer(MyPlayerId);
  public GamePlayerData? CurrentPlayer => GetPlayer(CurrentPlayerId);
  public bool IsMyTurn => !Over && !IsSpectator && MyPlayerId != 0 && CurrentPlayerId == MyPlayerId && MyPlayer is { Alive: true };

  public ClientGameState() => (Grid, Troops, Movement) = Lay(0);

  private static (Grid Grid, TroopManager Troops, TroopMovement Movement) Lay(uint size) {
    var (grid, troops) = (new Grid(size), new TroopManager(size, _data.Troops));
    return (grid, troops, new TroopMovement(troops, grid));
  }

  // What the server says -----------------------------------------------------------------------------------------------------------------

  private TileLook LookOf(uint index) => new(Grid[index].Raw, Troops[index].Raw, _overlays[index], _statuses[index], _cityNames.GetValueOrDefault(index), IsTileExplored(index));

  /// <summary>Loads how a match is now.</summary>
  /// <returns>The tiles that look different than a moment ago; nothing if it was another match, or none, and all of it is new.</returns>
  public IReadOnlyList<uint>? Reload(GameStatePacket packet, uint myAccountId) {
    ArgumentNullException.ThrowIfNull(packet);
    var isKnown = WorldSize > 0 && (GameId, WorldSize) == (packet.GameId, packet.WorldSize);
    var before = isKnown ? Enumerable.Range(0, (int)(WorldSize * WorldSize)).Select(index => LookOf((uint)index)).ToArray() : [];
    LoadState(packet, myAccountId);
    return isKnown ? [.. Enumerable.Range(0, before.Length).Select(index => (uint)index).Where(index => LookOf(index) != before[index])] : null;
  }

  public void LoadState(GameStatePacket packet, uint myAccountId) {
    ArgumentNullException.ThrowIfNull(packet);
    (GameId, WorldSize, Turn, CurrentPlayerId, MaxTurns) = (packet.GameId, packet.WorldSize, packet.Turn, packet.CurrentPlayer, packet.MaxTurns);
    (Over, Winner, FogEnabled, House, IsSpectator, SpectatorDelayed) = (packet.Over, packet.Winner, packet.FogEnabled, packet.House, packet.IsSpectator, packet.SpectatorDelayed);
    (Grid, Troops, Movement) = Lay(WorldSize);

    var cells = WorldSize * WorldSize;
    // Old servers leave out what they don't know, and nobody believes one that says more than there is.
    T[] Sized<T>(T[] known) {
      var all = new T[cells];
      Array.Copy(known, all, Math.Min(known.Length, all.Length));
      return all;
    }
    _cityPositions.Clear();
    for (var i = 0u; i < Math.Min(cells, (uint)packet.Tiles.Length); i++) Put(i, new Tile { Raw = packet.Tiles[i] });
    for (var i = 0u; i < Math.Min(cells, (uint)packet.Troops.Length); i++) Troops.SetRaw(i, packet.Troops[i]);
    (_overlays, _statuses, _builtTurns) = (Sized(packet.TileOverlays), Sized(packet.TroopStatuses), Sized(packet.BuiltTurns));
    _notes = [.. Sized(packet.TroopNotes).Select(raw => new TroopNote { Raw = raw })];
    _fog.Load(packet);
    _cityNames.Clear();
    foreach (var city in packet.CityNames) _cityNames[city.Index] = city.Name;

    _players.Clear();
    _techTrees.Clear();
    _players.AddRange(packet.Players);
    MyAccountId = myAccountId;
    MyPlayerId = _players.Find(player => player.AccountId == myAccountId)?.PlayerId ?? 0;
    Recount();
  }

  /// <summary>Puts another tile on the board, and remembers where its city is.</summary>
  private void Put(uint index, Tile tile) {
    static bool IsCity(Tile tile) => tile is { Kind: TileKind.Village, City: not 0 };
    var before = Grid[index];
    if (IsCity(before) && !(IsCity(tile) && tile.City == before.City)) _cityPositions.Remove((uint)before.City);
    Grid[index] = tile;
    if (IsCity(tile)) _cityPositions[(uint)tile.City] = Grid.IndexToGridPosition(index);
  }

  public void ApplyUpdate(GameUpdate update) {
    ArgumentNullException.ThrowIfNull(update);
    foreach (var tile in update.Tiles.Where(tile => tile.Index < WorldSize * WorldSize)) {
      Put(tile.Index, new Tile { Raw = tile.Tile });
      Troops.SetRaw(tile.Index, tile.Troop);
      (_overlays[tile.Index], _statuses[tile.Index], _notes[tile.Index].Raw, _builtTurns[tile.Index]) = (tile.Overlay, tile.TroopStatus, tile.TroopNote, tile.BuiltTurn);
    }
    _fog.Lift(update);
    foreach (var city in update.CityNames) _cityNames[city.Index] = city.Name;
    Meet(update.Players);
    Recount();
  }

  public void ApplyTurnStarted(TurnStartedPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);
    (Turn, CurrentPlayerId) = (packet.Turn, packet.PlayerId);
    ApplyUpdate(packet.Update);
  }

  public void ApplyGameOver(GameOverPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);
    (Over, Winner) = (true, packet.Winner);
    Meet(packet.Players);
    Recount();
  }

  private void Meet(List<GamePlayerData> players) {
    foreach (var player in players) {
      var index = _players.FindIndex(known => known.PlayerId == player.PlayerId);
      if (index >= 0) _players[index] = player;
      else _players.Add(player);
      if (MyPlayerId == 0 && player.AccountId == MyAccountId) MyPlayerId = player.PlayerId;
    }
  }

  /// <summary>Whatever has been worked out isn't true any more.</summary>
  private void Recount() {
    (_networks, _tradeRoutes) = (null, null);
    UnactedUnitCount = !IsMyTurn ? 0 : Troops.Troops().Count(unit => unit.Troop.Player == MyPlayerId && this.CanUnitAct(Grid.IndexToGridPosition(unit.Index)));
  }

  // Players ------------------------------------------------------------------------------------------------------------------------------

  public GamePlayerData? GetPlayer(uint playerId) {
    if (playerId == 0) return null;
    // Every tile and every piece asks this again and again. A loop leaves nothing behind that somebody has to clean up.
    foreach (var player in _players) {
      if (player.PlayerId == playerId) return player;
    }
    return null;
  }

  public bool AreTeammates(uint a, uint b) => a != b && GetPlayer(a) is { TeamId: > 0 } one && GetPlayer(b)?.TeamId == one.TeamId;
  public bool AreAllies(uint a, uint b) => a == b || AreTeammates(a, b) || AreAtPeace(a, b);
  private bool AreAtPeace(uint a, uint b) => a != b && GetPlayer(a)?.PeaceAllies.Contains(b) == true;
  public bool HasEmbassy(uint from, uint to) => GetPlayer(from)?.Embassies.Contains(to) == true;
  public bool HasPendingPeaceFrom(uint viewer, uint offerer) => GetPlayer(viewer)?.PendingPeaceFrom.Contains(offerer) == true;
  public bool IsAttackLocked(uint attacker, uint target) => GetPlayer(attacker)?.AttackLockedTargets.Contains(target) == true;

  /// <summary>Whether the server says how many units the cities of a player have. It doesn't tell it at the end either.</summary>
  public bool KnowsUnitsOf(uint owner) => IsSpectator || IsOurs(owner);
  private bool IsOurs(uint player) => player == MyPlayerId || AreTeammates(player, MyPlayerId);

  public TribeType TribeOf(uint playerId) => GetPlayer(playerId) is { } player ? (TribeType)player.Tribe : TribeType.Imperius;
  /// <summary>The paint that somebody plays with. In matches from before 0.5.0 it depends on where they sit.</summary>
  public Color ColorOf(uint playerId) => Palette.Of(playerId, GetPlayer(playerId)?.Paint ?? 0);
  /// <summary>What the pieces of somebody look like, apart from their paint.</summary>
  public Kit KitOf(uint playerId) => GetPlayer(playerId)?.Kit ?? default;
  /// <summary>Which pieces a player has.</summary>
  public Edition EditionOf(uint playerId) => GetPlayer(playerId) is { } player ? Edition.Of(player) : TribeType.Imperius;
  /// <summary>How people live in a city. Whoever takes one from somebody else takes it as it is; at home they live the way they always did.</summary>
  public Edition EditionOf(Tile city) => EditionOf((uint)city.Owner) is var owner && owner.Tribe == city.Biome ? owner : city.Biome;

  /// <summary>What a player has researched, in the tree of its tribe.</summary>
  public TechTree TechTreeOf(uint playerId) {
    var known = GetPlayer(playerId)?.ResearchedTechs ?? [];
    if (_techTrees.TryGetValue(playerId, out var cached) && cached.Known == known.Count) return cached.Tree;
    var tribe = TribeOf(playerId);
    if (!_tribeTrees.TryGetValue(tribe, out var definition)) _tribeTrees[tribe] = definition = _data.TechTree.ForTribe(_data.Tribes[tribe]);
    var tree = new TechTree(definition);
    foreach (var techId in known) tree.Research(techId);
    _techTrees[playerId] = (known.Count, tree);
    return tree;
  }

  public bool Unlocks(int playerId, string techId) => TechTreeOf((uint)playerId).Unlocks(techId);
  public int Income(uint playerId) => Economy.Income(this, (int)playerId);

  // Tiles --------------------------------------------------------------------------------------------------------------------------------

  public bool IsInside(Vector2I pos) => (uint)pos.X < WorldSize && (uint)pos.Y < WorldSize;
  private uint IndexOf(Vector2I pos) => Grid.GridPositionToIndex(pos);

  public TileOverlay GetOverlay(Vector2I position) => IsInside(position) ? (TileOverlay)_overlays[IndexOf(position)] : TileOverlay.None;
  public TroopStatusFlags GetTroopStatus(Vector2I position) => IsInside(position) ? (TroopStatusFlags)_statuses[IndexOf(position)] : TroopStatusFlags.None;
  public TroopNote GetTroopNote(Vector2I position) => IsInside(position) ? _notes[IndexOf(position)] : default;
  public uint GetBuiltTurn(Vector2I position) => IsInside(position) ? _builtTurns[IndexOf(position)] : 0;
  public bool IsCovered(Vector2I position) => GetTroopStatus(position).HasFlag(TroopStatusFlags.Covered);

  public bool HasFog => _fog.IsThere;
  public bool IsTileExplored(uint index) => _fog.IsLifted(index);
  public bool IsTileExplored(Vector2I pos) => IsInside(pos) && _fog.IsLifted(IndexOf(pos));

  /// <summary>Whether there is a ruin in the fog that the player's tribe can feel.</summary>
  public bool SensesRuinAt(Vector2I pos) => IsInside(pos) && !IsTileExplored(pos) && _fog.HasRuin(IndexOf(pos));

  /// <summary>Whether smoke goes up from a tile, because an enemy sits on a city there. In the fog that's all there is to see.</summary>
  public bool SmokesAt(Vector2I pos) => IsInside(pos) && (IsTileExplored(pos) ? GetCityAt(pos) is { Owner: > 0 } && this.IsBesieged((uint)Grid[pos].City) : _fog.Smokes(IndexOf(pos)));

  public bool HasUnexploredNeighbor(Vector2I pos, int radius = 2) => HasFog && this.TilesAround(pos, radius).Any(tile => !IsTileExplored(tile));

  // Cities -------------------------------------------------------------------------------------------------------------------------------

  public CityData? GetCityAt(Vector2I pos) => this.CityAt(pos);

  /// <summary>Where the city is that a unit comes from. Some units have none, and about the ones of the others nobody knows.</summary>
  public Vector2I? HomeOf(Vector2I unit) =>
    IsInside(unit) && Troops[unit] is var troop && troop.IsValid() && troop.City != 0 && KnowsUnitsOf(troop.Player) && _cityPositions.TryGetValue(troop.City, out var home) &&
    Grid[home].Owner == (int)troop.Player ? home : null;

  /// <summary>Where the units are that come from the city on a tile, as far as the player may know, the closest first.</summary>
  public List<Vector2I> UnitsFrom(Vector2I city) {
    if (GetCityAt(city) is not { Owner: > 0 } home || !KnowsUnitsOf((uint)home.Owner)) return [];
    var id = (uint)Grid[city].City;
    return [.. Troops.Troops().Where(unit => unit.Troop.City == id && unit.Troop.Player == (uint)home.Owner)
      .Select(unit => Grid.IndexToGridPosition(unit.Index)).OrderBy(unit => (unit - city).LengthSquared())];
  }

  /// <summary>Tiles that belong to a city.</summary>
  public IEnumerable<Vector2I> TerritoryOf(uint cityId) => cityId == 0 ? [] : TilesWhere(tile => tile.City == (int)cityId && tile.Owner > 0);

  private IEnumerable<Vector2I> TilesWhere(Func<Tile, bool> isIt) {
    for (var index = 0u; index < WorldSize * WorldSize; index++) if (isIt(Grid[index])) yield return Grid.IndexToGridPosition(index);
  }

  /// <summary>The capital of a player, or whatever city of theirs is known.</summary>
  public Vector2I? CapitalOf(uint player) {
    var theirs = _cityPositions.Values.Select(pos => (Pos: pos, City: GetCityAt(pos))).Where(city => city.City?.Owner == (int)player).ToList();
    return theirs.Count == 0 ? null : theirs.Find(city => city.City is { Capital: true }) is { City: not null } capital ? capital.Pos : theirs[0].Pos;
  }

  /// <summary>Where the player is at home: without a city it's any land of theirs.</summary>
  public Vector2I? FindMyCapital() =>
    MyPlayerId == 0 ? null : CapitalOf(MyPlayerId) ?? TilesWhere(tile => tile.Owner == (int)MyPlayerId).Cast<Vector2I?>().FirstOrDefault();

  /// <summary>Whether a city of the player has grown, and waits to know what to give.</summary>
  public bool HasGifts(Vector2I pos) => MyPlayerId != 0 && GetCityAt(pos) is { PendingRewardLevel: >= 2 } city && city.Owner == (int)MyPlayerId;

  /// <summary>A city with something to give: that one if it's one of them, or any other.</summary>
  public Vector2I? FindGifts(Vector2I first) => HasGifts(first) ? first : _cityPositions.Values.Where(HasGifts).Cast<Vector2I?>().FirstOrDefault();

  public uint OwnedCities(uint playerId) => (uint)((IMatch)this).CityIdsOf((int)playerId).Count();

  /// <summary>
  /// The ways over the sea, and below the ground, that join the cities of the player and of the team mates; whoever only
  /// watches sees everybody's.
  /// </summary>
  public IReadOnlyList<(uint Player, TradeRoute Route)> TradeRoutes => _tradeRoutes ??= [.. Networks.SelectMany(trade => trade.Network.Routes.Select(route => (trade.Player, route)))];

  private List<(uint Player, TradeNetwork Network)> Networks => _networks ??= [..
    _players.Where(player => player.Alive && KnowsUnitsOf(player.PlayerId)).Select(player => (player.PlayerId, TradeNetwork.Of(this, (int)player.PlayerId)))];

  /// <summary>Whether the goods of a city that the player knows about go along the road from a tile to the next one.</summary>
  public bool IsHighway(Vector2I from, Vector2I to) => Networks.Exists(trade => trade.Network.Highways.Contains((from, to)));

  // Names --------------------------------------------------------------------------------------------------------------------------------

  /// <summary>What a unit is called: only veterans have a name.</summary>
  public string? VeteranNameAt(Vector2I pos) =>
    IsInside(pos) && Troops[pos] is { Veteran: true } hero && hero.IsValid() && GetTroopNote(pos).Name is > 0 and var number
      ? VeteranNames.NameFor(TribeOf(hero.Player), number, hero.Player, GameId) : null;

  /// <summary>The kind of a unit, with its name if it has one.</summary>
  public string UnitNameAt(Vector2I pos) {
    var kind = UnitWords.NameOf(Troops[pos].Type);
    return VeteranNameAt(pos) is { } name ? $"{name} the {kind}" : kind;
  }

  public string CityNameAt(Vector2I pos) => _cityNames.TryGetValue(IndexOf(pos), out var name) ? name : FirstNameAt(pos);

  /// <summary>What a city was called before somebody had a better idea.</summary>
  public string FirstNameAt(Vector2I pos) => CityNames.NameFor(Grid[pos].Biome, (uint)Grid[pos].City, GameId);

  /// <summary>The cities that somebody has given another name, by their tiles.</summary>
  public IReadOnlyDictionary<uint, string> NewNames => _cityNames;

  /// <summary>A city has another name; without one it's the first one again.</summary>
  public void NameCity(Vector2I pos, string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (!IsInside(pos)) return;
    if (name.Length == 0) _cityNames.Remove(IndexOf(pos));
    else _cityNames[IndexOf(pos)] = name;
  }

  // The match as the rules see it --------------------------------------------------------------------------------------------------------

  bool IMatch.HasLighthouses => FogEnabled;
  TribeType IMatch.TribeOf(int playerId) => TribeOf((uint)playerId);
  int IMatch.StarsOf(int playerId) => GetPlayer((uint)playerId)?.Stars ?? 0;
  CityData? IMatch.FindCity(uint cityId) => _cityPositions.TryGetValue(cityId, out var pos) ? GetCityAt(pos) : null;
  Vector2I? IMatch.FindCityPosition(uint cityId) => _cityPositions.TryGetValue(cityId, out var pos) ? pos : null;
  IEnumerable<uint> IMatch.CityIdsOf(int playerId) => _cityPositions.Where(city => GetCityAt(city.Value)?.Owner == playerId).Select(city => city.Key);
  bool IMatch.AreTeammates(int a, int b) => AreTeammates((uint)a, (uint)b);
  bool IMatch.AreAtPeace(int a, int b) => AreAtPeace((uint)a, (uint)b);
  bool IMatch.IsAttackLocked(int attackerId, int targetId) => IsAttackLocked((uint)attackerId, (uint)targetId);
  /// <summary>Whoever is hiding never gets here: the server keeps it to itself.</summary>
  bool IMatch.IsTroopHiddenFrom(int viewerId, Vector2I position) => false;
  Func<uint, bool> IMatch.ExploredBy(int playerId) => IsOurs((uint)playerId) ? _fog.IsLifted : index => !_fog.HidesFrom(playerId, index);
  Func<uint, bool>? IMatch.HeldFromFog(int playerId) => IsOurs((uint)playerId) ? _fog.Holds : null;

  (uint Known, uint Total) IMatch.TechCountOf(int playerId) =>
    ((uint)(GetPlayer((uint)playerId)?.ResearchedTechs.Count ?? 0), (uint)(Enum.GetValues<BranchType>().Length * SubTreeTech.MAX_NODES));

  PlayerProgress? IMatch.ProgressOf(int playerId) => GetPlayer((uint)playerId) is { } p
    ? new PlayerProgress(p.Kills, p.PeacefulTurns, p.Converts, p.Lighthouses, p.MonumentsReady, p.MonumentsBuilt, this.DiplomacyIncome(p.PlayerId), p is { Alive: true, BotDifficulty: 4 })
    : null;
}
