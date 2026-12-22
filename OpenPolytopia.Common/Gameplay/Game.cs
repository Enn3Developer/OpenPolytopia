namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Runs a single match: player state, turn order, elimination, and game-over rules.</summary>
public partial class Game : IMatch {
  /// <summary>Stars for meeting another player first.</summary>
  private const int FIRST_CONTACT_STARS = 5;

  private readonly Dictionary<int, PlayerState> _playersById;
  private readonly Dictionary<int, int> _turnIndexById;
  private readonly Dictionary<int, uint> _capitalIdByPlayer = [];
  private readonly Dictionary<TribeType, TroopType> _startingUnitByTribe = [];
  private readonly Dictionary<uint, Queue<int>> _pendingRewardQueues = [];
  private readonly TroopNote[] _troopNotes;
  private readonly byte[] _tileOverlays;
  private readonly byte[] _troopStatuses;
  private readonly uint[] _builtTurns;
  private readonly Dictionary<uint, List<uint>> _centipedeChains = [];
  private readonly TroopMovement _movement;

  public Grid Grid { get; }
  public CityManager Cities { get; }
  public TroopManager Troops { get; }
  public BuildingManager Buildings { get; }
  public GameSettings Settings { get; }
  public IReadOnlyList<PlayerState> Players { get; }
  public PlayerState? this[int playerId] => _playersById.GetValueOrDefault(playerId);
  /// <summary>Decides what ruins hold and the like.</summary>
  public Random Random { get; set; } = new();
  public bool HasLighthouses => Settings.FogEnabled;

  public uint Turn { get; private set; }
  public int CurrentPlayer { get; private set; }
  public bool Started { get; private set; }
  public bool Over { get; private set; }
  public int Winner { get; private set; }

  public Game(Grid grid, CityManager cityManager, TroopManager troopManager, TribeManager tribeManager,
    BuildingManager buildingManager, TechTreeDefinition techTreeDefinition, IReadOnlyList<IPlayer> players,
    GameSettings? settings = null) {
    ArgumentNullException.ThrowIfNull(grid);
    ArgumentNullException.ThrowIfNull(cityManager);
    ArgumentNullException.ThrowIfNull(troopManager);
    ArgumentNullException.ThrowIfNull(tribeManager);
    ArgumentNullException.ThrowIfNull(buildingManager);
    ArgumentNullException.ThrowIfNull(techTreeDefinition);
    ArgumentNullException.ThrowIfNull(players);

    if (players.Count is < 2 or > 16)
      throw new ArgumentException($"a game needs 2 to 16 players, got {players.Count}", nameof(players));

    var playerStates = new List<PlayerState>(players.Count);
    var playersById = new Dictionary<int, PlayerState>(players.Count);
    var turnIndexById = new Dictionary<int, int>(players.Count);

    for (var index = 0; index < players.Count; index++) {
      var player = players[index];
      if (player.Id is < 1 or > 16)
        throw new ArgumentException($"player id {player.Id} is out of range; ids must be between 1 and 16",
          nameof(players));
      if (!turnIndexById.TryAdd(player.Id, index))
        throw new ArgumentException($"player id {player.Id} is used by more than one player", nameof(players));

      var tribe = tribeManager[player.Tribe] ??
        throw new ArgumentException($"tribe {player.Tribe} of player {player.Id} isn't registered", nameof(players));

      var state = new PlayerState(player.Id, player.Tribe, tribe.StartingStars,
        techTreeDefinition.CreateTechTree(tribe), player.TeamId, player.BotDifficulty);
      _startingUnitByTribe[player.Tribe] = tribe.StartingUnit;
      playerStates.Add(state);
      playersById.Add(player.Id, state);
    }

    Grid = grid;
    Cities = cityManager;
    Troops = troopManager;
    Buildings = buildingManager;
    Settings = settings ?? new GameSettings();
    Players = playerStates;
    _playersById = playersById;
    _turnIndexById = turnIndexById;
    _troopNotes = new TroopNote[grid.Size * grid.Size];
    _tileOverlays = new byte[grid.Size * grid.Size];
    _troopStatuses = new byte[grid.Size * grid.Size];
    _builtTurns = new uint[grid.Size * grid.Size];
    _movement = new TroopMovement(troopManager, grid);
  }

