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
  public bool CanUnitAct(Vector2I pos) =>
    IsMyTurn && IsInside(pos) && Troops[pos].Player == MyPlayerId && HasMovesLeft(pos);

  /// <summary>Whether a unit can still do something this turn, as far as I can tell; the turn is of its owner.</summary>
  public bool HasMovesLeft(Vector2I pos) {
    if (Over || !IsInside(pos) || !Troops[pos].IsValid() || Troops[pos].Player != CurrentPlayerId) return false;
    var owner = (int)CurrentPlayerId;
    return this.CheckCapture(owner, pos) == GameActionResult.Ok || Combat.TargetsOf(this, owner, pos).Any() ||
           this.ReachableTiles(_movement, pos, TileOverlays, TroopStatuses).Count > 0 ||
           TileActions.Check(this, owner, pos, TileActionKind.ExamineRuin) == GameActionResult.Ok;
  }

  /// <summary>The way a unit takes to a tile, without the one it starts from; none if I can't tell.</summary>
  public List<Vector2I> FindPath(Vector2I from, Vector2I to) => this.FindPath(_movement, from, to, TileOverlays, TroopStatuses);

  /// <summary>The parts of a centipede from the one on a tile to the end of its tail; any other unit is alone.</summary>
  public List<Vector2I> BodyFrom(Vector2I pos) {
    List<Vector2I> parts = [pos];
    while (this.NeighborsOf(parts[^1]).Where(next => !parts.Contains(next) && FrontOf(next) == parts[^1]).Take(1).ToList() is [var next])
      parts.Add(next);
    return parts;
  }

  /// <summary>The part of a centipede that a segment hangs from; null for whoever walks on its own.</summary>
  public Vector2I? FrontOf(Vector2I pos) {
    if (!IsInside(pos) || !Troops[pos].IsValid() || GetTroopNote(pos) is not { Dragged: true } note) return null;
    var front = pos + note.Facing;
    return IsInside(front) && Troops[front] is var ahead && ahead.IsValid() && ahead.Player == Troops[pos].Player &&
           ahead.Type is TroopType.Centipede or TroopType.Segment && GetTroopNote(front).Tail == note.Tail + 1
      ? front
      : null;
  }

  /// <summary>The part of a centipede that decides for all the others.</summary>
  public Vector2I HeadOf(Vector2I pos) {
    while (FrontOf(pos) is { } front) pos = front;
    return pos;
  }

  /// <param name="afterPos">The one before.</param>
  /// <param name="isFree">Whether somebody is interested in it; everybody is, if it's null.</param>
  public Vector2I? FindNextUnactedUnit(Vector2I? afterPos, Func<Vector2I, bool>? isFree = null) {
    if (!IsMyTurn) return null;
    var after = afterPos is { } p && IsInside(p) ? (long)Grid.GridPositionToIndex(p) : -1L;
    Vector2I? firstMatch = null;
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != MyPlayerId) continue;
      var pos = Grid.IndexToGridPosition(index);
      if (isFree?.Invoke(pos) == false || !CanUnitAct(pos)) continue;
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
    return [.. DryGroundAround(from).Select(ground => new AttackTargetInfo(ground, 0u, 0u, false, false, Drenches: true)), .. Combat.TargetsOf(this, Me, from).Where(IsTileExplored).Select(target => {
      if (infiltrates) return new AttackTargetInfo(target, 0u, 0u, false, true);
      var forecast = Combat.Forecast(this, from, target);
      return new AttackTargetInfo(target, forecast.Damage, forecast.Retaliation, forecast.Kills, forecast.Dies,
        forecast.Converts);
    })];
  }

  /// <summary>Land that a unit of mine could flood from where it is.</summary>
  private IEnumerable<Vector2I> DryGroundAround(Vector2I from) {
    if (!Troops[from].IsValid() || !Troops[Troops[from].Type].Skills.HasSkill(Skill.Drench) || Combat.CheckReady(this, Me, from) != GameActionResult.Ok) yield break;
    var range = (int)Troops[Troops[from].Type].Range;
    for (var dy = -range; dy <= range; dy++) {
      for (var dx = -range; dx <= range; dx++) {
        var ground = from + new Vector2I(dx, dy);
        if (IsInside(ground) && Combat.CanDrench(this, Me, from, ground) && Combat.Check(this, Me, from, ground) == GameActionResult.Ok) yield return ground;
      }
    }
  }

  /// <summary>
  /// How a fight between any two units would end if the first one attacked right now, from as close as it needs to be: it
  /// doesn't matter whose turn it is. Null when the two would never fight.
  /// </summary>
  public AttackTargetInfo? ImagineDuel(Vector2I from, Vector2I target) {
    if (from == target || !IsTileExplored(from) || !IsTileExplored(target)) return null;
    var (attacker, defender) = (Troops[from], Troops[target]);
    if (!attacker.IsValid() || !defender.IsValid() || attacker.Player == defender.Player || AreTeammates(attacker.Player, defender.Player)) return null;
    var stats = Troops[attacker.Type];
    if (stats.Range == 0 || stats.Skills.HasSkill(Skill.Infiltrate) || (stats.Attack <= 0f && !stats.Skills.HasSkill(Skill.Convert))) return null;
    var forecast = Combat.Forecast(this, from, target, Math.Min(MatchExtensions.Distance(from, target), (int)stats.Range));
    return new AttackTargetInfo(target, forecast.Damage, forecast.Retaliation, forecast.Kills, forecast.Dies, forecast.Converts, Imagined: true);
  }

  /// <summary>
  /// What an enemy unit could do in its next turn if nobody else moved, as far as I can tell: where it could go, and which of
  /// my people it could reach. Null for whoever is no danger.
  /// </summary>
  public Threat? ImagineThreat(Vector2I from) {
    if (IsSpectator || MyPlayerId == 0 || !IsInside(from) || !IsTileExplored(from)) return null;
    var troop = Troops[from];
    if (!troop.IsValid() || troop.Player == MyPlayerId || this.AreFriends(Me, (int)troop.Player)) return null;
    var reach = this.ImagineReach(_movement, from, TileOverlays, TroopStatuses, IsTileExplored);
    var stats = Troops[troop.Type];
    if (stats.Range == 0 || (stats.Attack <= 0f && !stats.Skills.HasSkill(Skill.Convert))) return new Threat(reach, []);
    // Only who has dash hits after a walk.
    List<Vector2I> spots = stats.Skills.HasSkill(Skill.Dash) ? [from, .. reach] : [from];
    var targets = new List<Vector2I>();
    foreach (var (index, unit) in Troops.Troops()) {
      var pos = Grid.IndexToGridPosition(index);
      if ((unit.Player == MyPlayerId || AreTeammates(unit.Player, MyPlayerId)) && spots.Any(spot => MatchExtensions.Distance(spot, pos) <= (int)stats.Range)) targets.Add(pos);
    }
    return new Threat(reach, targets);
  }

  /// <summary>What an agent would get out of an enemy city.</summary>
  public (int StealStars, int RebelCount, string RebelKind)? GetInfiltratePreview(Vector2I attackerPos, Vector2I targetPos) {
    if (!IsMyTurn || !IsInside(attackerPos) || !Troops[attackerPos].IsValid()) return null;
    var skills = Troops[Troops[attackerPos].Type].Skills;
    if (!skills.HasSkill(Skill.Infiltrate) || Combat.Check(this, Me, attackerPos, targetPos) != GameActionResult.Ok)
      return null;
    var revolt = Combat.ForecastRevolt(this, targetPos);
    return (revolt.Stars, revolt.Rebels,
      skills.HasSkill(Skill.Fly) ? "Insect Eggs" : skills.HasSkill(Skill.Amphibious) ? "Mermaid Daggers" : skills.HasSkill(Skill.Water) ? "Pirates" : "Daggers");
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
      var reason = Reason(result, building.Cost, building.TechFor(TribeOf(MyPlayerId)));
      var stars = type switch {
        BuildingType.Market => Construction.MarketStars(this, pos),
        BuildingType.Clathrus => Construction.ClathrusStars(this, Me, pos),
        BuildingType.Sanctuary => Construction.SanctuaryStars(this, pos),
        BuildingType.IceBank => Economy.IceBankStars(this),
        _ => 0,
      };
      options.Add(new BuildOption(type, TechCatalog.BuildingDisplayName(type), building.Cost,
        Construction.PopulationOf(this, pos, type), reason == null, reason, (uint)stars, IsTooExpensive(result)));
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
      var result = Training.Check(this, Me, cityPos, type);
      var reason = result switch {
        GameActionResult.TileOccupied => IsMyTurn ? "City tile occupied" : NOT_YOUR_TURN,
        GameActionResult.WrongTile => "Needs water next to the city",
        _ => Reason(result, stats.Cost, stats.RequiredTech),
      };
      options.Add(new TrainOption(type, TechCatalog.TroopDisplayName(type), stats, reason == null, reason, IsTooExpensive(result)));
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
        TileActionKind.HarvestStarfish or TileActionKind.Explode or TileActionKind.Disembark;
      if (result is not (GameActionResult.Ok or GameActionResult.NotEnoughStars) && !isLater) continue;
      var cost = TileActions.CostOf(this, action);
      var reason = isLater && IsMyTurn ? "Next turn" : Reason(result, cost, null);
      var gained = action switch {
        TileActionKind.Disband => TileActions.RefundOf(this, pos),
        TileActionKind.HarvestStarfish => TileActions.STARFISH_STARS,
        TileActionKind.ClearForest => 1u,
        TileActionKind.Decompose when Construction.TypeAt(this, pos) is { } type => Buildings[type]?.Cost ?? 0u,
        _ => 0u,
      };
      options.Add(new TileActionOption(action, action == TileActionKind.ExamineRuin && Construction.IsParcel(this, pos) ? "Open Parcel" : TechCatalog.TileActionName(action), cost,
        TechCatalog.TileActionHint(this, pos, action), reason == null, reason, gained, isLater && IsMyTurn, IsTooExpensive(result)));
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

  private bool IsTooExpensive(GameActionResult result) => IsMyTurn && result == GameActionResult.NotEnoughStars;

  private string? Reason(GameActionResult result, uint cost, string? requiredTech) => result switch {
    _ when !IsMyTurn => NOT_YOUR_TURN,
    GameActionResult.Ok => null,
    GameActionResult.NotEnoughStars => $"Need {cost} coins",
    GameActionResult.TechLocked when requiredTech != null =>
      $"Requires {TechCatalog.TechDisplayName(TechTreeOf(MyPlayerId).Definition.Resolve(requiredTech))}",
    GameActionResult.BuildingAlreadyInCity => "Already built in city",
    GameActionResult.CityFull => "City is full",
    _ => TechCatalog.ActionResultMessage(result),
  };
}
