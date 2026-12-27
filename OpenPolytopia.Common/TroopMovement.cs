namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Threading;
using Godot;

/// <summary>What the moving side knows, owns and sees; everything is optional.</summary>
public sealed record MovementOptions {
  public static readonly MovementOptions Default = new();

  /// <summary>Mountains can be climbed.</summary>
  public bool CanClimb { get; init; }
  /// <summary>Swimming units can leave the shallow water.</summary>
  public bool CanSail { get; init; } = true;
  /// <summary>Units that don't skate get further once they are on the ice.</summary>
  public bool CanGlide { get; init; }
  /// <summary>Walking units go aboard in friendly ports: their people know about ships.</summary>
  public bool CanEmbark { get; init; }
  /// <summary>Ships can put their passenger ashore, or on the ice.</summary>
  public bool CanDisembark { get; init; }
  public Func<uint, uint, bool>? AreAllies { get; init; }
  /// <summary>Whether two players are at peace: their cities are off limits to each other.</summary>
  public Func<uint, uint, bool>? AreAtPeace { get; init; }
  public Func<uint, TribeType>? TribeOf { get; init; }
  public byte[]? TileOverlays { get; init; }
  public byte[]? TroopStatuses { get; init; }
  /// <summary>Whether the mover has seen a tile; units don't walk into the unknown.</summary>
  public Func<uint, bool>? IsExplored { get; init; }
  /// <summary>Whether the troop on a tile is invisible to the mover, who can't plan around it.</summary>
  public Func<uint, bool>? IsHidden { get; init; }
  /// <summary>
  /// Whether somebody in the fog makes a unit stop on a tile. Who knows the whole board doesn't need to be told: enemies stop a unit
  /// wherever they are.
  /// </summary>
  public Func<uint, bool>? IsHeldFromFog { get; init; }
  /// <summary>Segments behind a centipede, which slow it down.</summary>
  public uint Tail { get; init; }
}

/// <summary>
/// Finds the tiles a troop can move to. A step costs one movement point, half a point from road to road, a little less than one onto
/// ice for units that skate or glide, and it can always be taken while some movement is left. Rough ground and enemies nearby stop a unit.
/// </summary>
public class TroopMovement(TroopManager troopManager, Grid gameGrid) {
  /// <summary>Costs are counted in tenths of a point, so that everything stays an integer.</summary>
  private const uint STEP_COST = 10;
  private const uint ROAD_COST = 5;
  /// <summary>However much ice there is on the way, it's worth one step more and never two.</summary>
  private const uint ICE_COST = 9;

  private readonly Effort[] _best = new Effort[gameGrid.Size * gameGrid.Size];
  private readonly uint[] _cameFrom = new uint[gameGrid.Size * gameGrid.Size];
  private readonly uint[] _visitedStamp = new uint[gameGrid.Size * gameGrid.Size];
  private readonly PriorityQueue<uint, Effort> _frontier = new();
  private readonly Lock _searchLock = new();
  private uint _stamp;

  /// <summary>What it takes to get to a tile: movement first, then how far the way strays from a straight line.</summary>
  private readonly record struct Effort(uint Cost, uint Detour) : IComparable<Effort> {
    public int CompareTo(Effort other) => Cost != other.Cost ? Cost.CompareTo(other.Cost) : Detour.CompareTo(other.Detour);
  }

  /// <summary>The tile whose way is wanted, with the best one found so far.</summary>
  private sealed class Goal(Vector2I from, Vector2I to) {
    public Effort Best { get; private set; }
    /// <summary>The tile of the last step; null until there is a way.</summary>
    public uint? Doorstep { get; private set; }

    /// <summary>How far a tile is from the line between the two ends.</summary>
    public uint DetourOf(int x, int y) =>
      (uint)Math.Abs(((to.X - from.X) * (y - from.Y)) - ((to.Y - from.Y) * (x - from.X)));

    public void Reach(int x, int y, uint doorstep, Effort effort) {
      if (x != to.X || y != to.Y || (Doorstep != null && effort.CompareTo(Best) >= 0)) return;
      (Best, Doorstep) = (effort, doorstep);
    }
  }

  public HashSet<Vector2I> ReachableTiles(Vector2I position, MovementOptions? options = null) =>
    IsInsideGrid(position) ? Search(position, options) : [];

