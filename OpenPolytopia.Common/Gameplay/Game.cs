namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A match: who plays, whose turn it is, and what becomes of the <see cref="Board"/> when somebody does something. What one can ask without
/// changing anything is in classes of its own, and the client asks the same questions.
/// </summary>
public partial class Game : IMatch {
  private const int MOST_PLAYERS = 16;

  private readonly PlayerState?[] _playersById = new PlayerState?[MOST_PLAYERS + 1];
  private readonly TroopMovement _movement;

  public GameData Data { get; }
  public Board Board { get; }
  public GameSettings Settings { get; }
  public IReadOnlyList<PlayerState> Players { get; }
  public PlayerState? this[int playerId] => (uint)playerId < (uint)_playersById.Length ? _playersById[playerId] : null;
  public Diplomacy Diplomacy { get; }
  internal PendingGifts Gifts { get; }
  /// <summary>Decides what ruins hold and the like.</summary>
  public Random Random { get; set; } = new();

  public uint Turn { get; private set; }
  public int CurrentPlayer { get; private set; }
  public bool Started { get; private set; }
  public bool Over { get; private set; }
  public int Winner { get; private set; }

  /// <summary>Some people sit down at a board that has been laid out for them.</summary>
  public Game(Board board, GameData data, IReadOnlyList<IPlayer> players, GameSettings? settings = null)
    : this(board, data, settings ?? new GameSettings(), Seat(players, data)) { }

  /// <summary>The same people sit down again, and go on where they were.</summary>
  internal Game(Board board, GameData data, GameSettings settings, IReadOnlyList<PlayerState> players, GameSnapshot saved)
    : this(board, data, settings, players) {
    Diplomacy = new Diplomacy(players, saved);
    Gifts.Restore(saved.PendingRewards);
    (Turn, CurrentPlayer, Started, Over, Winner) = (saved.Turn, saved.CurrentPlayer, saved.Started, saved.Over, saved.Winner);
    if (Started && !Over && this[CurrentPlayer] == null)
      throw new ArgumentException($"it's the turn of player {CurrentPlayer}, who isn't in the match", nameof(saved));
  }

  private Game(Board board, GameData data, GameSettings settings, IReadOnlyList<PlayerState> players) {
    ArgumentNullException.ThrowIfNull(board);
    if (players.Count is < 2 or > MOST_PLAYERS)
      throw new ArgumentException($"a match needs 2 to {MOST_PLAYERS} players, and not {players.Count}", nameof(players));
    foreach (var player in players) {
      if (player.Id is < 1 or > MOST_PLAYERS)
        throw new ArgumentException($"players have numbers from 1 to {MOST_PLAYERS}, and not {player.Id}", nameof(players));
      if (_playersById[player.Id] != null)
        throw new ArgumentException($"there are two players with the number {player.Id}", nameof(players));
      _playersById[player.Id] = player;
    }
    (Board, Data, Settings, Players) = (board, data, settings, players);
    (Diplomacy, Gifts, _movement) = (new Diplomacy(players), new PendingGifts(board.Cities), new TroopMovement(board.Troops, board.Grid));
  }

  private static List<PlayerState> Seat(IReadOnlyList<IPlayer> players, GameData data) {
    ArgumentNullException.ThrowIfNull(players);
    ArgumentNullException.ThrowIfNull(data);
    return [.. players.Select(player => {
      var tribe = data.Tribes[player.Tribe] ?? throw new ArgumentException($"there is no tribe {player.Tribe}", nameof(players));
      return new PlayerState(player.Id, player.Tribe, tribe.StartingStars, data.TechTree.CreateTechTree(tribe), player.TeamId,
        player.BotDifficulty);
    })];
  }

  public GameSnapshot ToSnapshot() => Snapshots.Of(this);
  public static Game Restore(GameSnapshot snapshot, GameData data) => Snapshots.Open(snapshot, data);

  // One turn after the other ---------------------------------------------------------------------------------------------

  public void Start() {
    if (Started) throw new InvalidOperationException("the game already started");
    Started = true;
    PrepareLand();
    foreach (var player in Players) {
      foreach (var cityId in CityIdsOf(player.Id).Where(id => Cities[id].Capital)) MoveIntoCapital(player, cityId);
      LookAround(player);
    }
    if (!Settings.FogEnabled) TurnEverythingOver();
    (Turn, CurrentPlayer) = (1, Players[0].Id);
    BeginTurn(Players[0]);
  }

  /// <summary>Everybody begins in their capital, with one unit and whatever else their tribe brings along.</summary>
  private void MoveIntoCapital(PlayerState player, uint cityId) {
    if (player.Capital == 0) player.Capital = cityId;
    var (tribe, position) = (Data.Tribes[player.Tribe]!, Grid.IndexToGridPosition(Cities.GetIndex(cityId)));
    if (player.Tribe.BringsFrost()) {
      foreach (var neighbor in this.NeighborsOf(position)) Freeze(neighbor, player.Tribe);
    }
    Troops.SpawnTroop(position, (uint)player.Id, cityId, tribe.StartingUnit);
    Cities.ModifyCity(cityId, (ref CityData city) => city.Troops++);
    if (tribe.StartingLevel is { } level) Cities.ModifyCity(cityId, (ref CityData city) => city.Level = level);
    if (Settings.House.Has(HouseRules.BigBrother)) BringBigBrother(player, position);
  }

