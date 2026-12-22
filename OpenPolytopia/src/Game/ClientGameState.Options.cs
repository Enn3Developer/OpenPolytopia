namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What the player can do, and in words why not.</summary>
public partial class ClientGameState {
  private const string NOT_YOUR_TURN = "Not your turn";

  private static readonly BuildingType[] _buildingTypes = Enum.GetValues<BuildingType>();
  private static readonly TroopType[] _troopTypes = Enum.GetValues<TroopType>();

  private int Me => (int)MyPlayerId;

  // Units ------------------------------------------------------------------------------------------------------------

  public bool HasUnactedUnits() => UnactedUnitCount > 0;

  /// <summary>Whether one of my units still has something to do this turn.</summary>
  public bool CanUnitAct(Vector2I pos) {
    if (!IsMyTurn || !IsInside(pos)) return false;
    var troop = Troops[pos];
    return troop.IsValid() && troop.Player == MyPlayerId &&
           (CanCaptureAt(pos) || Combat.TargetsOf(this, Me, pos).Any() || GetReachableTiles(pos).Count > 0 ||
            TileActions.Check(this, Me, pos, TileActionKind.ExamineRuin) == GameActionResult.Ok);
  }

  public Vector2I? FindNextUnactedUnit(Vector2I? afterPos) {
    if (!IsMyTurn) return null;
    var after = afterPos is { } p && IsInside(p) ? (long)Grid.GridPositionToIndex(p) : -1L;
    Vector2I? firstMatch = null;
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != MyPlayerId) continue;
      var pos = Grid.IndexToGridPosition(index);
      if (!CanUnitAct(pos)) continue;
      if (index > after) return pos;
      firstMatch ??= pos;
    }
    return firstMatch;
  }

  public HashSet<Vector2I> GetReachableTiles(Vector2I from) =>
    IsMyTurn && IsInside(from) && Troops[from].Player == MyPlayerId
      ? this.ReachableTiles(_movement, from, TileOverlays, TroopStatuses)
      : [];

  public List<AttackTargetInfo> GetAttackableTargets(Vector2I from) {
    if (!IsMyTurn || !IsInside(from)) return [];
    var infiltrates = Troops[from].IsValid() && Troops[Troops[from].Type].Skills.HasSkill(Skill.Infiltrate);
    return [.. Combat.TargetsOf(this, Me, from).Where(IsTileExplored).Select(target => {
      if (infiltrates) return new AttackTargetInfo(target, 0u, 0u, false, true);
      var forecast = Combat.Forecast(this, from, target);
      return new AttackTargetInfo(target, forecast.Damage, forecast.Retaliation, forecast.Kills, forecast.Dies,
        forecast.Converts);
    })];
  }

  /// <summary>What an agent would get out of an enemy city.</summary>
  public (int StealStars, int RebelCount, string RebelKind)? GetInfiltratePreview(Vector2I attackerPos, Vector2I targetPos) {
    if (!IsMyTurn || !IsInside(attackerPos) || !Troops[attackerPos].IsValid()) return null;
    var skills = Troops[Troops[attackerPos].Type].Skills;
    if (!skills.HasSkill(Skill.Infiltrate) || Combat.Check(this, Me, attackerPos, targetPos) != GameActionResult.Ok)
      return null;
    var revolt = Combat.ForecastRevolt(this, targetPos);
    return (revolt.Stars, revolt.Rebels, skills.HasSkill(Skill.Fly) ? "Insect Eggs" : skills.HasSkill(Skill.Water) ? "Pirates" : "Daggers");
  }

  public bool CanCaptureAt(Vector2I pos) => IsMyTurn && this.CheckCapture(Me, pos) == GameActionResult.Ok;

  /// <summary>Whether a unit has just arrived on a place that it can take on the next turn.</summary>
  public bool CanCaptureLater(Vector2I pos) =>
    IsMyTurn && this.CheckCapture(Me, pos) == GameActionResult.TroopAlreadyActed;

  // Buildings ----------------------------------------------------------------------------------------------------------

  public List<BuildOption> GetBuildOptions(Vector2I pos) {
    var options = new List<BuildOption>();
    if (IsSpectator || MyPlayerId == 0 || !IsTileExplored(pos)) return options;
    foreach (var type in _buildingTypes) {
      if (Buildings[type] is not { } building || !building.IsFor(TribeOf(MyPlayerId))) continue;
      var result = Construction.Check(this, Me, pos, type);
      var isInReach = result is GameActionResult.Ok or GameActionResult.NotEnoughStars or
                        GameActionResult.BuildingAlreadyInCity ||
                      (result == GameActionResult.TechLocked && building.Wonder == Wonder.None);
      if (!isInReach || (building.Wonder != Wonder.None && result != GameActionResult.Ok)) continue;
      var reason = Reason(result, building.Cost, building.RequiredTech);
      var stars = type switch {
        BuildingType.Market => Construction.MarketStars(this, pos),
        BuildingType.Sanctuary => Construction.SanctuaryStars(this, pos),
        _ => 0,
      };
      options.Add(new BuildOption(type, TechCatalog.BuildingDisplayName(type), building.Cost,
        Construction.PopulationOf(this, pos, type), reason == null, reason, (uint)stars));
    }
    return options;
  }

  public List<TrainOption> GetTrainOptions(Vector2I cityPos) {
    var options = new List<TrainOption>();
    if (IsSpectator || GetCityAt(cityPos) is not { } city || city.Owner != Me) return options;
    foreach (var type in _troopTypes) {
      if (!Troops.IsRegistered(type) || Troops[type] is not { Cost: > 0 } stats ||
          !Troops.BelongsTo(TribeOf(MyPlayerId), type))
        continue;
      var reason = Training.Check(this, Me, cityPos, type) switch {
        GameActionResult.TileOccupied => IsMyTurn ? "City tile occupied" : NOT_YOUR_TURN,
        GameActionResult.WrongTile => "Needs water next to the city",
        var result => Reason(result, stats.Cost, stats.RequiredTech),
      };
      options.Add(new TrainOption(type, TechCatalog.TroopDisplayName(type), stats, reason == null, reason));
    }
    return options;
  }

  // Everything else ------------------------------------------------------------------------------------------------------

  public List<TileActionOption> GetTileActionOptions(Vector2I pos) {
    var options = new List<TileActionOption>();
    if (IsSpectator || MyPlayerId == 0 || !IsTileExplored(pos)) return options;
    foreach (var action in TileActions.All) {
      var result = TileActions.Check(this, Me, pos, action);
      // Being too late for this turn is worth telling only for what makes a unit wait.
      var isLater = result == GameActionResult.TroopAlreadyActed && action is TileActionKind.ExamineRuin or
        TileActionKind.HarvestStarfish or TileActionKind.BreakIce or TileActionKind.Explode;
      if (result is not (GameActionResult.Ok or GameActionResult.NotEnoughStars) && !isLater) continue;
      var cost = TileActions.CostOf(this, action);
      var reason = result switch {
        GameActionResult.TroopAlreadyActed when IsMyTurn => action switch {
          TileActionKind.BreakIce => "No ready unit nearby",
          TileActionKind.Explode => "Unit already attacked",
          _ => "Next turn",
        },
        _ => Reason(result, cost, null),
      };
      var gained = action switch {
        TileActionKind.Disband => TileActions.RefundOf(this, pos),
        TileActionKind.HarvestStarfish => TileActions.STARFISH_STARS,
        TileActionKind.ClearForest => 1u,
        _ => 0u,
      };
      options.Add(new TileActionOption(action, TechCatalog.TileActionName(action), cost,
        TechCatalog.TileActionHint(this, pos, action), reason == null, reason, gained, isLater && reason == "Next turn"));
    }
    return options;
  }

  public List<TechNodeInfo> GetTechTreeForMe() {
    var tree = TechTreeOf(MyPlayerId);
    var cities = OwnedCities(MyPlayerId);
    var stars = MyPlayer?.Stars ?? 0;
    var nodes = new List<TechNodeInfo>(_branchTypes.Length * SubTreeTech.MAX_NODES);
    foreach (var branch in _branchTypes) {
      for (var slot = 0; slot < tree[branch].Nodes.Count; slot++) {
        var node = tree[branch].Nodes[slot];
        var cost = tree.ComputeCost(node.Id, cities) ?? 0u;
        nodes.Add(new TechNodeInfo(branch, slot, node.Tier, node.Id, TechCatalog.TechDisplayName(node.Id),
          TechCatalog.TechDescription(node.Id, TribeOf(MyPlayerId), tree.Definition, Buildings, Troops), cost, node.Researched,
          tree.CanResearch(node.Id), stars >= (int)cost, tree[branch].ComputeCost(node.Id, cities) ?? 0u));
      }
    }
    return nodes;
  }

  /// <summary>Tiles that belong to a city.</summary>
  public IEnumerable<Vector2I> TerritoryOf(uint cityId) {
    if (cityId == 0) yield break;
    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      if (Grid[index].City == (int)cityId && Grid[index].Owner > 0) yield return Grid.IndexToGridPosition(index);
    }
  }

  private string? Reason(GameActionResult result, uint cost, string? requiredTech) => result switch {
    _ when !IsMyTurn => NOT_YOUR_TURN,
    GameActionResult.Ok => null,
    GameActionResult.NotEnoughStars => $"Need {cost} stars",
    GameActionResult.TechLocked when requiredTech != null =>
      $"Requires {TechCatalog.TechDisplayName(TechTreeOf(MyPlayerId).Definition.Resolve(requiredTech))}",
    GameActionResult.BuildingAlreadyInCity => "Already built in city",
    GameActionResult.CityFull => "City is full",
    _ => TechCatalog.ActionResultMessage(result),
  };
}
