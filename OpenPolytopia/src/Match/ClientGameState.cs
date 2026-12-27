namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// What happens if the selected unit goes for a tile; <c>Imagined</c> when it can't right now, and it is only good to know, and
/// <c>Drenches</c> when there is nobody there and only the ground gets wet.
/// </summary>
public readonly record struct AttackTargetInfo(
  Vector2I Position,
  uint ExpectedDamage,
  uint RetaliationDamage,
  bool KillsTarget,
  bool KillsAttacker,
  bool Converts = false,
  bool Imagined = false,
  bool Drenches = false);

/// <summary>What an enemy could do in its next turn: where it could go, and who it could hit.</summary>
public sealed record Threat(HashSet<Vector2I> Reach, List<Vector2I> Targets);

/// <summary>Something that can be built, or could be if it weren't for a reason; <c>TooExpensive</c> means that the only thing missing are coins.</summary>
public readonly record struct BuildOption(
  BuildingType Type,
  string Name,
  uint Cost,
  uint PopulationGain,
  bool Available,
  string? DisabledReason,
  uint StarsPerTurn = 0,
  bool TooExpensive = false);

public readonly record struct TrainOption(
  TroopType Type,
  string Name,
  Troop Stats,
  bool Available,
  string? DisabledReason,
  bool TooExpensive = false);

/// <summary>Something that can be done on a tile; <c>Later</c> means that it only takes waiting for the next turn.</summary>
public readonly record struct TileActionOption(
  TileActionKind Action,
  string Name,
  uint Cost,
  string Description,
  bool Available,
  string? DisabledReason,
  uint StarsGained = 0,
  bool Later = false,
  bool TooExpensive = false);

public readonly record struct TechNodeInfo(
  BranchType Branch,
  int SlotIndex,
  uint Tier,
  string Id,
  string Name,
  string Description,
  uint Cost,
  bool Researched,
  bool CanResearch,
  bool CanAfford,
  uint FullCost = 0);

/// <summary>
/// Client-side mirror of a running match. It answers the same questions as the server's game, so every preview comes from
/// the very rules that will be applied.
/// </summary>
public partial class ClientGameState : IMatch {
  private static readonly BranchType[] _branchTypes = Enum.GetValues<BranchType>();

  private readonly TroopsSerializedData _troopsData;
  private readonly TribeManager _tribes;
  private readonly List<GamePlayerData> _players = [];
  private readonly Dictionary<uint, Vector2I> _cityPositions = [];
  private readonly Dictionary<uint, (int Known, TechTree Tree)> _techTrees = [];
  private readonly Dictionary<TribeType, TechTreeDefinition> _tribeTrees = [];
  private byte[] _fogMask = [];
  private TroopNote[] _troopNotes = [];
  private uint[] _builtTurns = [];
  private HashSet<uint> _sensedRuins = [], _smoke = [];
  /// <summary>Where somebody in the fog makes the units of the player stop.</summary>
  private HashSet<uint> _heldTiles = [];
  /// <summary>Units of the player on land that others have never seen: who they are, one bit each.</summary>
  private Dictionary<uint, uint> _unseenUnits = [];
  /// <summary>What people call their cities, by tile.</summary>
  private readonly Dictionary<uint, string> _cityNames = [];
  private List<(uint Player, TradeNetwork Network)>? _networks;
  private List<(uint Player, TradeRoute Route)>? _tradeRoutes;
  private TroopMovement _movement;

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
  public int UnactedUnitCount { get; private set; }

  public Grid Grid { get; private set; }
  public TroopManager Troops { get; private set; }
  public BuildingManager Buildings { get; }
  public TechTreeDefinition TechTreeDefinition { get; }
  public byte[] TileOverlays { get; private set; } = [];
  public byte[] TroopStatuses { get; private set; } = [];

  public IReadOnlyList<GamePlayerData> Players => _players;
  public GamePlayerData? MyPlayer => GetPlayer(MyPlayerId);
  public GamePlayerData? CurrentPlayer => GetPlayer(CurrentPlayerId);
  public bool IsMyTurn =>
    !Over && !IsSpectator && MyPlayerId != 0 && CurrentPlayerId == MyPlayerId && (MyPlayer?.Alive ?? false);
  public bool HasFog => FogEnabled && _fogMask.Length > 0;

