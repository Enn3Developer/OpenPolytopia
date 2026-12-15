namespace OpenPolytopia.Common;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>Computes reachable movement tiles on a grid using Dijkstra over integer step costs.</summary>
public class TroopMovement(TroopManager troopManager, Grid gameGrid) {
  public HashSet<Vector2I> ReachableTiles(Vector2I troopPosition, bool canClimb = false) {
    var reachable = new HashSet<Vector2I>();
    var startData = troopManager[troopPosition];
    if (!startData.IsValid()) return reachable;

    var troop = troopManager[startData.Type];
    var mover = startData.Player;
    var budget = troop.Movement * 2;

    var bestCost = new Dictionary<Vector2I, uint> { [troopPosition] = 0 };
    var frontier = new PriorityQueue<Vector2I, uint>();
    frontier.Enqueue(troopPosition, 0);

    while (frontier.TryDequeue(out var current, out var cost)) {
      if (cost > bestCost[current]) continue;

      if (current != troopPosition) {
        reachable.Add(current);
        if (IsTerminal(current, troop, mover)) continue;
      }

      var leavingRoad = IsRoad(gameGrid[current]);
      foreach (var direction in WrapperDirection.Directions) {
        var next = current + direction;
        if (!IsInsideGrid(next) || troopManager[next].IsValid()) continue;

        var nextTile = gameGrid[next];
        if (!troop.Skills.CanEnter(nextTile, canClimb) || !CanCrossInto(nextTile, direction)) continue;

        var newCost = cost + (leavingRoad && IsRoad(nextTile) ? 1u : 2u);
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

  public static bool IsRoad(Tile tile) =>
    tile.Roads || (tile.Kind == TileKind.Village && tile.Modifier == (int)VillageTileModifier.City);

  private bool IsTerminal(Vector2I position, Troop troop, uint mover) {
    var tile = gameGrid[position];
    if (tile.Kind == TileKind.Forest) return true;
    if (tile.Kind == TileKind.Mountain && !troop.Skills.HasSkill(Skill.Fly)) return true;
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
