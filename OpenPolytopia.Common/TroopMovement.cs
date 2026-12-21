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
    bool canEmbark = false, bool canDisembark = false, Func<uint, uint, bool>? areAllies = null,
    byte[]? tileOverlays = null, byte[]? troopStatuses = null, Func<uint, TribeType>? tribeOfPlayer = null) {
    var reachable = new HashSet<Vector2I>();
    if (!IsInsideGrid(troopPosition)) return reachable;

    var size = gameGrid.Size;
    var startIndex = gameGrid.GridPositionToIndex(troopPosition);
    var startData = troopManager[startIndex];
    if (!startData.IsValid()) return reachable;

    var startStatus = troopStatuses != null && startIndex < troopStatuses.Length
      ? (TroopStatusFlags)troopStatuses[startIndex]
      : TroopStatusFlags.None;
    if (startStatus.HasFlag(TroopStatusFlags.Frozen)) return reachable;

    var troop = troopManager[startData.Type];
    var mover = startData.Player;
    var budget = (troop.Movement + (startStatus.HasFlag(TroopStatusFlags.Boosted) ? 1u : 0u)) * 2;
    var isNaval = troop.Skills.HasSkill(Skill.Water);
    var isFlying = troop.Skills.HasSkill(Skill.Fly);
    var isAmphibious = troop.Skills.HasSkill(Skill.Amphibious);
    var hasCreep = troop.Skills.HasSkill(Skill.Creep);
    var hasSkate = troop.Skills.HasSkill(Skill.Skate);
    var moverTribe = tribeOfPlayer?.Invoke(mover);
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

          var currentOverlay = OverlayAt(tileOverlays, current);
          gameGrid.IndexToGridPosition(current, out var cx, out var cy);
          if (current != startIndex) {
            reachable.Add(new Vector2I((int)cx, (int)cy));
            if (IsTerminal(current, cx, cy, mover, isNaval, isFlying, isAmphibious, hasCreep, canClimb, currentOverlay,
                  moverTribe, areAllies))
              continue;
          }

          var leavingEffectiveRoad = !isNaval && !isFlying &&
                                     IsEffectiveRoad(gameGrid[current], currentOverlay, mover, moverTribe, areAllies);
          foreach (var direction in WrapperDirection.Directions) {
            var nx = (int)cx + direction.X;
            var ny = (int)cy + direction.Y;
            if ((uint)nx >= size || (uint)ny >= size) continue;

            var nextIndex = ((uint)ny * size) + (uint)nx;
            if (troopManager[nextIndex].IsValid()) continue;

            var nextTile = gameGrid[nextIndex];
            var nextOverlay = OverlayAt(tileOverlays, nextIndex);
            var isEmbarkTile = canEmbark && !isNaval && !isFlying && !isAmphibious && nextOverlay != TileOverlay.Ice &&
                               IsFriendlyPort(nextTile, mover, areAllies);
            var isDisembarkTile = canDisembark && canCarry && IsLandTile(nextTile, canClimb);

            if (!isEmbarkTile && !isDisembarkTile &&
                (!troop.Skills.CanEnter(nextTile, canClimb, canNavigate, nextOverlay) ||
                 !CanCrossInto(nextTile, direction)))
              continue;

            var stepCost = hasSkate && nextOverlay == TileOverlay.Ice
              ? 1u
              : !isNaval && !isFlying && leavingEffectiveRoad &&
                IsEffectiveRoad(nextTile, nextOverlay, mover, moverTribe, areAllies)
                ? 1u
                : 2u;
            var newCost = cost + stepCost;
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

  private static TileOverlay OverlayAt(byte[]? tileOverlays, uint index) =>
    tileOverlays != null && index < tileOverlays.Length ? (TileOverlay)tileOverlays[index] : TileOverlay.None;

  private static bool IsEffectiveRoad(Tile tile, TileOverlay overlay, uint mover, TribeType? moverTribe,
    Func<uint, uint, bool>? areAllies) =>
    CanUseRoad(tile, mover, areAllies) || (moverTribe == TribeType.Aquarion && overlay == TileOverlay.Flooded);

  private bool IsTerminal(uint index, uint x, uint y, uint mover, bool isNaval, bool isFlying, bool isAmphibious,
    bool hasCreep, bool canClimb, TileOverlay currentOverlay, TribeType? moverTribe, Func<uint, uint, bool>? areAllies) {
    var tile = gameGrid[index];
    if (!isNaval && !isFlying && !isAmphibious && currentOverlay != TileOverlay.Ice &&
        IsFriendlyPort(tile, mover, areAllies))
      return true;
    if (isNaval && IsLandTile(tile, canClimb)) return true;
    if (currentOverlay == TileOverlay.Algae && !isFlying && !hasCreep && moverTribe != TribeType.Cymanti) return true;
    if (tile.Kind == TileKind.Forest && !isFlying && !hasCreep &&
        !IsEffectiveRoad(tile, currentOverlay, mover, moverTribe, areAllies))
      return true;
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