  public ClientGameState() {
    _troopsData = EmbeddedResources.LoadTroops()
      ?? throw new InvalidOperationException("Failed to load embedded troops data.");

    var buildingsData = EmbeddedResources.LoadBuildings()
      ?? throw new InvalidOperationException("Failed to load embedded buildings data.");
    Buildings = new BuildingManager();
    Buildings.RegisterBuildings(buildingsData);

    var techTreeData = EmbeddedResources.LoadTechTree()
      ?? throw new InvalidOperationException("Failed to load embedded tech tree data.");
    TechTreeDefinition = TechTreeDefinition.FromSerializedData(techTreeData);

    var tribesData = EmbeddedResources.LoadTribes()
      ?? throw new InvalidOperationException("Failed to load embedded tribes data.");
    _tribes = new TribeManager();
    _tribes.RegisterTribes(tribesData);

    Grid = new Grid(0);
    Troops = CreateTroopManager(0);
    _movement = new TroopMovement(Troops, Grid);
  }

  /// <summary>Everything about a tile that can be seen from outside.</summary>
  private readonly record struct TileLook(ulong Tile, uint Troop, byte Cover, byte Status, string? Name, bool IsExplored);

  private TileLook LookOf(uint index) => new(Grid[index].Raw, Troops[index].Raw, TileOverlays.ElementAtOrDefault((int)index), TroopStatuses.ElementAtOrDefault((int)index), _cityNames.GetValueOrDefault(index), IsTileExplored(index));

  /// <summary>Loads how a match is now.</summary>
  /// <returns>The tiles that look different than a moment ago; nothing if it was another match, or none, and all of it is new.</returns>
  public IReadOnlyList<uint>? Reload(GameStatePacket packet, uint myAccountId) {
    if (WorldSize == 0 || (GameId, WorldSize) != (packet.GameId, packet.WorldSize)) {
      LoadState(packet, myAccountId);
      return null;
    }
    var before = new TileLook[WorldSize * WorldSize];
    for (var i = 0u; i < before.Length; i++) before[i] = LookOf(i);
    LoadState(packet, myAccountId);
    return [.. Enumerable.Range(0, before.Length).Select(index => (uint)index).Where(index => LookOf(index) != before[index])];
  }

  public void LoadState(GameStatePacket packet, uint myAccountId) {
    ArgumentNullException.ThrowIfNull(packet);

    GameId = packet.GameId;
    WorldSize = packet.WorldSize;
    Turn = packet.Turn;
    CurrentPlayerId = packet.CurrentPlayer;
    MaxTurns = packet.MaxTurns;
    Over = packet.Over;
    Winner = packet.Winner;
    MyAccountId = myAccountId;
    FogEnabled = packet.FogEnabled;
    House = packet.House;
    _cityNames.Clear();
    foreach (var city in packet.CityNames) _cityNames[city.Index] = city.Name;
    IsSpectator = packet.IsSpectator;
    SpectatorDelayed = packet.SpectatorDelayed;

    Grid = new Grid(WorldSize);
    Troops = CreateTroopManager(WorldSize);
    _movement = new TroopMovement(Troops, Grid);
    _cityPositions.Clear();
    _fogMask = packet.FogMask is { Length: > 0 } fog ? [.. fog] : [];

    var cells = WorldSize * WorldSize;
    var tileCount = Math.Min(cells, (uint)packet.Tiles.Length);
    for (var i = 0u; i < tileCount; i++) {
      var tile = new Tile { Raw = packet.Tiles[i] };
      Grid[i] = tile;
      if (tile.Kind == TileKind.Village && tile.City != 0)
        _cityPositions[(uint)tile.City] = Grid.IndexToGridPosition(i);
    }

    var troopCount = Math.Min(cells, (uint)packet.Troops.Length);
    for (var i = 0u; i < troopCount; i++)
      Troops.SetRaw(i, packet.Troops[i]);

    TileOverlays = new byte[cells];
    if (packet.TileOverlays is { Length: > 0 } overlays)
      Array.Copy(overlays, TileOverlays, Math.Min((int)cells, overlays.Length));

    TroopStatuses = new byte[cells];
    if (packet.TroopStatuses is { Length: > 0 } statuses)
      Array.Copy(statuses, TroopStatuses, Math.Min((int)cells, statuses.Length));

    _troopNotes = new TroopNote[cells];
    for (var i = 0; i < Math.Min((int)cells, packet.TroopNotes.Length); i++) _troopNotes[i].Raw = packet.TroopNotes[i];
    _builtTurns = new uint[cells];
    Array.Copy(packet.BuiltTurns, _builtTurns, Math.Min((int)cells, packet.BuiltTurns.Length));
    (_sensedRuins, _smoke) = ([.. packet.SensedRuins], [.. packet.Smoke]);
    ReadHints(packet.HeldTiles, packet.UnseenUnits);

    _players.Clear();
    _techTrees.Clear();
    _players.AddRange(packet.Players);
    MyPlayerId = _players.FirstOrDefault(p => p.AccountId == myAccountId)?.PlayerId ?? 0;
    RefreshCachedState();
  }