  /// <summary>Without fog there is nothing to find, and nobody to get to know.</summary>
  private void TurnEverythingOver() {
    foreach (var player in Players) {
      for (var index = 0u; index < Grid.Size * Grid.Size; index++) player.ExploredTiles.Add(index);
      foreach (var other in Players) {
        if (other != player && !player.IsTeammateOf(other)) player.MetPlayers.Add(other.Id);
      }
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

  /// <summary>Ends the match where it is: whoever has the best score wins.</summary>
  public void Finish() {
    if (Over) return;
    (Over, Winner) = (true, Referee.WinnerOf(Players));
  }

  private EndTurnResult AdvanceTurn() {
    var (next, turn) = (0, Turn);
    while (Players[next].Id != CurrentPlayer) next++;
    do {
      if (++next < Players.Count) continue;
      (next, turn) = (0, turn + 1);
    } while (!Players[next].Alive);

    if (Settings.EffectiveMaxTurns is > 0 and var last && turn > last) {
      Finish();
      return new EndTurnResult(GameActionResult.Ok, Turn, 0, true, Winner);
    }
    var isNewRound = turn != Turn;
    (Turn, CurrentPlayer) = (turn, Players[next].Id);
    if (isNewRound) BeginRound();
    BeginTurn(Players[next]);
    return new EndTurnResult(GameActionResult.Ok, Turn, CurrentPlayer, false, 0);
  }

  private void BeginTurn(PlayerState player) {
    Diplomacy.BeginTurn(player.Id, Turn);
    // On the first one there is only what the tribe has brought along.
    if (Turn > 1) player.Stars += Income(player.Id);
    GrowLand(player);
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != (uint)player.Id) continue;
      Troops.ModifyTroop(index, (ref TroopData data) => data.ResetActions());
      Board.ModifyTroopNote(index, (ref TroopNote note) => note.StruckOnce = false);
      GrowUp(index);
    }
    Settle();
  }

  /// <summary>
  /// What follows from whatever has just happened: goods find a new way to the capital, or lose the one they had, players
  /// earn monuments, and diplomats find out where the others live.
  /// </summary>
  internal void Settle() {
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
    Points.Count(this);
  }

  private void CheckGameOver() {
    if (Referee.IsDecided(Players, Settings)) Finish();
  }

  private void Eliminate(PlayerState player) {
    player.Alive = false;
    foreach (var index in Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id).Select(e => e.Index).ToList())
      Board.Remove(Grid.IndexToGridPosition(index));
    Diplomacy.Forget(player.Id);
    Points.Count(this);
    CheckGameOver();
  }

  internal GameActionResult CheckTurn(int playerId, out PlayerState player) {
    var result = CheckInGame(playerId, out player);
    if (result != GameActionResult.Ok) return result;
    return playerId == CurrentPlayer ? GameActionResult.Ok : GameActionResult.NotYourTurn;
  }

  private GameActionResult CheckInGame(int playerId, out PlayerState player) {
    var found = this[playerId];
    player = found!;
    if (!Started || Over) return GameActionResult.GameOver;
    if (found == null) return GameActionResult.NotInGame;
    return found.Alive ? GameActionResult.Ok : GameActionResult.PlayerEliminated;
  }

  private EndTurnResult Rejected(GameActionResult result) => new(result, Turn, 0, Over, Winner);

  // What everybody can ask -----------------------------------------------------------------------------------------------

  public Grid Grid => Board.Grid;
  public CityManager Cities => Board.Cities;
  public TroopManager Troops => Board.Troops;
  public BuildingCatalog Buildings => Data.Buildings;
  public bool HasLighthouses => Settings.FogEnabled;

  public TileOverlay GetOverlay(Vector2I position) => Board.GetOverlay(position);
  public TroopStatusFlags GetTroopStatus(Vector2I position) => Board.GetTroopStatus(position);
  public TroopNote GetTroopNote(Vector2I position) => Board.GetTroopNote(position);
  public uint GetBuiltTurn(Vector2I position) => Board.GetBuiltTurn(position);

  public int Income(int playerId) => Economy.Income(this, playerId);
  public uint OwnedCities(int playerId) => (uint)CityIdsOf(playerId).Count();

  public bool AreTeammates(int a, int b) => this[a] is { } one && this[b] is { } other && one.IsTeammateOf(other);
  public bool AreAtPeace(int a, int b) => Diplomacy.StateOf(a, b) == DiplomacyState.Peace;
  public bool IsAttackLocked(int attackerId, int targetId) => Diplomacy.IsLocked(attackerId, targetId);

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
      player.MonumentsBuilt, Diplomacy.IncomeOf(playerId), player is { Alive: true, BotDifficulty: 4 })
    : null;

  public CityData? FindCity(uint cityId) => cityId >= 1 && cityId <= Cities.Cities.Count ? Cities[cityId] : null;

  public Vector2I? FindCityPosition(uint cityId) =>
    cityId >= 1 && cityId <= Cities.Cities.Count ? Grid.IndexToGridPosition(Cities.GetIndex(cityId)) : null;

  public IEnumerable<uint> CityIdsOf(int playerId) {
    for (var index = 0; index < Cities.Cities.Count; index++) {
      var cityId = (uint)(index + 1);
      if (Cities[cityId].Owner == playerId) yield return cityId;
    }
  }

  public Func<uint, bool> ExploredBy(int playerId) => this.GetVisibleTiles(playerId).Contains;
  public bool IsTroopHiddenFrom(int viewerId, Vector2I position) => Sight.IsHidden(this, viewerId, position);

  public bool IsCovered(Vector2I position) =>
    Board.IsInside(position) && Troops[position].IsValid() && Combat.KnowsTheGround(this, position);

  /// <summary>This one knows where everybody is.</summary>
  public Func<uint, bool>? HeldFromFog(int playerId) => null;
}
