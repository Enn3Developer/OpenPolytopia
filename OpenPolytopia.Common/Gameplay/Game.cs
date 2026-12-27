namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Runs a single match: player state, turn order, elimination, and game-over rules.</summary>
public partial class Game : IMatch {
  private const int MOST_PLAYERS = 16;

  private readonly Dictionary<int, PlayerState> _playersById = [];
  private readonly Dictionary<int, int> _turnIndexById = [];
  private readonly Dictionary<int, uint> _capitalIdByPlayer = [];
  private readonly Dictionary<uint, Queue<int>> _pendingRewardQueues = [];
  private readonly TroopNote[] _troopNotes;
  private readonly byte[] _tileOverlays;
  private readonly byte[] _troopStatuses;
  private readonly uint[] _builtTurns;
  private readonly TroopMovement _movement;

  public Grid Grid { get; }
  public CityManager Cities { get; }
  public TroopManager Troops { get; }
  public GameData Data { get; }
  public BuildingCatalog Buildings => Data.Buildings;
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

  /// <summary>Some people sit down at a board that has been laid out for them.</summary>
  public Game(Grid grid, CityManager cities, TroopManager troops, GameData data, IReadOnlyList<IPlayer> players,
    GameSettings? settings = null) : this(grid, cities, troops, data, settings ?? new GameSettings(), Seat(players, data)) { }

  private Game(Grid grid, CityManager cities, TroopManager troops, GameData data, GameSettings settings, List<PlayerState> players) {
    ArgumentNullException.ThrowIfNull(grid);
    ArgumentNullException.ThrowIfNull(cities);
    ArgumentNullException.ThrowIfNull(troops);
    if (players.Count is < 2 or > MOST_PLAYERS)
      throw new ArgumentException($"a game needs 2 to {MOST_PLAYERS} players, got {players.Count}", nameof(players));
    foreach (var player in players) {
      if (player.Id is < 1 or > MOST_PLAYERS)
        throw new ArgumentException($"player id {player.Id} is out of range; ids must be between 1 and {MOST_PLAYERS}", nameof(players));
      if (!_playersById.TryAdd(player.Id, player))
        throw new ArgumentException($"player id {player.Id} is used by more than one player", nameof(players));
      _turnIndexById.Add(player.Id, _turnIndexById.Count);
    }

    (Grid, Cities, Troops, Data, Settings, Players) = (grid, cities, troops, data, settings, players);
    var tiles = grid.Size * grid.Size;
    (_troopNotes, _tileOverlays, _troopStatuses, _builtTurns) = (new TroopNote[tiles], new byte[tiles], new byte[tiles], new uint[tiles]);
    _movement = new TroopMovement(troops, grid);
  }

  private static List<PlayerState> Seat(IReadOnlyList<IPlayer> players, GameData data) {
    ArgumentNullException.ThrowIfNull(players);
    ArgumentNullException.ThrowIfNull(data);
    return [.. players.Select(player => {
      var tribe = TribeOf(player.Tribe, player.Id, data);
      return new PlayerState(player.Id, player.Tribe, tribe.StartingStars, data.TechTree.CreateTechTree(tribe), player.TeamId,
        player.BotDifficulty);
    })];
  }

  private static Tribe TribeOf(TribeType type, int playerId, GameData data) =>
    data.Tribes[type] ?? throw new ArgumentException($"player {playerId} has a tribe that doesn't exist: {type}", nameof(type));