  public void ApplyUpdate(GameUpdate update) {
    ArgumentNullException.ThrowIfNull(update);

    var cells = Grid.Size * Grid.Size;
    foreach (var tileUpdate in update.Tiles) {
      if (tileUpdate.Index >= cells) continue;

      var oldTile = Grid[tileUpdate.Index];
      var newTile = new Tile { Raw = tileUpdate.Tile };
      var position = Grid.IndexToGridPosition(tileUpdate.Index);

      if (oldTile.Kind == TileKind.Village && oldTile.City != 0 &&
          (newTile.Kind != TileKind.Village || newTile.City != oldTile.City))
        _cityPositions.Remove((uint)oldTile.City);

      Grid[tileUpdate.Index] = newTile;
      Troops.SetRaw(tileUpdate.Index, tileUpdate.Troop);
      if (tileUpdate.Index < TileOverlays.Length)
        TileOverlays[tileUpdate.Index] = tileUpdate.Overlay;
      if (tileUpdate.Index < TroopStatuses.Length)
        TroopStatuses[tileUpdate.Index] = tileUpdate.TroopStatus;
      if (tileUpdate.Index < _troopNotes.Length) _troopNotes[tileUpdate.Index].Raw = tileUpdate.TroopNote;
      if (tileUpdate.Index < _builtTurns.Length) _builtTurns[tileUpdate.Index] = tileUpdate.BuiltTurn;

      // The server only talks about tiles that somebody on this side has seen.
      if (HasFog) {
        var byteIndex = (int)(tileUpdate.Index >> 3);
        if (byteIndex < _fogMask.Length)
          _fogMask[byteIndex] |= (byte)(1 << (int)(tileUpdate.Index & 7));
      }

      if (newTile.Kind == TileKind.Village && newTile.City != 0)
        _cityPositions[(uint)newTile.City] = position;
    }

    foreach (var city in update.CityNames) _cityNames[city.Index] = city.Name;
    (_sensedRuins, _smoke) = ([.. update.SensedRuins], [.. update.Smoke]);
    ReadHints(update.HeldTiles, update.UnseenUnits);
    UpdatePlayers(update.Players);
    RefreshCachedState();
  }

  /// <summary>What the fog hides from the player, and still has something to say about their units.</summary>
  private void ReadHints(uint[] held, uint[] unseen) => (_heldTiles, _unseenUnits) = ([.. held], unseen.ToDictionary(entry => entry >> 16, entry => entry & 0xFFFF));

  public void ApplyTurnStarted(TurnStartedPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);

