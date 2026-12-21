namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Runs a single match: player state, turn order, elimination, and game-over rules.</summary>
public partial class Game {
  private readonly Dictionary<int, PlayerState> _playersById;
  private readonly Dictionary<int, int> _turnIndexById;
  private readonly Dictionary<int, uint> _capitalIdByPlayer = [];
  private readonly Dictionary<TribeType, TroopType> _startingUnitByTribe = [];
  private readonly Dictionary<uint, Queue<int>> _pendingRewardQueues = [];
  private readonly byte[] _carriedTypes;

  public Grid Grid { get; }
  public CityManager Cities { get; }
  public TroopManager Troops { get; }
  public BuildingManager Buildings { get; }
  public GameSettings Settings { get; }
  public IReadOnlyList<PlayerState> Players { get; }
  public PlayerState? this[int playerId] => _playersById.GetValueOrDefault(playerId);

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
        techTreeDefinition.CreateTechTree(tribe), player.TeamId);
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
    _carriedTypes = new byte[grid.Size * grid.Size];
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
        Troops.SpawnTroop(position, (uint)player.Id, cityId, startingUnit);
        Cities.ModifyCity(cityId, (ref CityData city) => city.Troops = Math.Min(city.Troops + 1, 31));
        RevealAround(player, position, radius: 2, awardDiscoveryScore: false, checkFirstContact: false);
      }

      foreach (var cityId in CityIdsOf(player.Id).Where(id => !Cities[id].Capital)) {
        var position = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
        RevealAround(player, position, radius: 1, awardDiscoveryScore: false, checkFirstContact: false);
      }

      foreach (var (index, _) in Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id)) {
        var position = Grid.IndexToGridPosition(index);
        RevealAround(player, position, radius: 1, awardDiscoveryScore: false, checkFirstContact: false);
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
    AutoResolvePendingRewards(player);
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

  public TroopType? CarriedTypeAt(Vector2I position) {
    if (!IsInside(position)) return null;
    var raw = _carriedTypes[Grid.GridPositionToIndex(position)];
    return raw == 0 ? null : (TroopType)(raw - 1);
  }

  public int Income(int playerId) => CityIdsOf(playerId).Sum(cityId => Cities[cityId].Stars) + DiplomacyIncome(playerId);
  public uint OwnedCities(int playerId) => (uint)CityIdsOf(playerId).Count();

  public bool AreTeammates(int a, int b) =>
    a != b && this[a] is { } pA && this[b] is { } pB && pA.TeamId > 0 && pA.TeamId == pB.TeamId;

  public bool AreAllies(int a, int b) =>
    AreTeammates(a, b) || GetDiplomacyState(a, b) == DiplomacyState.Peace;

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

  internal void KillTroop(uint index) {
    var troop = Troops[index];
    if (!troop.IsValid()) return;

    if (troop.City != 0)
      Cities.ModifyCity(troop.City, (ref CityData city) => city.Troops = Math.Max(city.Troops - 1, 0));
    if (this[(int)troop.Player] is { } owner)
      owner.Score.AddScore(ScoreType.LoseTroop(Troops[troop.Type].Cost));

    _carriedTypes[index] = 0;
    Troops.DeleteTroop(Grid.IndexToGridPosition(index));
  }

  internal int RevealAround(PlayerState player, Vector2I center, int radius, bool awardDiscoveryScore = true,
    bool checkFirstContact = true) {
    var newlyExplored = 0;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var pos = center + new Vector2I(dx, dy);
        if (!IsInside(pos)) continue;
        var index = Grid.GridPositionToIndex(pos);
        if (!player.ExploredTiles.Add(index)) continue;
        newlyExplored++;
        if (awardDiscoveryScore) player.Score.AddScore(ScoreType.DiscoveredTile);
        if (checkFirstContact) {
          var tile = Grid[index];
          if (tile.Owner > 0 && tile.Owner != player.Id) TryMeetPlayer(player, tile.Owner);
          var troop = Troops[index];
          if (troop.IsValid() && troop.Player > 0 && (int)troop.Player != player.Id)
            TryMeetPlayer(player, (int)troop.Player);
        }
      }
    }
    return newlyExplored;
  }

  private void TryMeetPlayer(PlayerState discoverer, int otherPlayerId) {
    if (otherPlayerId == discoverer.Id || AreTeammates(discoverer.Id, otherPlayerId) ||
        discoverer.MetPlayers.Contains(otherPlayerId))
      return;
    if (this[otherPlayerId] is not { } other) return;
    discoverer.MetPlayers.Add(otherPlayerId);
    other.MetPlayers.Add(discoverer.Id);
    discoverer.Stars += 5;
  }

  internal int VisionRadiusAt(Vector2I position, TroopType type) {
    var isMountain = Grid[position].Kind == TileKind.Mountain;
    var isScout = Troops.IsRegistered(type) && Troops[type].Skills.HasSkill(Skill.Scout);
    return isMountain || isScout ? 2 : 1;
  }

  internal void MoveCarriedType(Vector2I from, Vector2I to) {
    var fromIdx = Grid.GridPositionToIndex(from);
    var toIdx = Grid.GridPositionToIndex(to);
    _carriedTypes[toIdx] = _carriedTypes[fromIdx];
    _carriedTypes[fromIdx] = 0;
  }

  internal void Eliminate(PlayerState player) {
    player.Alive = false;
    var troopIndexes = Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id).Select(e => e.Index).ToList();
    foreach (var index in troopIndexes) KillTroop(index);
    CleanupDiplomacyForEliminated(player.Id);
    CheckGameOver();
  }

  private void BeginTurn(PlayerState player) {
    OnBeginTurnDiplomacy(player);
    player.Stars += Income(player.Id);
    var ownTroops = Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id).ToList();
    foreach (var (index, troop) in ownTroops) {
      var maxHp = MaxHpOf(troop);
      var canHeal = !troop.Moved && !troop.Attacked && troop.Hp < maxHp;
      var healAmount = canHeal && Grid[index].Owner == player.Id ? 4u : 2u;
      Troops.ModifyTroop(index, (ref TroopData data) => {
        if (canHeal) data.Hp = Math.Min(data.Hp + healAmount, maxHp);
        data.ResetActions();
      });
    }

    foreach (var (index, troop) in ownTroops) {
      if (!Troops[troop.Type].Skills.HasSkill(Skill.Heal)) continue;
      var healerPosition = Grid.IndexToGridPosition(index);
      foreach (var neighbor in Neighbors(healerPosition)) {
        var ally = Troops[neighbor];
        if (!ally.IsValid() || (ally.Player != (uint)player.Id && !AreTeammates(player.Id, (int)ally.Player))) continue;
        var maxHp = MaxHpOf(ally);
        if (ally.Hp < maxHp)
          Troops.ModifyTroop(neighbor, (ref TroopData data) => data.Hp = Math.Min(data.Hp + 4u, maxHp));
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