  public void Start() {
    if (Started) throw new InvalidOperationException("the game already started");
    Started = true;
    PrepareLand();

    foreach (var player in Players) {
      var tribe = Data.Tribes[player.Tribe]!;
      foreach (var cityId in CityIdsOf(player.Id).Where(id => Cities[id].Capital)) {
        _capitalIdByPlayer.TryAdd(player.Id, cityId);
        var position = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
        if (player.Tribe.BringsFrost()) {
          foreach (var neighbor in this.NeighborsOf(position)) Freeze(neighbor, player.Tribe);
        }
        Troops.SpawnTroop(position, (uint)player.Id, cityId, tribe.StartingUnit);
        Cities.ModifyCity(cityId, (ref CityData city) => city.Troops++);
        if (tribe.StartingLevel is { } level) Cities.ModifyCity(cityId, (ref CityData city) => city.Level = level);
        if (Settings.House.Has(HouseRules.BigBrother)) BringBigBrother(player, position);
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

  /// <summary>Wherever Aquarion are at home the land is under water, except for the mountains and the cities.</summary>
  private void PrepareLand() {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (Grid[index] is { Kind: TileKind.Field or TileKind.Forest } tile && tile.Biome.LivesInWater())
        SetOverlay(Grid.IndexToGridPosition(index), TileOverlay.Flooded);
    }
  }

  public EndTurnResult EndTurn(int playerId) {
    var result = CheckTurn(playerId, out var player);
    if (result != GameActionResult.Ok) return Rejected(result);
    RestIdleTroops(player);
    SootheByMycelium(player);
    ThawTroops(playerId);
    ClearDecay(player);
    AutoResolvePendingRewards(player);
    // Nobody counts the turns before they have learned what they are good for.
    if (player.LastAttackTurn != Turn && player.TechTree.Unlocks(TechIds.MEDITATION)) player.PeacefulTurns++;
    Settle();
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
    (note.Tail, note.Dragged) = PlaceInCentipede(index);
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
    ? new PlayerProgress(player.Kills, player.PeacefulTurns, player.Converts, player.Lighthouses, player.MonumentsReady,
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

  /// <summary>The ruins that a player can tell from the fog over them: magic calls to the Elyrion, and to nobody else.</summary>
  public IEnumerable<uint> SensedRuins(int playerId) {
    if (this[playerId] is not { } player || !player.Tribe.FeelsMagic()) yield break;
    var seen = GetVisibleTiles(playerId);
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (Grid[index].Ruin && !seen.Contains(index)) yield return index;
    }
  }

  /// <summary>
  /// Cities in the fog that an enemy is sitting on. The smoke can be seen from the other end of the map, and it's all that a player gets to know: not
  /// whose city it is, and not who is there. Whoever hides doesn't light a fire.
  /// </summary>
  public IEnumerable<uint> SmokeInTheFog(int playerId) {
    if (this[playerId] is null) yield break;
    var seen = GetVisibleTiles(playerId);
    foreach (var index in Cities.Cities) {
      if (!seen.Contains(index) && this.IsBesieged((uint)Grid[index].City) && !IsTroopHiddenFrom(playerId, Grid.IndexToGridPosition(index))) yield return index;
    }
  }

  public bool IsCovered(Vector2I position) => IsInside(position) && Troops[position].IsValid() && Combat.KnowsTheGround(this, position);

  /// <summary>This one knows where everybody is.</summary>
  public Func<uint, bool>? HeldFromFog(int playerId) => null;

  /// <summary>
  /// The tiles that a player has seen where their units have to stop, because of somebody next to them who is still in the fog.
  /// It's all they get to know.
  /// </summary>
  public HashSet<uint> TilesHeldFromFog(int playerId) {
    var held = new HashSet<uint>();
    if (this[playerId] is null) return held;
    var seen = GetVisibleTiles(playerId);
    foreach (var (index, troop) in Troops.Troops()) {
      if (seen.Contains(index) || troop.Type == TroopType.Segment || this.AreFriends(playerId, (int)troop.Player)) continue;
      var position = Grid.IndexToGridPosition(index);
      if (IsTroopHiddenFrom(playerId, position)) continue;
      foreach (var neighbor in this.NeighborsOf(position)) {
        if (Grid.GridPositionToIndex(neighbor) is var tile && seen.Contains(tile)) held.Add(tile);
      }
    }
    return held;
  }

  /// <summary>
  /// Where the units of a player stand on land that others have never seen: they don't strike back at what comes out of the fog. Every
  /// number is a tile, and in its lower half there is a bit for everybody who doesn't know it. That is only said of opponents with a unit
  /// that the player can see, and that this one could hit from where it is: where the others have been is their own business.
  /// </summary>
  public IEnumerable<uint> UnseenUnits(int playerId) {
    var seen = GetVisibleTiles(playerId);
    var known = new Dictionary<int, HashSet<uint>>();
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != (uint)playerId) continue;
      var (position, range) = (Grid.IndexToGridPosition(index), (int)Troops[troop.Type].Range);
      var blind = 0u;
      for (var dy = -range; dy <= range; dy++) {
        for (var dx = -range; dx <= range; dx++) {
          var at = position + new Vector2I(dx, dy);
          if (!IsInside(at) || !Troops[at].IsValid() || !seen.Contains(Grid.GridPositionToIndex(at)) || IsTroopHiddenFrom(playerId, at)) continue;
          var other = (int)Troops[at].Player;
          if (this.AreFriends(playerId, other)) continue;
          if (!known.TryGetValue(other, out var tiles)) known[other] = tiles = GetVisibleTiles(other);
          if (!tiles.Contains(index)) blind |= 1u << (other - 1);
        }
      }
      if (blind != 0) yield return (index << 16) | blind;
    }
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

  /// <summary>Takes a troop off the board, with its place in its city.</summary>
  internal void RemoveTroop(uint index, bool tailGoesOn = true) {
    var troop = Troops[index];
    if (!troop.IsValid()) return;

    LeaveHome(troop);
    _troopNotes[index] = default;
    _troopStatuses[index] = 0;
    Troops.DeleteTroop(Grid.IndexToGridPosition(index));

    var behind = CutTail(index);
    if (tailGoesOn && behind.Count > 0) GrowHead(behind);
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
        var lighthouse = Monuments.LighthouseAt(this, pos);
        if ((isStart && lighthouse != 0) || !player.ExploredTiles.Add(index)) continue;
        newlyExplored++;
        if (isStart) continue;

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

  /// <summary>Word of the light spreads: the capital grows, and so do the ones of the team mates, who see it too.</summary>
  private void FindLighthouse(PlayerState finder, uint lighthouse) {
    foreach (var player in Players) {
      if (!player.Alive || (player.Lighthouses & lighthouse) != 0 ||
          (player != finder && !AreTeammates(player.Id, finder.Id)))
        continue;
      player.Lighthouses |= lighthouse;
      if (HeartOf(player) is > 0 and var heart) AddPopulation(heart, 1);
    }
  }

  private void TryMeetPlayer(PlayerState discoverer, int otherPlayerId) {
    if (otherPlayerId == discoverer.Id || AreTeammates(discoverer.Id, otherPlayerId) ||
        discoverer.MetPlayers.Contains(otherPlayerId))
      return;
    if (this[otherPlayerId] is not { } other) return;
    discoverer.MetPlayers.Add(otherPlayerId);
    other.MetPlayers.Add(discoverer.Id);
    discoverer.Stars += Points.StarsForMeeting(other.Score);
  }

  internal int VisionRadiusAt(Vector2I position, TroopType type) {
    var isMountain = Grid[position].Kind == TileKind.Mountain;
    var isScout = Troops[type].Skills.HasSkill(Skill.Scout);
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

  /// <summary>
  /// Freezes a tile and whatever is around it: water, land and enemies. On land the cold stops at the borders of an enemy. Whoever does
  /// this to somebody hasn't been peaceful, so it only happens to those who could be attacked just as well.
  /// </summary>
  internal void FreezeAround(PlayerState player, Vector2I center) {
    foreach (var tile in this.NeighborsOf(center).Append(center)) {
      if (Grid[tile].Owner == 0 || this.AreFriends(player.Id, Grid[tile].Owner)) Freeze(tile, player.Tribe);
      else FreezeWater(tile);
    }
    var victims = EnemiesAround(player.Id, center);
    foreach (var victim in victims) AddTroopStatus(victim, TroopStatusFlags.Frozen);
    if (victims.Count > 0) BreakPeacefulStreak(player);
  }

  /// <summary>
  /// Puts a tile under a spell of Polaris: water turns to ice, and land into that of whoever they work for, nearly always themselves.
  /// Whatever is there stays as it is, and nobody rebuilds the houses of a city.
  /// </summary>
  private void Freeze(Vector2I position, TribeType tribe) {
    FreezeWater(position);
    if (TroopMovement.IsGround(Grid[position]) && this.CityAt(position) is not { Owner: > 0 }) Grid.ModifyTile(position, (ref Tile t) => t.Biome = tribe);
  }

  private void FreezeWater(Vector2I position) {
    if (!TroopMovement.IsWater(Grid[position])) return;
    if (Construction.HasNectar(this, position)) Grid.ModifyTile(position, (ref Tile t) => SetNectar(ref t, false));
    SetOverlay(position, TileOverlay.Ice);
  }

  private static void SetNectar(ref Tile tile, bool hasNectar) {
    var site = tile.GetCustomData<SiteData>();
    site.HasNectar = hasNectar;
    tile.SetCustomData(site);
  }

  internal void AddTroopStatus(Vector2I position, TroopStatusFlags status) =>
    SetTroopStatus(position, GetTroopStatus(position) | status);

  internal void ClearTroopStatus(Vector2I position, TroopStatusFlags status) =>
    SetTroopStatus(position, GetTroopStatus(position) & ~status);

  /// <summary>Fungi on land, and the clathrus at sea, are bad company for enemies who don't fly over them.</summary>
  private void TryApplyFungiPoison(PlayerState player, Vector2I position) {
    var troop = Troops[position];
    if (player.Tribe.GrowsFungi() || !troop.IsValid() || Troops[troop.Type].Skills.HasSkill(Skill.Fly)) return;
    if (Construction.TypeAt(this, position) is not (BuildingType.Fungi or BuildingType.Clathrus)) return;
    var owner = Grid[position].Owner;
    if (owner != 0 && !this.AreFriends(player.Id, owner)) AddTroopStatus(position, TroopStatusFlags.Poisoned);
  }

  /// <summary>Whoever ends the turn on the mycelium of a friend, or next to it, feels better.</summary>
  private void SootheByMycelium(PlayerState player) {
    foreach (var (index, _) in Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id).ToList()) {
      var position = Grid.IndexToGridPosition(index);
      if (this.NeighborsOf(position).Append(position).Any(at => Construction.IsMycelium(Grid[at]) &&
                                                               Grid[at].Owner != 0 &&
                                                               this.AreFriends(player.Id, Grid[at].Owner)))
        Heal(position, Construction.MYCELIUM_HEALTH);
    }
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
    foreach (var index in troopIndexes) RemoveTroop(index, tailGoesOn: false);
    CleanupDiplomacyForEliminated(player.Id);
    CountPoints();
    CheckGameOver();
  }

  private void BeginTurn(PlayerState player) {
    OnBeginTurnDiplomacy(player);
    // On the first one there is only what the tribe has brought along.
    if (Turn > 1) player.Stars += Income(player.Id);
    GrowLand(player);
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != (uint)player.Id) continue;
      Troops.ModifyTroop(index, (ref TroopData data) => data.ResetActions());
      _troopNotes[index].StruckOnce = false;
      GrowUp(index);
    }
    Settle();
  }

  /// <summary>Temples gather followers, fungi spread and sanctuaries call animals out of the woods.</summary>
  private void GrowLand(PlayerState player) {
    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var tile = Grid[index];
      if (tile.Owner != player.Id || tile.Building == 0 || _builtTurns[index] == 0 || Turn <= _builtTurns[index])
        continue;
      var age = Turn - _builtTurns[index];
      var position = Grid.IndexToGridPosition(index);
      switch (Construction.TypeAt(this, position)) {
        case BuildingType.Sanctuary when age % Construction.SANCTUARY_PERIOD == 0:
          CallAnimal(position);
          break;
        case BuildingType.Fungi when Construction.FungiLevel(this, position) is var level && level < Construction.MaxFungiLevel(this, player.Id):
          Grid.ModifyTile(position, (ref Tile t) => {
            var site = t.GetCustomData<SiteData>();
            site.Level = level + 1;
            t.SetCustomData(site);
          });
          AddPopulation((uint)tile.City, 1);
          break;
      }
    }
  }