    Turn = packet.Turn;
    CurrentPlayerId = packet.PlayerId;
    ApplyUpdate(packet.Update);
  }

  public void ApplyGameOver(GameOverPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);

    Over = true;
    Winner = packet.Winner;
    UpdatePlayers(packet.Players);
    RefreshCachedState();
  }

  public GamePlayerData? GetPlayer(uint playerId) {
    if (playerId == 0) return null;
    for (var i = 0; i < _players.Count; i++) {
      if (_players[i].PlayerId == playerId) return _players[i];
    }
    return null;
  }

  /// <summary>Whether the server says how many units the cities of a player have. It doesn't tell it at the end either.</summary>
  public bool KnowsUnitsOf(uint owner) => IsSpectator || owner == MyPlayerId || AreTeammates(owner, MyPlayerId);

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

  public bool AreTeammates(uint a, uint b) =>
    a != b && GetPlayer(a) is { TeamId: > 0 } playerA && GetPlayer(b) is { } playerB &&
    playerA.TeamId == playerB.TeamId;

  public bool AreAllies(uint a, uint b) =>
    a == b || AreTeammates(a, b) || (GetPlayer(a)?.PeaceAllies.Contains(b) ?? false);

  public bool HasEmbassy(uint from, uint to) =>
    GetPlayer(from)?.Embassies.Contains(to) ?? false;

  public bool HasPendingPeaceFrom(uint viewer, uint offerer) =>
    GetPlayer(viewer)?.PendingPeaceFrom.Contains(offerer) ?? false;

  public bool IsAttackLocked(uint attacker, uint target) =>
    GetPlayer(attacker)?.AttackLockedTargets.Contains(target) ?? false;

  /// <summary>What another embassy costs this player.</summary>
  public int EmbassyCost => Economy.EmbassyCost(MyPlayer?.Embassies.Count ?? 0);

  public bool CanEstablishEmbassy(uint targetId) =>
    IsMyTurn && !IsSpectator && MyPlayer is { Alive: true } me && targetId != MyPlayerId &&
    GetPlayer(targetId) is { Alive: true } && !AreTeammates(MyPlayerId, targetId) &&
    Unlocks((int)MyPlayerId, TechIds.DIPLOMACY) && !HasEmbassy(MyPlayerId, targetId) &&
    !IsAttackLocked(MyPlayerId, targetId) && me.Stars >= EmbassyCost;

  public bool CanOfferPeace(uint targetId) =>
    IsMyTurn && !IsSpectator && MyPlayer is { Alive: true } && targetId != MyPlayerId &&
    GetPlayer(targetId) is { Alive: true } && !AreAllies(MyPlayerId, targetId) &&
    !HasPendingPeaceFrom(MyPlayerId, targetId) && !HasPendingPeaceFrom(targetId, MyPlayerId) &&
    Unlocks((int)MyPlayerId, TechIds.DIPLOMACY);

  public bool CanAcceptPeace(uint targetId) =>
    IsMyTurn && !IsSpectator && targetId != MyPlayerId &&
    GetPlayer(targetId) is { Alive: true } && HasPendingPeaceFrom(MyPlayerId, targetId);

  public bool CanBreakPeace(uint targetId) =>
    IsMyTurn && !IsSpectator && targetId != MyPlayerId && !AreTeammates(MyPlayerId, targetId) &&
    (MyPlayer?.PeaceAllies.Contains(targetId) ?? false);

  public bool IsInside(Vector2I pos) =>
    pos.X >= 0 && pos.X < (int)WorldSize && pos.Y >= 0 && pos.Y < (int)WorldSize;

  public TileOverlay GetOverlay(Vector2I pos) {
    if (!IsInside(pos)) return TileOverlay.None;
    var index = Grid.GridPositionToIndex(pos);
    return index < TileOverlays.Length ? (TileOverlay)TileOverlays[index] : TileOverlay.None;
  }

  public TroopStatusFlags GetTroopStatus(Vector2I pos) {
    if (!IsInside(pos)) return TroopStatusFlags.None;
    var index = Grid.GridPositionToIndex(pos);
    return index < TroopStatuses.Length ? (TroopStatusFlags)TroopStatuses[index] : TroopStatusFlags.None;
  }

  public bool IsTileExplored(uint index) {
    if (!HasFog) return true;
    var byteIndex = (int)(index >> 3);
    return byteIndex < _fogMask.Length && (_fogMask[byteIndex] & (1 << (int)(index & 7))) != 0;
  }

  public bool IsTileExplored(Vector2I pos) =>
    IsInside(pos) && IsTileExplored(Grid.GridPositionToIndex(pos));

  /// <summary>Whether there is a ruin in the fog that the player's tribe can feel.</summary>
  public bool SensesRuinAt(Vector2I pos) =>
    IsInside(pos) && !IsTileExplored(pos) && _sensedRuins.Contains(Grid.GridPositionToIndex(pos));

  /// <summary>Whether smoke goes up from a tile, because an enemy sits on a city there. In the fog that's all there is to see.</summary>
  public bool SmokesAt(Vector2I pos) => IsInside(pos) && (IsTileExplored(pos) ? GetCityAt(pos) is { Owner: > 0 } && this.IsBesieged((uint)Grid[pos].City) : _smoke.Contains(Grid.GridPositionToIndex(pos)));

  public bool HasUnexploredNeighbor(Vector2I pos, int radius = 2) {
    if (!HasFog || radius < 0 || WorldSize == 0) return false;

    var maxCoord = (int)WorldSize - 1;
    var minX = Math.Max(0, pos.X - radius);
    var maxX = Math.Min(maxCoord, pos.X + radius);
    var minY = Math.Max(0, pos.Y - radius);
    var maxY = Math.Min(maxCoord, pos.Y + radius);

    for (var y = minY; y <= maxY; y++) {
      for (var x = minX; x <= maxX; x++) {
        if (!IsTileExplored(Grid.GridPositionToIndex(x, y))) return true;
      }
    }

    return false;
  }

  public CityData? GetCityAt(Vector2I pos) {
    if (!IsInside(pos)) return null;
    var tile = Grid[pos];
    return tile.Kind == TileKind.Village && tile.City != 0 ? tile.GetCustomData<CityData>() : null;
  }

  /// <summary>What a unit is called: only veterans have a name.</summary>
  public string? VeteranNameAt(Vector2I pos) =>
    IsInside(pos) && Troops[pos] is { Veteran: true } hero && hero.IsValid() && GetTroopNote(pos).Name is > 0 and var number
      ? VeteranNames.NameFor(TribeOf(hero.Player), number, hero.Player, GameId) : null;

  /// <summary>The kind of a unit, with its name if it has one.</summary>
  public string UnitNameAt(Vector2I pos) {
    var kind = TechCatalog.TroopDisplayName(Troops[pos].Type);
    return VeteranNameAt(pos) is { } name ? $"{name} the {kind}" : kind;
  }

  public string CityNameAt(Vector2I pos) => _cityNames.TryGetValue(Grid.GridPositionToIndex(pos), out var name) ? name : FirstNameAt(pos);

  /// <summary>The cities that somebody has given another name, by their tiles.</summary>
  public IReadOnlyDictionary<uint, string> NewNames => _cityNames;

  /// <summary>What a city was called before somebody had a better idea.</summary>
  public string FirstNameAt(Vector2I pos) => CityNames.NameFor(Grid[pos].Biome, (uint)Grid[pos].City, GameId);

  /// <summary>A city has another name; without one it's the first one again.</summary>
  public void NameCity(Vector2I pos, string name) {
    if (!IsInside(pos)) return;
    if (name.Length == 0) _cityNames.Remove(Grid.GridPositionToIndex(pos));
    else _cityNames[Grid.GridPositionToIndex(pos)] = name;
  }

  public CityData? GetCityById(uint cityId) =>
    _cityPositions.TryGetValue(cityId, out var pos) ? GetCityAt(pos) : null;

  /// <summary>The capital of a player, or whatever city of theirs is known.</summary>
  public Vector2I? CapitalOf(uint player) {
    Vector2I? home = null;
    foreach (var pos in _cityPositions.Values) {
      if (GetCityAt(pos) is not { } city || city.Owner != (int)player) continue;
      if (city.Capital) return pos;
      home ??= pos;
    }
    return home;
  }

  /// <summary>Where the player is at home: without a city it's any land of theirs.</summary>
  public Vector2I? FindMyCapital() {
    if (MyPlayerId == 0) return null;
    if (CapitalOf(MyPlayerId) is { } home) return home;
    var cells = Grid.Size * Grid.Size;
    for (var i = 0u; i < cells; i++) {
      if (Grid[i].Owner == (int)MyPlayerId) return Grid.IndexToGridPosition(i);
    }

    return null;
  }

  /// <summary>Whether a city of the player has grown, and waits to know what to give.</summary>
  public bool HasGifts(Vector2I pos) => MyPlayerId != 0 && GetCityAt(pos) is { PendingRewardLevel: >= 2 } city && city.Owner == (int)MyPlayerId;

  /// <summary>A city with something to give: that one if it's one of them, or any other.</summary>
  public Vector2I? FindGifts(Vector2I first) => HasGifts(first) ? first : _cityPositions.Values.Where(HasGifts).Cast<Vector2I?>().FirstOrDefault();

  public uint OwnedCities(uint playerId) => (uint)((IMatch)this).CityIdsOf((int)playerId).Count();

  public int Income(uint playerId) => Economy.Income(this, (int)playerId);

  public int DiplomacyIncome(uint playerId) {
    if (GetPlayer(playerId) is not { Alive: true } player) return 0;
    var income = 0;

    foreach (var p in _players) {
      if (!p.Alive) continue;
      foreach (var targetId in p.Embassies) {
        if (p.PlayerId != playerId && targetId != playerId) continue;
        if (GetPlayer(targetId)?.Alive != true) continue;
        income += p.PeaceAllies.Contains(targetId) ? 4 : 2;
      }
    }

    foreach (var allyId in player.PeaceAllies) {
      if (allyId != playerId && GetPlayer(allyId)?.Alive == true)
        income += 2;
    }

    return income;
  }

  private TroopManager CreateTroopManager(uint size) {
    var manager = new TroopManager(size);
    manager.RegisterTroops(_troopsData);
    return manager;
  }

  private void UpdatePlayers(List<GamePlayerData> updated) {
    foreach (var player in updated) {
      var index = _players.FindIndex(p => p.PlayerId == player.PlayerId);
      if (index >= 0) _players[index] = player;
      else _players.Add(player);

      if (MyPlayerId == 0 && player.AccountId == MyAccountId)
        MyPlayerId = player.PlayerId;
    }
  }

  /// <summary>
  /// The ways over the sea, and below the ground, that join the cities of the player and of the team mates; whoever only
  /// watches sees everybody's.
  /// </summary>
  public IReadOnlyList<(uint Player, TradeRoute Route)> TradeRoutes => _tradeRoutes ??= [.. Networks.SelectMany(trade => trade.Network.Routes.Select(route => (trade.Player, route)))];

  private List<(uint Player, TradeNetwork Network)> Networks => _networks ??= [..
    _players.Where(player => player.Alive && KnowsUnitsOf(player.PlayerId)).Select(player => (player.PlayerId, TradeNetwork.Of(this, (int)player.PlayerId)))];

  /// <summary>The paint that somebody plays with. In matches from before 0.5.0 it depends on where they sit.</summary>
  public Color ColorOf(uint playerId) => TechCatalog.ColorOf(playerId, GetPlayer(playerId)?.Paint ?? 0);

  /// <summary>What the pieces of somebody look like, apart from their paint.</summary>
  public Kit KitOf(uint playerId) => GetPlayer(playerId)?.Kit ?? default;

  /// <summary>Whether the goods of a city that the player knows about go along the road from a tile to the next one.</summary>
  public bool IsHighway(Vector2I from, Vector2I to) => Networks.Exists(trade => trade.Network.Highways.Contains((from, to)));

  private void RefreshCachedState() {
    (_networks, _tradeRoutes) = (null, null);
    UnactedUnitCount = 0;
    if (!IsMyTurn) return;
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player == MyPlayerId && CanUnitAct(Grid.IndexToGridPosition(index))) UnactedUnitCount++;
    }
  }

  // The match as the rules see it ----------------------------------------------------------------------------------

  /// <summary>What a player has researched, in the tree of its tribe.</summary>
  public TechTree TechTreeOf(uint playerId) {
    var player = GetPlayer(playerId);
    var known = player?.ResearchedTechs ?? [];
    if (_techTrees.TryGetValue(playerId, out var cached) && cached.Known == known.Count) return cached.Tree;

    var tribe = player != null ? (TribeType)player.Tribe : TribeType.Imperius;
    if (!_tribeTrees.TryGetValue(tribe, out var definition))
      _tribeTrees[tribe] = definition = TechTreeDefinition.ForTribe(_tribes[tribe]);
    var tree = new TechTree(definition);
    foreach (var techId in known) tree.Research(techId);
    _techTrees[playerId] = (known.Count, tree);
    return tree;
  }

  public bool Unlocks(int playerId, string techId) => TechTreeOf((uint)playerId).Unlocks(techId);

  public TroopNote GetTroopNote(Vector2I pos) =>
    IsInside(pos) && Grid.GridPositionToIndex(pos) is var index && index < _troopNotes.Length ? _troopNotes[index] : default;

  public uint GetBuiltTurn(Vector2I pos) =>
    IsInside(pos) && Grid.GridPositionToIndex(pos) is var index && index < _builtTurns.Length ? _builtTurns[index] : 0;

  /// <summary>Which pieces a player has.</summary>
  public Edition EditionOf(uint playerId) => GetPlayer(playerId) is { } player ? Edition.Of(player) : TribeType.Imperius;
  /// <summary>How people live in a city. Whoever takes one from somebody else takes it as it is; at home they live the way they always did.</summary>
  public Edition EditionOf(Tile city) => EditionOf((uint)city.Owner) is var owner && owner.Tribe == city.Biome ? owner : city.Biome;

  public TribeType TribeOf(uint playerId) =>
    GetPlayer(playerId) is { } player ? (TribeType)player.Tribe : TribeType.Imperius;

  bool IMatch.HasLighthouses => FogEnabled;
  TribeType IMatch.TribeOf(int playerId) => TribeOf((uint)playerId);
  int IMatch.StarsOf(int playerId) => GetPlayer((uint)playerId)?.Stars ?? 0;
  CityData? IMatch.FindCity(uint cityId) => GetCityById(cityId);
  Vector2I? IMatch.FindCityPosition(uint cityId) => _cityPositions.TryGetValue(cityId, out var pos) ? pos : null;
  bool IMatch.AreTeammates(int a, int b) => AreTeammates((uint)a, (uint)b);
  bool IMatch.AreAtPeace(int a, int b) => a != b && (GetPlayer((uint)a)?.PeaceAllies.Contains((uint)b) ?? false);
  bool IMatch.IsAttackLocked(int attackerId, int targetId) => IsAttackLocked((uint)attackerId, (uint)targetId);
  /// <summary>Whoever is hiding never gets here: the server keeps it to itself.</summary>
  bool IMatch.IsTroopHiddenFrom(int viewerId, Vector2I position) => false;
  Func<uint, bool> IMatch.ExploredBy(int playerId) =>
    playerId == (int)MyPlayerId || AreTeammates((uint)playerId, MyPlayerId)
      ? IsTileExplored
      : index => !_unseenUnits.TryGetValue(index, out var blind) || (blind & (1u << (playerId - 1))) == 0;

  public bool IsCovered(Vector2I position) => GetTroopStatus(position).HasFlag(TroopStatusFlags.Covered);
  Func<uint, bool>? IMatch.HeldFromFog(int playerId) => playerId == (int)MyPlayerId || AreTeammates((uint)playerId, MyPlayerId) ? _heldTiles.Contains : null;

  IEnumerable<uint> IMatch.CityIdsOf(int playerId) {
    foreach (var (cityId, pos) in _cityPositions) {
      if (GetCityAt(pos) is { } city && city.Owner == playerId) yield return cityId;
    }
  }

  (uint Known, uint Total) IMatch.TechCountOf(int playerId) =>
    ((uint)(GetPlayer((uint)playerId)?.ResearchedTechs.Count ?? 0), (uint)(_branchTypes.Length * SubTreeTech.MAX_NODES));

  PlayerProgress? IMatch.ProgressOf(int playerId) => GetPlayer((uint)playerId) is { } p
    ? new PlayerProgress(p.Kills, p.PeacefulTurns, p.Converts, p.Lighthouses, p.MonumentsReady, p.MonumentsBuilt,
      DiplomacyIncome(p.PlayerId), p is { Alive: true, BotDifficulty: 4 })
    : null;
}