  public void Start() {
    if (Started) throw new InvalidOperationException("the game already started");
    Started = true;

    foreach (var player in Players) {
      var startingUnit = _startingUnitByTribe.TryGetValue(player.Tribe, out var configured) &&
                         Troops.IsRegistered(configured)
        ? configured
        : TroopType.Warrior;
      foreach (var cityId in CityIdsOf(player.Id).Where(id => Cities[id].Capital)) {
        _capitalIdByPlayer.TryAdd(player.Id, cityId);
        var position = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
        if (player.Tribe == TribeType.Aquarion) {
          foreach (var neighbor in this.NeighborsOf(position)) {
            if (Grid[neighbor].Kind is TileKind.Field or TileKind.Forest or TileKind.Mountain)
              SetOverlay(neighbor, TileOverlay.Flooded);
          }
        }
        Troops.SpawnTroop(position, (uint)player.Id, cityId, startingUnit);
        Cities.ModifyCity(cityId, (ref CityData city) => city.Troops = Math.Min(city.Troops + 1, 31));
        RevealAround(player, position, radius: 2, isStart: true);
      }

      foreach (var cityId in CityIdsOf(player.Id).Where(id => !Cities[id].Capital)) {
        var position = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
        RevealAround(player, position, radius: 1, isStart: true);
      }

      foreach (var (index, _) in Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id)) {
        var position = Grid.IndexToGridPosition(index);
        RevealAround(player, position, radius: 1, isStart: true);
      }
    }

    if (!Settings.FogEnabled) {
      var totalTiles = Grid.Size * Grid.Size;
      foreach (var player in Players) {
        for (var index = 0u; index < totalTiles; index++) player.ExploredTiles.Add(index);
        foreach (var other in Players) {
          if (other.Id != player.Id && !AreTeammates(player.Id, other.Id)) player.MetPlayers.Add(other.Id);
        }
      }
    }