  /// <summary>
  /// The tiles a troop steps on to get to another one, which comes last; none when it can't get there. Of all the ways
  /// that take the same movement it is the straightest.
  /// </summary>
  public List<Vector2I> FindPath(Vector2I from, Vector2I to, MovementOptions? options = null) {
    var path = new List<Vector2I>();
    if (!IsInsideGrid(from) || !IsInsideGrid(to)) return path;
    var goal = new Goal(from, to);
    lock (_searchLock) {
      if (!Search(from, options, goal).Contains(to) || goal.Doorstep is not { } step) return path;
      path.Add(to);
      for (var start = gameGrid.GridPositionToIndex(from); step != start; step = _cameFrom[step])
        path.Add(gameGrid.IndexToGridPosition(step));
    }
    path.Reverse();
    return path;
  }

  private HashSet<Vector2I> Search(Vector2I position, MovementOptions? options, Goal? goal = null) {
    var reachable = new HashSet<Vector2I>();
    var startIndex = gameGrid.GridPositionToIndex(position);
    var data = troopManager[startIndex];
    if (!data.IsValid()) return reachable;

    var mover = new Mover(data, troopManager[data.Type], options ?? MovementOptions.Default);
    var status = mover.StatusAt(startIndex);
    if (status.HasFlag(TroopStatusFlags.Frozen)) return reachable;
    var budget = PointsOf(mover.Troop, status, mover.Options.Tail) * STEP_COST;
    if (budget == 0) return reachable;

    lock (_searchLock) {
      if (++_stamp == 0) {
        Array.Clear(_visitedStamp);
        _stamp = 1;
      }

      try {
        _visitedStamp[startIndex] = _stamp;
        _best[startIndex] = default;
        _frontier.Enqueue(startIndex, default);
        while (_frontier.TryDequeue(out var current, out var effort)) {
          if (effort.CompareTo(_best[current]) <= 0) Expand(mover, current, effort, budget, reachable, goal);
        }
      }
      finally {
        _frontier.Clear();
      }
    }

    return reachable;
  }

  /// <summary>Movement points of a troop for this turn.</summary>
  public static uint PointsOf(Troop troop, TroopStatusFlags status, uint tail = 0) {
    if (troop.Movement == 0) return 0;
    // Whoever drags a tail goes one step at a time, no matter what a shaman says.
    if (tail > 0) return 1;
    var points = troop.Movement;
    // A bubble doesn't go any faster because a shaman is shouting at it.
    if ((status & (TroopStatusFlags.Boosted | TroopStatusFlags.Bubbled)) != 0) points++;
    if (status.HasFlag(TroopStatusFlags.Poisoned)) points = Math.Max(1, points - 1);
    return points;
  }

  private void Expand(in Mover mover, uint current, Effort effort, uint budget, HashSet<Vector2I> reachable,
    Goal? goal) {
    var size = gameGrid.Size;
    var currentTile = gameGrid[current];
    var leavingRoad = mover.UsesRoads && mover.IsFastRoad(currentTile, mover.OverlayAt(current));
    gameGrid.IndexToGridPosition(current, out var cx, out var cy);

    foreach (var direction in WrapperDirection.Directions) {
      var nx = (int)cx + direction.X;
      var ny = (int)cy + direction.Y;
      if ((uint)nx >= size || (uint)ny >= size) continue;

      var next = ((uint)ny * size) + (uint)nx;
      if (!mover.Knows(next)) continue;

      var tile = gameGrid[next];
      var overlay = mover.OverlayAt(next);
      var embarks = mover.Embarks(tile, overlay);
      var disembarks = mover.Disembarks(tile, overlay);
      if (!embarks && !disembarks && (!mover.CanEnter(tile, overlay) || !mover.CanCross(currentTile, tile, direction)))
        continue;

      var occupant = mover.VisibleTroopAt(troopManager[next], next);
      if (occupant.IsValid() && !mover.CanPassThrough(occupant)) continue;
      if (!occupant.IsValid() && mover.CanStay(tile)) reachable.Add(new Vector2I(nx, ny));

      var onRoad = leavingRoad && mover.IsFastRoad(tile, overlay);
      var stride = onRoad ? ROAD_COST : mover.Slides(tile, overlay) ? ICE_COST : STEP_COST;
      var arrival = new Effort(effort.Cost + stride, effort.Detour + (goal?.DetourOf(nx, ny) ?? 0));
      goal?.Reach(nx, ny, current, arrival);
      if (arrival.Cost >= budget || embarks || disembarks || mover.IsStoppedBy(tile, overlay, onRoad) ||
          IsHeldAt(mover, next, (uint)nx, (uint)ny))
        continue;
      if (_visitedStamp[next] == _stamp && _best[next].CompareTo(arrival) <= 0) continue;

      _visitedStamp[next] = _stamp;
      _best[next] = arrival;
      _cameFrom[next] = current;
      _frontier.Enqueue(next, arrival);
    }
  }

