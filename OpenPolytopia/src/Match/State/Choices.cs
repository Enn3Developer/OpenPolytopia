namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Something that can be built, or could be if it weren't for a reason; <c>TooExpensive</c> means that the only thing missing are coins.</summary>
public readonly record struct BuildOption(
  BuildingType Type, string Name, uint Cost, uint PopulationGain, bool Available, string? DisabledReason, uint StarsPerTurn = 0, bool TooExpensive = false);

public readonly record struct TrainOption(TroopType Type, string Name, Troop Stats, bool Available, string? DisabledReason, bool TooExpensive = false);

/// <summary>Something that can be done on a tile; <c>Later</c> means that it only takes waiting for the next turn.</summary>
public readonly record struct TileActionOption(
  TileActionKind Action, string Name, uint Cost, string Description, bool Available, string? DisabledReason, uint StarsGained = 0, bool Later = false, bool TooExpensive = false);

public readonly record struct TechNodeInfo(
  BranchType Branch, int SlotIndex, uint Tier, string Id, string Name, string Description, uint Cost, bool Researched, bool CanResearch, bool CanAfford, uint FullCost = 0);

/// <summary>What the player can do, and in words why not.</summary>
public static class Choices {
  private static readonly BuildingType[] _buildings = Enum.GetValues<BuildingType>();
  private static readonly TroopType[] _troops = Enum.GetValues<TroopType>();
  /// <summary>What makes a unit wait: being too late for it in this turn is worth telling.</summary>
  private static readonly HashSet<TileActionKind> _patient = [TileActionKind.ExamineRuin, TileActionKind.HarvestStarfish, TileActionKind.Explode, TileActionKind.Disembark];

  private static int Me(this ClientGameState state) => (int)state.MyPlayerId;
  /// <summary>Whether there is anything to do for the player on a tile, now or in their next turn.</summary>
  private static bool CanTouch(this ClientGameState state, Vector2I pos) => !state.IsSpectator && state.MyPlayerId != 0 && state.IsTileExplored(pos);

  // Units --------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Whether one of my units still has something to do this turn.</summary>
  public static bool CanUnitAct(this ClientGameState state, Vector2I pos) => state.IsMyTurn && state.IsInside(pos) && state.Troops[pos].Player == state.MyPlayerId && state.HasMovesLeft(pos);

  /// <summary>Whether a unit can still do something this turn, as far as I can tell; the turn is of its owner.</summary>
  public static bool HasMovesLeft(this ClientGameState state, Vector2I pos) {
    if (state.Over || !state.IsInside(pos) || !state.Troops[pos].IsValid() || state.Troops[pos].Player != state.CurrentPlayerId) return false;
    var owner = (int)state.CurrentPlayerId;
    return state.CheckCapture(owner, pos) == GameActionResult.Ok || Combat.TargetsOf(state, owner, pos).Any() || state.ReachFrom(pos).Count > 0 ||
           TileActions.Check(state, owner, pos, TileActionKind.ExamineRuin) == GameActionResult.Ok;
  }

  private static HashSet<Vector2I> ReachFrom(this ClientGameState state, Vector2I from) => state.ReachableTiles(state.Movement, from, state.Overlays, state.Statuses);

  public static HashSet<Vector2I> GetReachableTiles(this ClientGameState state, Vector2I from) =>
    state.IsMyTurn && state.IsInside(from) && state.Troops[from].Player == state.MyPlayerId ? state.ReachFrom(from) : [];

  /// <summary>The way a unit takes to a tile, without the one it starts from; none if I can't tell.</summary>
  public static List<Vector2I> FindPath(this ClientGameState state, Vector2I from, Vector2I to) => state.FindPath(state.Movement, from, to, state.Overlays, state.Statuses);

  /// <param name="state">The match.</param>
  /// <param name="after">The one before.</param>
  /// <param name="isFree">Whether somebody is interested in it; everybody is, if it's null.</param>
  public static Vector2I? FindNextUnactedUnit(this ClientGameState state, Vector2I? after, Func<Vector2I, bool>? isFree = null) {
    if (!state.IsMyTurn) return null;
    var last = after is { } pos && state.IsInside(pos) ? (long)state.Grid.GridPositionToIndex(pos) : -1L;
    var ready = state.Troops.Troops().Where(unit => unit.Troop.Player == state.MyPlayerId).Select(unit => (unit.Index, Pos: state.Grid.IndexToGridPosition(unit.Index)))
      .Where(unit => isFree?.Invoke(unit.Pos) != false && state.CanUnitAct(unit.Pos));
    Vector2I? first = null;
    foreach (var unit in ready) {
      if (unit.Index > last) return unit.Pos;
      first ??= unit.Pos;
    }
    return first;
  }

  public static bool CanCaptureAt(this ClientGameState state, Vector2I pos) => state.IsMyTurn && state.CheckCapture(state.Me(), pos) == GameActionResult.Ok;

  /// <summary>Whether a unit has just arrived on a place that it can take on the next turn.</summary>
  public static bool CanCaptureLater(this ClientGameState state, Vector2I pos) => state.IsMyTurn && state.CheckCapture(state.Me(), pos) == GameActionResult.TroopAlreadyActed;

  // What is on the cards ------------------------------------------------------------------------------------------------------------------