    Turn = 1;
    CurrentPlayer = Players[0].Id;
    BeginTurn(Players[0]);
  }

  public EndTurnResult EndTurn(int playerId) {
    var result = CheckTurn(playerId, out var player);
    if (result != GameActionResult.Ok) return Rejected(result);
    RestIdleTroops(player);
    ThawTroops(playerId);
    AutoResolvePendingRewards(player);
    if (player.LastAttackTurn != Turn) player.PeacefulTurns++;
    CheckTasks();
    CheckGameOver();
    if (Over) return new EndTurnResult(GameActionResult.Ok, Turn, 0, true, Winner);
    return AdvanceTurn();
  }

  public EndTurnResult Resign(int playerId) {
    var result = CheckInGame(playerId, out var player);
    if (result != GameActionResult.Ok) return Rejected(result);

    var wasCurrentPlayer = player.Id == CurrentPlayer;
    Eliminate(player);
    if (Over) return new EndTurnResult(GameActionResult.Ok, Turn, 0, true, Winner);
    return wasCurrentPlayer ? AdvanceTurn() : new EndTurnResult(GameActionResult.Ok, Turn, CurrentPlayer, false, 0);
  }

  /// <summary>The land unit on board of the ship on a tile.</summary>
  public TroopType? CarriedTypeAt(Vector2I position) => GetTroopNote(position).Carried;

  public TroopNote GetTroopNote(Vector2I position) =>
    IsInside(position) ? GetTroopNote(Grid.GridPositionToIndex(position)) : default;

  public TroopNote GetTroopNote(uint index) {
    if (index >= _troopNotes.Length) return default;
    var note = _troopNotes[index];
    if (_centipedeChains.TryGetValue(index, out var segments)) note.Tail = (uint)segments.Count;
    return note;
  }

  public void ModifyTroopNote(Vector2I position, ActionRef<TroopNote> callback) =>
    callback(ref _troopNotes[Grid.GridPositionToIndex(position)]);

  public uint GetBuiltTurn(Vector2I position) =>
    IsInside(position) ? _builtTurns[Grid.GridPositionToIndex(position)] : 0;

  public uint GetBuiltTurn(uint index) => index < _builtTurns.Length ? _builtTurns[index] : 0;

  public byte[] CopyTileOverlays() => [.. _tileOverlays];
  public byte[] CopyTroopStatuses() => [.. _troopStatuses];

  public TileOverlay GetOverlay(Vector2I position) =>
    IsInside(position) ? (TileOverlay)_tileOverlays[Grid.GridPositionToIndex(position)] : TileOverlay.None;

  public TileOverlay GetOverlay(uint index) =>
    index < _tileOverlays.Length ? (TileOverlay)_tileOverlays[index] : TileOverlay.None;

  public void SetOverlay(Vector2I position, TileOverlay overlay) {
    if (IsInside(position)) _tileOverlays[Grid.GridPositionToIndex(position)] = (byte)overlay;
  }

  public TroopStatusFlags GetTroopStatus(Vector2I position) =>
    IsInside(position) ? (TroopStatusFlags)_troopStatuses[Grid.GridPositionToIndex(position)] : TroopStatusFlags.None;

  public TroopStatusFlags GetTroopStatus(uint index) =>
    index < _troopStatuses.Length ? (TroopStatusFlags)_troopStatuses[index] : TroopStatusFlags.None;

  public void SetTroopStatus(Vector2I position, TroopStatusFlags status) {
    if (IsInside(position)) _troopStatuses[Grid.GridPositionToIndex(position)] = (byte)status;
  }

  public IReadOnlyList<Vector2I> GetCentipedeSegments(Vector2I headPosition) {
    if (!IsInside(headPosition)) return [];
    var headIdx = Grid.GridPositionToIndex(headPosition);
    if (!_centipedeChains.TryGetValue(headIdx, out var segments) || segments.Count == 0) return [];
    return [.. segments.Select(Grid.IndexToGridPosition)];
  }

  public int Income(int playerId) => Economy.Income(this, playerId);
  public uint OwnedCities(int playerId) => (uint)CityIdsOf(playerId).Count();

  public bool AreTeammates(int a, int b) =>
    a != b && this[a] is { } pA && this[b] is { } pB && pA.TeamId > 0 && pA.TeamId == pB.TeamId;

  public bool AreAllies(int a, int b) =>
    AreTeammates(a, b) || GetDiplomacyState(a, b) == DiplomacyState.Peace;

  public bool AreAtPeace(int a, int b) => a != b && GetDiplomacyState(a, b) == DiplomacyState.Peace;

  public TribeType TribeOf(int playerId) => this[playerId]?.Tribe ?? TribeType.Imperius;
  public int StarsOf(int playerId) => this[playerId]?.Stars ?? 0;
  public bool Unlocks(int playerId, string techId) => this[playerId]?.TechTree.Unlocks(techId) ?? false;

  public (uint Known, uint Total) TechCountOf(int playerId) {
    var (known, total) = (0u, 0u);
    if (this[playerId] is not { } player) return (known, total);
    foreach (var branch in Enum.GetValues<BranchType>()) {
      foreach (var node in player.TechTree[branch].Nodes) {
        total++;
        if (node.Researched) known++;
      }
    }
    return (known, total);
  }

  public PlayerProgress? ProgressOf(int playerId) => this[playerId] is { } player
    ? new PlayerProgress(player.Kills, player.PeacefulTurns, player.Lighthouses, player.MonumentsReady,
      player.MonumentsBuilt, DiplomacyIncome(playerId), player is { Alive: true, BotDifficulty: 4 })
    : null;

  public CityData? FindCity(uint cityId) => cityId >= 1 && cityId <= Cities.Cities.Count ? Cities[cityId] : null;

  public Vector2I? FindCityPosition(uint cityId) =>
    cityId >= 1 && cityId <= Cities.Cities.Count ? Grid.IndexToGridPosition(Cities.GetIndex(cityId)) : null;

  public Func<uint, bool> ExploredBy(int playerId) => GetVisibleTiles(playerId).Contains;

  public HashSet<uint> GetVisibleTiles(int viewerId) {
    if (this[viewerId] is not { } viewer) return [];
    if (viewer.TeamId == 0) return viewer.ExploredTiles;
    var union = new HashSet<uint>();
    foreach (var player in Players) {
      if (player.TeamId == viewer.TeamId) union.UnionWith(player.ExploredTiles);
    }
    return union;
  }

  public bool IsTroopHiddenFrom(int viewerId, Vector2I position) {
    if (!IsInside(position)) return false;
    var troop = Troops[position];
    if (!troop.IsValid()) return false;
    if (!Troops[troop.Type].Skills.HasSkill(Skill.Hide)) return false;
    if (viewerId == (int)troop.Player || AreTeammates(viewerId, (int)troop.Player)) return false;

    for (var dy = -2; dy <= 2; dy++) {
      for (var dx = -2; dx <= 2; dx++) {
        if (dx == 0 && dy == 0) continue;
        var scanPos = position + new Vector2I(dx, dy);
        if (!IsInside(scanPos)) continue;
        var other = Troops[scanPos];
        if (!other.IsValid()) continue;
        if ((int)other.Player != viewerId && !AreTeammates(viewerId, (int)other.Player)) continue;
        var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (dist <= 1) return false;
        if (Troops[other.Type].Skills.HasSkill(Skill.Detect)) return false;
      }
    }
    return true;
  }

  public IEnumerable<uint> CityIdsOf(int playerId) {
    for (var index = 0; index < Cities.Cities.Count; index++) {
      var cityId = (uint)(index + 1);
      if (Cities[cityId].Owner == playerId) yield return cityId;
    }
  }

  internal GameActionResult CheckTurn(int playerId, out PlayerState player) {
    var result = CheckInGame(playerId, out player);
    if (result != GameActionResult.Ok) return result;
    return playerId == CurrentPlayer ? GameActionResult.Ok : GameActionResult.NotYourTurn;
  }

  internal bool IsInside(Vector2I position) =>
    position.X >= 0 && position.X < (int)Grid.Size && position.Y >= 0 && position.Y < (int)Grid.Size;

  /// <summary>Takes a troop off the board, with its place in its city and the points it was worth.</summary>
  internal void RemoveTroop(uint index, bool promoteSegment = true) {
    var troop = Troops[index];
    if (!troop.IsValid()) return;

    LeaveHome(troop);
    if (this[(int)troop.Player] is { } owner)
      owner.Score.AddScore(ScoreType.LoseTroop(Troops[troop.Type].Cost));

    _troopNotes[index] = default;
    _troopStatuses[index] = 0;
    Troops.DeleteTroop(Grid.IndexToGridPosition(index));

    DetachSegment(index);

    if (_centipedeChains.Remove(index, out var segments) && promoteSegment && Troops.IsRegistered(TroopType.Centipede)) {
      for (var i = 0; i < segments.Count; i++) {
        var segmentIndex = segments[i];
        var segmentTroop = Troops[segmentIndex];
        if (!segmentTroop.IsValid() || segmentTroop.Type != TroopType.Segment || segmentTroop.Player != troop.Player) continue;
        var promotedMaxHp = MaxHpOf(new TroopData { Type = TroopType.Centipede, Veteran = segmentTroop.Veteran });
        Troops.ModifyTroop(segmentIndex, (ref TroopData data) => {
          data.Type = TroopType.Centipede;
          data.Hp = promotedMaxHp;
        });
        if (i + 1 < segments.Count) {
          var remaining = new List<uint>();
          for (var j = i + 1; j < segments.Count; j++) {
            var tailIndex = segments[j];
            var tailTroop = Troops[tailIndex];
            if (tailTroop.IsValid() && tailTroop.Type == TroopType.Segment && tailTroop.Player == troop.Player)
              remaining.Add(tailIndex);
            else
              break;
          }
          if (remaining.Count > 0) _centipedeChains[segmentIndex] = remaining;
        }
        break;
      }
    }
  }

  /// <summary>
  /// Clears the fog around a tile. Discoveries score points and introduce players to each other, except for what a player
  /// already sees at the start; lighthouses stay hidden until somebody goes looking for them.
  /// </summary>
  internal int RevealAround(PlayerState player, Vector2I center, int radius, bool isStart = false) {
    var newlyExplored = 0;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var pos = center + new Vector2I(dx, dy);
        if (!IsInside(pos)) continue;
        var index = Grid.GridPositionToIndex(pos);
        var lighthouse = LighthouseBit(pos);
        if ((isStart && lighthouse != 0) || !player.ExploredTiles.Add(index)) continue;
        newlyExplored++;
        if (isStart) continue;

        player.Score.AddScore(ScoreType.DiscoveredTile);
        var tile = Grid[index];
        if (tile.Owner > 0 && tile.Owner != player.Id) TryMeetPlayer(player, tile.Owner);
        var troop = Troops[index];
        if (troop.IsValid() && troop.Player > 0 && (int)troop.Player != player.Id)
          TryMeetPlayer(player, (int)troop.Player);
        if (lighthouse != 0) FindLighthouse(player, lighthouse);
      }
    }
    return newlyExplored;
  }

  /// <summary>The lighthouse of a corner of the map, as a bit; 0 anywhere else.</summary>
  private uint LighthouseBit(Vector2I position) {
    if (!HasLighthouses) return 0;
    var last = (int)Grid.Size - 1;
    if ((position.X != 0 && position.X != last) || (position.Y != 0 && position.Y != last)) return 0;
    return 1u << ((position.X == 0 ? 0 : 1) + (position.Y == 0 ? 0 : 2));
  }

  /// <summary>Word of the light spreads: the capital grows.</summary>
  private void FindLighthouse(PlayerState player, uint lighthouse) {
    if ((player.Lighthouses & lighthouse) != 0) return;
    player.Lighthouses |= lighthouse;
    var capitalId = ResolveCapitalId(player.Id);
    if (capitalId != 0) AddPopulation(capitalId, 1, player);
  }

  private void TryMeetPlayer(PlayerState discoverer, int otherPlayerId) {
    if (otherPlayerId == discoverer.Id || AreTeammates(discoverer.Id, otherPlayerId) ||
        discoverer.MetPlayers.Contains(otherPlayerId))
      return;
    if (this[otherPlayerId] is not { } other) return;
    discoverer.MetPlayers.Add(otherPlayerId);
    other.MetPlayers.Add(discoverer.Id);
    discoverer.Stars += FIRST_CONTACT_STARS;
  }

  internal int VisionRadiusAt(Vector2I position, TroopType type) {
    var isMountain = Grid[position].Kind == TileKind.Mountain;
    var isScout = Troops.IsRegistered(type) && Troops[type].Skills.HasSkill(Skill.Scout);
    return isMountain || isScout ? 2 : 1;
  }

  internal void MoveTroopAuxState(Vector2I from, Vector2I to) {
    var fromIdx = Grid.GridPositionToIndex(from);
    var toIdx = Grid.GridPositionToIndex(to);
    _troopNotes[toIdx] = _troopNotes[fromIdx];
    _troopNotes[fromIdx] = default;
    _troopStatuses[toIdx] = _troopStatuses[fromIdx];
    _troopStatuses[fromIdx] = 0;
  }

  internal void DetachSegment(uint segmentIdx) {
    uint? emptyHead = null;
    foreach (var (headIdx, segments) in _centipedeChains) {
      var pos = segments.IndexOf(segmentIdx);
      if (pos < 0) continue;
      segments.RemoveRange(pos, segments.Count - pos);
      if (segments.Count == 0) emptyHead = headIdx;
      break;
    }
    if (emptyHead is { } h) _centipedeChains.Remove(h);
  }

  internal void RemoveFromCentipedeChains(uint index) {
    _centipedeChains.Remove(index);
    DetachSegment(index);
  }

  internal void RelocateTroopInCentipedeChains(uint fromIdx, uint toIdx) {
    if (_centipedeChains.Remove(fromIdx, out var segments)) _centipedeChains[toIdx] = segments;
    foreach (var list in _centipedeChains.Values) {
      var pos = list.IndexOf(fromIdx);
      if (pos >= 0) {
        list[pos] = toIdx;
        break;
      }
    }
  }

  internal void MoveCentipedeChain(Vector2I oldHeadPos, Vector2I newHeadPos, PlayerState player) {
    var oldHeadIndex = Grid.GridPositionToIndex(oldHeadPos);
    if (!_centipedeChains.Remove(oldHeadIndex, out var oldSegments)) return;

    var newHeadIndex = Grid.GridPositionToIndex(newHeadPos);
    var newSegments = new List<uint>(oldSegments.Count);
    var previousIndex = oldHeadIndex;

    foreach (var segmentIndex in oldSegments) {
      var segmentTroop = Troops[segmentIndex];
      if (!segmentTroop.IsValid() || segmentTroop.Type != TroopType.Segment || segmentTroop.Player != (uint)player.Id) break;
      if (Troops[previousIndex].IsValid()) break;
      var segmentPosition = Grid.IndexToGridPosition(segmentIndex);
      var previousPosition = Grid.IndexToGridPosition(previousIndex);
      Troops.MoveTroop(segmentPosition, previousPosition);
      MoveTroopAuxState(segmentPosition, previousPosition);
      newSegments.Add(previousIndex);
      previousIndex = segmentIndex;
    }

    if (newSegments.Count > 0) _centipedeChains[newHeadIndex] = newSegments;
  }

  /// <summary>Freezes the water and the enemies around a tile.</summary>
  internal void FreezeAround(PlayerState player, Vector2I center) {
    var changedIce = TryFreezeWater(center);
    foreach (var neighbor in this.NeighborsOf(center)) {
      changedIce |= TryFreezeWater(neighbor);
      var other = Troops[neighbor];
      if (other.IsValid() && !this.AreFriends(player.Id, (int)other.Player))
        AddTroopStatus(neighbor, TroopStatusFlags.Frozen);
    }
    if (changedIce) UpdateCityConnections(player);
  }

  private bool TryFreezeWater(Vector2I position) {
    if (!TroopMovement.IsWater(Grid[position]) || GetOverlay(position) == TileOverlay.Ice) return false;
    SetOverlay(position, TileOverlay.Ice);
    return true;
  }

  internal void AddTroopStatus(Vector2I position, TroopStatusFlags status) =>
    SetTroopStatus(position, GetTroopStatus(position) | status);

  internal void ClearTroopStatus(Vector2I position, TroopStatusFlags status) =>
    SetTroopStatus(position, GetTroopStatus(position) & ~status);

  /// <summary>Fungi are bad company for anybody who isn't from Cymanti.</summary>
  internal void TryApplyFungiPoison(PlayerState player, Vector2I position) {
    if (player.Tribe == TribeType.Cymanti || !Troops[position].IsValid()) return;
    if (Construction.TypeAt(this, position) != BuildingType.Fungi) return;
    var owner = Grid[position].Owner;
    if (owner != 0 && !this.AreFriends(player.Id, owner)) AddTroopStatus(position, TroopStatusFlags.Poisoned);
  }

  /// <summary>Units that did nothing all turn get some health back; healers without a task look after their neighbors.</summary>
  private void RestIdleTroops(PlayerState player) {
    var idle = Troops.Troops()
      .Where(e => e.Troop.Player == (uint)player.Id)
      .Select(e => Grid.IndexToGridPosition(e.Index))
      .Where(position => this.IsFresh(position))
      .ToList();
    foreach (var position in idle) Rest(position);
    foreach (var position in idle) {
      if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Heal)) HealAround(position);
    }
  }

  private void ThawTroops(int playerId) {
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player == (uint)playerId)
        _troopStatuses[index] &= unchecked((byte)~TroopStatusFlags.Frozen);
    }
  }

  internal void Eliminate(PlayerState player) {
    player.Alive = false;
    var troopIndexes = Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id).Select(e => e.Index).ToList();
    foreach (var index in troopIndexes) RemoveTroop(index, promoteSegment: false);
    CleanupDiplomacyForEliminated(player.Id);
    CheckGameOver();
  }

  private void BeginTurn(PlayerState player) {
    OnBeginTurnDiplomacy(player);
    player.Stars += Income(player.Id);
    GrowLand(player);
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != (uint)player.Id) continue;
      Troops.ModifyTroop(index, (ref TroopData data) => data.ResetActions());
      _troopNotes[index].StruckOnce = false;
      GrowUp(index);
    }
    CheckTasks();
  }

  /// <summary>Temples gather followers and sanctuaries call animals out of the woods.</summary>
  private void GrowLand(PlayerState player) {
    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var tile = Grid[index];
      if (tile.Owner != player.Id || tile.Building == 0 || _builtTurns[index] == 0 || Turn <= _builtTurns[index])
        continue;
      var age = Turn - _builtTurns[index];
      var position = Grid.IndexToGridPosition(index);
      if (Construction.IsSanctuary(tile)) {
        if (age % Construction.SANCTUARY_PERIOD == 0) CallAnimal(position);
      }
      else if (Construction.IsTemple(this, position) && Construction.GrowsNow(age)) {
        player.Score.AddScore(ScoreType.TempleGrown);
      }
    }
  }

  private void CallAnimal(Vector2I sanctuary) {
    var forests = this.NeighborsOf(sanctuary)
      .Where(p => Grid[p] is { Kind: TileKind.Forest, Building: 0, Modifier: 0, Ruin: false })
      .ToList();
    if (forests.Count == 0) return;
    Grid.ModifyTile(forests[Random.Next(forests.Count)], (ref Tile t) => t.Modifier = (int)ForestTileModifier.Animal);
  }

  /// <summary>Gives a young unit another turn of age; when it is time it turns into its next form, wounds included.</summary>
  private void GrowUp(uint index) {
    var troop = Troops[index];
    if (Troops[troop.Type].GrowsInto is not { } grown || !Troops.IsRegistered(grown)) return;
    var position = Grid.IndexToGridPosition(index);
    _troopNotes[index].Growth++;
    if (_troopNotes[index].Growth < TileActions.GrowthTurnsOf(this, position)) return;

    var wounds = this.MaxHpAt(position) - Math.Min(troop.Hp, this.MaxHpAt(position));
    _troopNotes[index].Growth = 0;
    Troops.ModifyTroop(index, (ref TroopData data) => data.Type = grown);
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(index, (ref TroopData data) => data.Hp = maxHp > wounds ? maxHp - wounds : 1);
    if (this[(int)troop.Player] is { } owner) RevealAround(owner, position, VisionRadiusAt(position, grown));
  }

  /// <summary>Marks the monuments that players have just earned.</summary>
  internal void CheckTasks() {
    foreach (var player in Players) {
      if (!player.Alive) continue;
      foreach (var wonder in Monuments.All) {
        if ((player.MonumentsReady & Monuments.Bit(wonder)) == 0 && Monuments.IsEarned(this, player.Id, wonder))
          player.MonumentsReady |= Monuments.Bit(wonder);
      }
    }
  }

  internal void CheckGameOver() {
    if (Over) return;
    var alivePlayers = Players.Where(p => p.Alive).ToList();
    var mightOver = alivePlayers.Count <= 1 ||
                    (alivePlayers[0].TeamId > 0 && alivePlayers.All(p => p.TeamId == alivePlayers[0].TeamId));
    var gloryReached = Settings.Mode == GameMode.Glory &&
                       Settings.GloryScoreTarget > 0 &&
                       IsGloryReached();
    if (!mightOver && !gloryReached) return;
    Over = true;
    Winner = WinnerByScore();
  }

  private bool IsGloryReached() {
    foreach (var player in Players) {
      if (!player.Alive) continue;
      if (player.TeamId == 0) {
        if (player.Score.ScoreValue >= Settings.GloryScoreTarget) return true;
      }
      else {
        var teamSize = Players.Count(p => p.TeamId == player.TeamId);
        if (EffectiveScore(player) >= Settings.GloryScoreTarget * teamSize) return true;
      }
    }
    return false;
  }

  private int EffectiveScore(PlayerState player) => player.TeamId > 0
    ? Players.Where(p => p.Alive && p.TeamId == player.TeamId).Sum(p => p.Score.ScoreValue)
    : player.Score.ScoreValue;

  private EndTurnResult AdvanceTurn() {
    var nextIndex = _turnIndexById[CurrentPlayer];
    var wrapped = false;
    do {
      if (++nextIndex >= Players.Count) {
        nextIndex = 0;
        wrapped = true;
      }
    } while (!Players[nextIndex].Alive);

    var newTurn = wrapped ? Turn + 1 : Turn;
    var maxTurns = Settings.EffectiveMaxTurns;
    if (maxTurns > 0 && newTurn > maxTurns) {
      Over = true;
      Winner = WinnerByScore();
      return new EndTurnResult(GameActionResult.Ok, Turn, 0, true, Winner);
    }

    Turn = newTurn;
    CurrentPlayer = Players[nextIndex].Id;
    BeginTurn(Players[nextIndex]);
    return new EndTurnResult(GameActionResult.Ok, Turn, CurrentPlayer, false, 0);
  }

  private int WinnerByScore() {
    PlayerState? best = null;
    var bestEffective = int.MinValue;
    foreach (var player in Players) {
      if (!player.Alive) continue;
      var effective = EffectiveScore(player);
      if (best == null ||
          effective > bestEffective ||
          (effective == bestEffective && player.Score.ScoreValue > best.Score.ScoreValue)) {
        best = player;
        bestEffective = effective;
      }
    }
    return best?.Id ?? 0;
  }

  private GameActionResult CheckInGame(int playerId, out PlayerState player) {
    var found = this[playerId];
    player = found!;
    if (!Started || Over) return GameActionResult.GameOver;
    if (found == null) return GameActionResult.NotInGame;
    return found.Alive ? GameActionResult.Ok : GameActionResult.PlayerEliminated;
  }

  private EndTurnResult Rejected(GameActionResult result) => new(result, Turn, 0, Over, Winner);
}

public readonly record struct EndTurnResult(GameActionResult Result, uint Turn, int NextPlayer, bool GameOver, int Winner);