  /// <summary>Whether an enemy next to the tile makes the unit stop there. Those in the fog do as well, even if nobody can see why.</summary>
  private bool IsHeldAt(in Mover mover, uint tile, uint x, uint y) {
    if (mover.SlipsAway) return false;
    if (mover.Options.IsHeldFromFog?.Invoke(tile) == true) return true;
    var size = gameGrid.Size;
    foreach (var direction in WrapperDirection.Directions) {
      var nx = (int)x + direction.X;
      var ny = (int)y + direction.Y;
      if ((uint)nx >= size || (uint)ny >= size) continue;
      var index = ((uint)ny * size) + (uint)nx;
      var troop = mover.VisibleTroopAt(troopManager[index], index);
      if (troop.IsValid() && troop.Type != TroopType.Segment && !mover.IsFriend(troop.Player)) return true;
    }
    return false;
  }

  public static bool IsGround(Tile tile) =>
    tile.Kind is TileKind.Field or TileKind.Forest or TileKind.Mountain or TileKind.Village;

  public static bool IsWater(Tile tile) => tile.Kind is TileKind.Water or TileKind.Ocean;

  public static bool IsLandTile(Tile tile, bool canClimb) => tile.Kind switch {
    TileKind.Field or TileKind.Forest or TileKind.Village => true,
    TileKind.Mountain => canClimb,
    _ => false,
  };

  /// <summary>Whether a crew gets off its ship on a tile: on dry land, and on the ice as well.</summary>
  public static bool IsLanding(Tile tile, TileOverlay overlay) => IsGround(tile) ? overlay != TileOverlay.Flooded : overlay == TileOverlay.Ice;

  public static bool IsFriendlyPort(Tile tile, uint playerId, Func<uint, uint, bool>? areAllies = null) =>
    Gameplay.Construction.IsPort(tile) && tile.Owner > 0 &&
    (tile.Owner == (int)playerId || (areAllies != null && areAllies(playerId, (uint)tile.Owner)));

  /// <summary>Whether a tile counts as road: built ones, bridges, and every village and city.</summary>
  public static bool IsRoad(Tile tile) => tile.Roads || tile.Kind == TileKind.Village;

  public static bool IsBridge(Tile tile) => tile.Roads && tile.Kind == TileKind.Water;

  public static bool CanUseRoad(Tile tile, uint mover, Func<uint, uint, bool>? areAllies = null) =>
    IsRoad(tile) && (tile.Owner == 0 || tile.Owner == (int)mover ||
                     (tile.Owner > 0 && areAllies != null && areAllies(mover, (uint)tile.Owner)));

  /// <summary>Whether a bridge, if there is one, runs along the step and not across it.</summary>
  public static bool FollowsBridges(Tile from, Tile to, Vector2I direction) =>
    IsAlong(from, direction) && IsAlong(to, direction);

  private static bool IsAlong(Tile tile, Vector2I direction) => !IsBridge(tile) ||
    tile.GetCustomData<BridgeData>().Direction switch {
      BridgeDirection.Horizontal => direction.X != 0,
      _ => direction.Y != 0,
    };

  private bool IsInsideGrid(Vector2I position) =>
    (uint)position.X < gameGrid.Size && (uint)position.Y < gameGrid.Size;