  /// <summary>Why a card can't be played, if it can't.</summary>
  private static string? Reason(this ClientGameState state, GameActionResult result, uint cost, string? tech = null) =>
    !state.IsMyTurn ? ActionWords.NOT_YOUR_TURN : ActionWords.Missing(result, cost, tech == null ? null : state.TechTreeOf(state.MyPlayerId).Definition.Resolve(tech));

  private static bool IsTooExpensive(this ClientGameState state, GameActionResult result) => state.IsMyTurn && result == GameActionResult.NotEnoughStars;

  public static List<BuildOption> GetBuildOptions(this ClientGameState state, Vector2I pos) {
    var options = new List<BuildOption>();
    if (!state.CanTouch(pos)) return options;
    var tribe = state.TribeOf(state.MyPlayerId);
    foreach (var type in _buildings) {
      if (state.Buildings[type] is not { } building || !building.IsFor(tribe)) continue;
      var result = Construction.Check(state, state.Me(), pos, type);
      // Monuments only show up when they have been earned.
      var isInReach = building.Wonder != Wonder.None ? result == GameActionResult.Ok
        : result is GameActionResult.Ok or GameActionResult.NotEnoughStars or GameActionResult.BuildingAlreadyInCity or GameActionResult.TechLocked;
      if (!isInReach) continue;
      var stars = type switch {
        BuildingType.Market => Construction.MarketStars(state, pos),
        BuildingType.Clathrus => Construction.ClathrusStars(state, state.Me(), pos),
        BuildingType.Sanctuary => Construction.SanctuaryStars(state, pos),
        BuildingType.IceBank => Economy.IceBankStars(state),
        _ => 0,
      };
      var reason = state.Reason(result, building.Cost, building.TechFor(tribe));
      options.Add(new BuildOption(type, BuildingWords.NameOf(type), building.Cost, Construction.PopulationOf(state, pos, type), reason == null, reason, (uint)stars, state.IsTooExpensive(result)));
    }
    return options;
  }

  public static List<TrainOption> GetTrainOptions(this ClientGameState state, Vector2I city) {
    var options = new List<TrainOption>();
    if (state.IsSpectator || state.GetCityAt(city) is not { } home || home.Owner != state.Me()) return options;
    foreach (var type in _troops) {
      if (!state.Troops.BelongsTo(state.TribeOf(state.MyPlayerId), type) || state.Troops[type] is not { Cost: > 0 } stats) continue;
      var result = Training.Check(state, state.Me(), city, type);
      var reason = result switch {
        GameActionResult.TileOccupied when state.IsMyTurn => ActionWords.CITY_TAKEN,
        GameActionResult.WrongTile => ActionWords.NO_WATER,
        _ => state.Reason(result, stats.Cost, stats.RequiredTech),
      };
      options.Add(new TrainOption(type, UnitWords.NameOf(type), stats, reason == null, reason, state.IsTooExpensive(result)));
    }
    return options;
  }

  public static List<TileActionOption> GetTileActionOptions(this ClientGameState state, Vector2I pos) {
    var options = new List<TileActionOption>();
    if (!state.CanTouch(pos)) return options;
    foreach (var action in TileActions.All) {
      var result = TileActions.Check(state, state.Me(), pos, action);
      var isLater = result == GameActionResult.TroopAlreadyActed && _patient.Contains(action);
      if (result is not (GameActionResult.Ok or GameActionResult.NotEnoughStars) && !isLater) continue;
      var cost = TileActions.CostOf(state, action);
      var reason = isLater && state.IsMyTurn ? ActionWords.NEXT_TURN : state.Reason(result, cost);
      var gained = action switch {
        TileActionKind.Disband => TileActions.RefundOf(state, pos),
        TileActionKind.HarvestStarfish => TileActions.STARFISH_STARS,
        TileActionKind.ClearForest => 1u,
        TileActionKind.Decompose when Construction.TypeAt(state, pos) is { } type => state.Buildings[type]?.Cost ?? 0u,
        _ => 0u,
      };
      options.Add(new TileActionOption(action, ActionWords.NameFor(state, pos, action), cost, ActionWords.HintFor(state, pos, action), reason == null, reason, gained, isLater && state.IsMyTurn, state.IsTooExpensive(result)));
    }
    return options;
  }

  public static List<TechNodeInfo> GetTechTreeForMe(this ClientGameState state) {
    var (tree, tribe) = (state.TechTreeOf(state.MyPlayerId), state.TribeOf(state.MyPlayerId));
    var (cities, stars) = (state.OwnedCities(state.MyPlayerId), state.MyPlayer?.Stars ?? 0);
    var nodes = new List<TechNodeInfo>();
    foreach (var branch in Enum.GetValues<BranchType>()) {
      foreach (var (slot, node) in tree[branch].Nodes.Index()) {
        var cost = tree.ComputeCost(node.Id, cities) ?? 0u;
        nodes.Add(new TechNodeInfo(branch, slot, node.Tier, node.Id, TechWords.NameOf(node.Id), TechWords.GiftsInWords(node.Id, tribe, tree.Definition),
          cost, node.Researched, tree.CanResearch(node.Id), stars >= (int)cost, tree[branch].ComputeCost(node.Id, cities) ?? 0u));
      }
    }
    return nodes;
  }
}