  /// <summary>What was left to the microbes is gone in the morning, and everything it was made of can be used again.</summary>
  private void ClearDecay(PlayerState player) {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (Grid[index].Owner != player.Id || !Construction.IsDecaying(Grid[index])) continue;
      var position = Grid.IndexToGridPosition(index);
      if (Construction.TypeAt(this, position) is { } type) {
        player.Stars += (int)(Buildings[type]?.Cost ?? 0);
        DestroyBuilding(position);
      }
      Grid.ModifyTile(position, (ref Tile t) => {
        t.Ruin = false;
        var site = t.GetCustomData<SiteData>();
        site.IsDecaying = false;
        t.SetCustomData(site);
      });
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
    if (Troops[troop.Type].GrowsInto is not { } grown) return;
    var position = Grid.IndexToGridPosition(index);
    _troopNotes[index].Growth++;
    if (_troopNotes[index].Growth < Troops[troop.Type].GrowthTurns) return;

    var wounds = this.MaxHpAt(position) - Math.Min(troop.Hp, this.MaxHpAt(position));
    _troopNotes[index].Growth = 0;
    Troops.ModifyTroop(index, (ref TroopData data) => data.Type = grown);
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(index, (ref TroopData data) => data.Hp = maxHp > wounds ? maxHp - wounds : 1);
    if (this[(int)troop.Player] is { } owner) RevealAround(owner, position, VisionRadiusAt(position, grown));
  }

