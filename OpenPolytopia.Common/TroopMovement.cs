namespace OpenPolytopia.Common;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>Computes reachable movement tiles on a grid using Dijkstra over integer step costs.</summary>
public class TroopMovement(TroopManager troopManager, Grid gameGrid) {
  public const string SAILING = "sailing";
  public const string NAVIGATION = "navigation";
  public const string RAMMING = "ramming";
  public const string FOREST_MAGIC = "forest_magic";
  public const string HUNTING = "hunting";
  public const string FORESTRY = "forestry";
  public const string SANCTUARY = "sanctuary";
  public const string CHIVALRY = "chivalry";
  public const string DRAGON_TAMING = "dragon_taming";
  public const string SMITHERY = "smithery";

  public HashSet<Vector2I> ReachableTiles(Vector2I troopPosition, bool canClimb = false, bool canNavigate = true,
    bool canEmbark = false, bool canDisembark = false) {
    var reachable = new HashSet<Vector2I>();
    var startData = troopManager[troopPosition];
    if (!startData.IsValid()) return reachable;

    var troop = troopManager[startData.Type];
    var mover = startData.Player;
    var budget = troop.Movement * 2;
    var isNaval = troop.Skills.HasSkill(Skill.Water);
    var isFlying = troop.Skills.HasSkill(Skill.Fly);
    var canCarry = isNaval && troop.Skills.HasSkill(Skill.Carry);

    var bestCost = new Dictionary<Vector2I, uint> { [troopPosition] = 0 };
    var frontier = new PriorityQueue<Vector2I, uint>();
    frontier.Enqueue(troopPosition, 0);

    while (frontier.TryDequeue(out var current, out var cost)) {
      if (cost > bestCost[current]) continue;

      if (current != troopPosition) {
        reachable.Add(current);
        if (IsTerminal(current, troop, mover, isNaval, isFlying, canClimb)) continue;
      }

      var leavingRoad = !isNaval && !isFlying && CanUseRoad(gameGrid[current], mover);
      foreach (var direction in WrapperDirection.Directions) {
        var next = current + direction;
        if (!IsInsideGrid(next) || troopManager[next].IsValid()) continue;

        var nextTile = gameGrid[next];
        var isEmbarkTile = canEmbark && !isNaval && !isFlying && IsFriendlyPort(nextTile, mover);
        var isDisembarkTile = canDisembark && canCarry && IsLandTile(nextTile, canClimb);

        if (!isEmbarkTile && !isDisembarkTile &&
            (!troop.Skills.CanEnter(nextTile, canClimb, canNavigate) || !CanCrossInto(nextTile, direction)))
          continue;

        var newCost = cost + (leavingRoad && CanUseRoad(nextTile, mover) ? 1u : 2u);
        if (newCost > budget || (bestCost.TryGetValue(next, out var known) && known <= newCost)) continue;

        bestCost[next] = newCost;
        frontier.Enqueue(next, newCost);
      }
    }

    return reachable;
  }

  public async IAsyncEnumerable<Vector2I> DiscoverPathAsync(Vector2I troopPosition) {
    await Task.Yield();
    foreach (var position in ReachableTiles(troopPosition)) yield return position;
  }

  public static bool IsGround(Tile tile) =>
    tile.Kind is TileKind.Field or TileKind.Forest or TileKind.Mountain or TileKind.Village;

  public static bool IsLandTile(Tile tile, bool canClimb) => tile.Kind switch {
    TileKind.Field or TileKind.Forest or TileKind.Village => true,
    TileKind.Mountain => canClimb,
    _ => false,
  };

  public static bool IsFriendlyPort(Tile tile, uint playerId) =>
    tile.Kind == TileKind.Water && tile.Building == (int)WaterTileBuilding.Port && tile.Owner == (int)playerId;

  public static bool IsRoad(Tile tile) =>
    tile.Roads || (tile.Kind == TileKind.Village && tile.Modifier == (int)VillageTileModifier.City);

  public static bool CanUseRoad(Tile tile, uint mover) =>
    IsRoad(tile) && (tile.Owner == 0 || tile.Owner == (int)mover);

  private bool IsTerminal(Vector2I position, Troop troop, uint mover, bool isNaval, bool isFlying, bool canClimb) {
    var tile = gameGrid[position];
    if (!isNaval && !isFlying && IsFriendlyPort(tile, mover)) return true;
    if (isNaval && IsLandTile(tile, canClimb)) return true;
    if (tile.Kind == TileKind.Forest && !isFlying && !CanUseRoad(tile, mover)) return true;
    if (tile.Kind == TileKind.Mountain && !isFlying) return true;
    return IsAdjacentToEnemy(position, mover);
  }

  private bool IsAdjacentToEnemy(Vector2I position, uint mover) {
    foreach (var direction in WrapperDirection.Directions) {
      var neighbor = position + direction;
      if (!IsInsideGrid(neighbor)) continue;
      var troop = troopManager[neighbor];
      if (troop.IsValid() && troop.Player != mover) return true;
    }
    return false;
  }

  private bool IsInsideGrid(Vector2I position) =>
    position.X >= 0 && position.X < gameGrid.Size && position.Y >= 0 && position.Y < gameGrid.Size;

  private static bool CanCrossInto(Tile tile, Vector2I direction) {
    if (!tile.Roads || tile.Kind != TileKind.Water) return true;
    return tile.GetCustomData<BridgeData>().Direction switch {
      BridgeDirection.Vertical when WrapperDirection.Horizontal.Contains(direction) => false,
      BridgeDirection.Horizontal when WrapperDirection.Vertical.Contains(direction) => false,
      _ => true,
    };
  }
}
