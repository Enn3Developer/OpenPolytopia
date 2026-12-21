namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Threading;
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

  private readonly uint[] _bestCost = new uint[gameGrid.Size * gameGrid.Size];
  private readonly uint[] _visitedStamp = new uint[gameGrid.Size * gameGrid.Size];
  private readonly PriorityQueue<uint, uint> _frontier = new();
  private readonly Lock _searchLock = new();
  private uint _stamp;

  public HashSet<Vector2I> ReachableTiles(Vector2I troopPosition, bool canClimb = false, bool canNavigate = true,
    bool canEmbark = false, bool canDisembark = false, Func<uint, uint, bool>? areAllies = null) {
    var reachable = new HashSet<Vector2I>();
    if (!IsInsideGrid(troopPosition)) return reachable;

    var size = gameGrid.Size;
    var startIndex = gameGrid.GridPositionToIndex(troopPosition);
    var startData = troopManager[startIndex];
    if (!startData.IsValid()) return reachable;

    var troop = troopManager[startData.Type];
    var mover = startData.Player;
    var budget = troop.Movement * 2;
    var isNaval = troop.Skills.HasSkill(Skill.Water);
    var isFlying = troop.Skills.HasSkill(Skill.Fly);
    var hasCreep = troop.Skills.HasSkill(Skill.Creep);
    var canCarry = isNaval && troop.Skills.HasSkill(Skill.Carry);

    lock (_searchLock) {
      if (++_stamp == 0) {
        Array.Clear(_visitedStamp);
        _stamp = 1;
      }
      var stamp = _stamp;

      try {
        _visitedStamp[startIndex] = stamp;
        _bestCost[startIndex] = 0;
        _frontier.Enqueue(startIndex, 0);

        while (_frontier.TryDequeue(out var current, out var cost)) {
          if (cost > _bestCost[current]) continue;

          gameGrid.IndexToGridPosition(current, out var cx, out var cy);
          if (current != startIndex) {
            reachable.Add(new Vector2I((int)cx, (int)cy));
            if (IsTerminal(current, cx, cy, mover, isNaval, isFlying, hasCreep, canClimb, areAllies)) continue;
          }

          var leavingRoad = !isNaval && !isFlying && CanUseRoad(gameGrid[current], mover, areAllies);
          foreach (var direction in WrapperDirection.Directions) {
            var nx = (int)cx + direction.X;
            var ny = (int)cy + direction.Y;
            if ((uint)nx >= size || (uint)ny >= size) continue;

            var nextIndex = ((uint)ny * size) + (uint)nx;
            if (troopManager[nextIndex].IsValid()) continue;

            var nextTile = gameGrid[nextIndex];
            var isEmbarkTile = canEmbark && !isNaval && !isFlying && IsFriendlyPort(nextTile, mover, areAllies);
            var isDisembarkTile = canDisembark && canCarry && IsLandTile(nextTile, canClimb);

            if (!isEmbarkTile && !isDisembarkTile &&
                (!troop.Skills.CanEnter(nextTile, canClimb, canNavigate) || !CanCrossInto(nextTile, direction)))
              continue;

            var newCost = cost + (leavingRoad && CanUseRoad(nextTile, mover, areAllies) ? 1u : 2u);
            if (newCost > budget || (_visitedStamp[nextIndex] == stamp && _bestCost[nextIndex] <= newCost)) continue;

            _visitedStamp[nextIndex] = stamp;
            _bestCost[nextIndex] = newCost;
            _frontier.Enqueue(nextIndex, newCost);
          }
        }
      }
      finally {
        _frontier.Clear();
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

  public static bool IsFriendlyPort(Tile tile, uint playerId, Func<uint, uint, bool>? areAllies = null) =>
    tile.Kind == TileKind.Water && tile.Building == (int)WaterTileBuilding.Port && tile.Owner > 0 &&
    (tile.Owner == (int)playerId || (areAllies != null && areAllies(playerId, (uint)tile.Owner)));

  public static bool IsRoad(Tile tile) =>
    tile.Roads || (tile.Kind == TileKind.Village && tile.Modifier == (int)VillageTileModifier.City);

  public static bool CanUseRoad(Tile tile, uint mover, Func<uint, uint, bool>? areAllies = null) =>
    IsRoad(tile) && (tile.Owner == 0 || tile.Owner == (int)mover ||
                     (tile.Owner > 0 && areAllies != null && areAllies(mover, (uint)tile.Owner)));

  private bool IsTerminal(uint index, uint x, uint y, uint mover, bool isNaval, bool isFlying, bool hasCreep,
    bool canClimb, Func<uint, uint, bool>? areAllies) {
    var tile = gameGrid[index];
    if (!isNaval && !isFlying && IsFriendlyPort(tile, mover, areAllies)) return true;
    if (isNaval && IsLandTile(tile, canClimb)) return true;
    if (tile.Kind == TileKind.Forest && !isFlying && !hasCreep && !CanUseRoad(tile, mover, areAllies)) return true;
    if (tile.Kind == TileKind.Mountain && !isFlying && !hasCreep) return true;
    return !hasCreep && IsAdjacentToEnemy(x, y, mover, areAllies);
  }

  private bool IsAdjacentToEnemy(uint x, uint y, uint mover, Func<uint, uint, bool>? areAllies) {
    var size = gameGrid.Size;
    foreach (var direction in WrapperDirection.Directions) {
      var nx = (int)x + direction.X;
      var ny = (int)y + direction.Y;
      if ((uint)nx >= size || (uint)ny >= size) continue;
      var troop = troopManager[((uint)ny * size) + (uint)nx];
      if (troop.IsValid() && troop.Player != mover && (areAllies == null || !areAllies(mover, troop.Player)))
        return true;
    }
    return false;
  }

  private bool IsInsideGrid(Vector2I position) =>
    (uint)position.X < gameGrid.Size && (uint)position.Y < gameGrid.Size;

  private static bool CanCrossInto(Tile tile, Vector2I direction) {
    if (!tile.Roads || tile.Kind != TileKind.Water) return true;
    return tile.GetCustomData<BridgeData>().Direction switch {
      BridgeDirection.Vertical when direction.X != 0 && direction.Y == 0 => false,
      BridgeDirection.Horizontal when direction.Y != 0 && direction.X == 0 => false,
      _ => true,
    };
  }
}