  /// <summary>The unit on the move, with what its skills and its owner allow.</summary>
  private readonly struct Mover {
    private readonly bool _swims;
    private readonly bool _flies;
    private readonly bool _isAmphibious;
    private readonly bool _creeps;
    private readonly bool _skates;
    private readonly bool _hides;
    private readonly bool _walksOnAlgae;
    private readonly uint _player;

    public Troop Troop { get; }
    public MovementOptions Options { get; }
    public bool UsesRoads { get; }
    /// <summary>Whether enemies nearby don't hold it.</summary>
    public bool SlipsAway { get; }

    public Mover(TroopData data, Troop troop, MovementOptions options) {
      Troop = troop;
      Options = options;
      _player = data.Player;
      _swims = troop.Skills.HasSkill(Skill.Water);
      _flies = troop.Skills.HasSkill(Skill.Fly);
      _isAmphibious = troop.Skills.HasSkill(Skill.Amphibious);
      _creeps = troop.Skills.HasSkill(Skill.Creep);
      _skates = troop.Skills.HasSkill(Skill.Skate);
      _hides = troop.Skills.HasSkill(Skill.Hide);
      SlipsAway = _hides || troop.Skills.HasSkill(Skill.Sneak);
      UsesRoads = !_swims && !_flies && !_creeps && !_skates && !_isAmphibious;
      _walksOnAlgae = options.TribeOf?.Invoke(data.Player).GrowsFungi() ?? false;
    }

    public bool IsFriend(uint player) => player == _player || (Options.AreAllies?.Invoke(_player, player) ?? false);
    public bool Knows(uint index) => Options.IsExplored?.Invoke(index) ?? true;

    public TileOverlay OverlayAt(uint index) =>
      Options.TileOverlays is { } overlays && index < overlays.Length ? (TileOverlay)overlays[index] : TileOverlay.None;

    public TroopStatusFlags StatusAt(uint index) =>
      Options.TroopStatuses is { } statuses && index < statuses.Length
        ? (TroopStatusFlags)statuses[index]
        : TroopStatusFlags.None;

    public TroopData VisibleTroopAt(TroopData troop, uint index) =>
      troop.IsValid() && Options.IsHidden != null && Options.IsHidden(index) ? default : troop;

    /// <summary>Own and allied units step aside; the ones in hiding slip past everybody.</summary>
    public bool CanPassThrough(TroopData other) => _hides || IsFriend(other.Player);

    public bool CanEnter(Tile tile, TileOverlay overlay) =>
      Troop.Skills.CanEnter(tile, Options.CanClimb, Options.CanSail, overlay);

    public bool CanCross(Tile from, Tile to, Vector2I direction) =>
      _swims || _flies || _isAmphibious || FollowsBridges(from, to, direction);

    /// <summary>Whoever walks into a port goes aboard, unless it's frozen.</summary>
    public bool Embarks(Tile tile, TileOverlay overlay) =>
      Options.CanEmbark && !_swims && !_flies && !_isAmphibious && overlay != TileOverlay.Ice &&
      IsFriendlyPort(tile, _player, Options.AreAllies);

    /// <summary>Whether a ship is left behind on the shore, or at the edge of the ice. Over flooded land it just goes on, slowly.</summary>
    public bool Disembarks(Tile tile, TileOverlay overlay) =>
      Options.CanDisembark && _swims && Troop.Skills.HasSkill(Skill.Carry) && IsLanding(tile, overlay) && (!IsGround(tile) || IsLandTile(tile, Options.CanClimb));

    /// <summary>A unit doesn't stay in the city of somebody it is at peace with.</summary>
    public bool CanStay(Tile tile) =>
      tile.Kind != TileKind.Village || tile.Owner <= 0 || tile.Owner == (int)_player ||
      Options.AreAtPeace == null || !Options.AreAtPeace(_player, (uint)tile.Owner);

    public bool IsFastRoad(Tile tile, TileOverlay overlay) =>
      overlay != TileOverlay.Ice && CanUseRoad(tile, _player, Options.AreAllies);

    /// <summary>Whether a step onto a tile takes less out of the unit than any other. Swimmers don't get anything out of ice, and neither do flyers.</summary>
    public bool Slides(Tile tile, TileOverlay overlay) =>
      (_skates || (Options.CanGlide && !_swims && !_flies)) && IsWater(tile) && overlay == TileOverlay.Ice;

    /// <summary>Whether the ground itself makes the unit stop.</summary>
    public bool IsStoppedBy(Tile tile, TileOverlay overlay, bool onRoad) {
      if (_flies) return false;
      if (tile.Kind == TileKind.Mountain) return true;
      if (_swims) return !IsWater(tile);
      if (_skates) return !(IsWater(tile) && overlay == TileOverlay.Ice);
      if (_isAmphibious) return IsGround(tile) && overlay != TileOverlay.Flooded;
      if (overlay == TileOverlay.Algae) return !_creeps && !_walksOnAlgae;
      return tile.Kind == TileKind.Forest && !onRoad && !_creeps;
    }
  }
}