  /// <summary>Every ice bank writes down how much is frozen: it earns on that, wherever it is.</summary>
  private void KeepBooks() {
    uint? frozen = null;
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (!Construction.IsIceBank(Grid[index])) continue;
      frozen ??= (uint)Construction.CountFrozen(this);
      var site = Grid[index].GetCustomData<SiteData>();
      if (site.Frozen == frozen) continue;
      site.Frozen = frozen.Value;
      Grid.ModifyTile(index, (ref Tile t) => t.SetCustomData(site));
    }
  }

  /// <summary>
  /// What follows from whatever has just happened: goods find a new way to the capital, or lose the one they had, players
  /// earn monuments, and diplomats find out where the others live.
  /// </summary>
  private void Settle() {
    KeepBooks();
    foreach (var player in Players) {
      if (!player.Alive) continue;
      LocateCapitals(player);
      UpdateTrade(player);
      foreach (var wonder in Monuments.All) {
        if ((player.MonumentsReady & Monuments.Bit(wonder)) == 0 && Monuments.IsEarned(this, player.Id, wonder))
          player.MonumentsReady |= Monuments.Bit(wonder);
      }
    }
    CountPoints();
  }

  /// <summary>With diplomacy one sees the capital of everybody one has met, whoever has it now, and nothing around it.</summary>
  private void LocateCapitals(PlayerState player) {
    if (!player.TechTree.Unlocks(TechIds.DIPLOMACY)) return;
    foreach (var other in player.MetPlayers) {
      if (!_capitalIdByPlayer.TryGetValue(other, out var capital) || capital == 0 || !player.ExploredTiles.Add(Cities.GetIndex(capital))) continue;
      if (Monuments.LighthouseAt(this, Grid.IndexToGridPosition(Cities.GetIndex(capital))) is not 0 and var lighthouse) FindLighthouse(player, lighthouse);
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
        if (player.Score >= Settings.GloryScoreTarget) return true;
      }
      else {
        var teamSize = Players.Count(p => p.TeamId == player.TeamId);
        if (EffectiveScore(player) >= Settings.GloryScoreTarget * teamSize) return true;
      }
    }
    return false;
  }

  private int EffectiveScore(PlayerState player) => player.TeamId > 0
    ? Players.Where(p => p.Alive && p.TeamId == player.TeamId).Sum(p => p.Score)
    : player.Score;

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
    if (wrapped) BeginRound();
    BeginTurn(Players[nextIndex]);
    return new EndTurnResult(GameActionResult.Ok, Turn, CurrentPlayer, false, 0);
  }

  /// <summary>Ends the match where it is: whoever has the best score wins.</summary>
  public void Finish() {
    if (Over) return;
    Over = true;
    Winner = WinnerByScore();
  }

  private int WinnerByScore() {
    PlayerState? best = null;
    var bestEffective = int.MinValue;
    foreach (var player in Players) {
      if (!player.Alive) continue;
      var effective = EffectiveScore(player);
      if (best == null ||
          effective > bestEffective ||
          (effective == bestEffective && player.Score > best.Score)) {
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
