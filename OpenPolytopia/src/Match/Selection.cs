namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What the player has picked on the board, what they point at, and what the one could do to the other.</summary>
internal sealed class Selection(ClientGameState state) {
  public Vector2I? Tile { get; private set; }
  /// <summary>Whether it's about the ground, and not about the unit that stands on it.</summary>
  public bool IsGround { get; private set; }
  /// <summary>The tile below the pointer.</summary>
  public Vector2I? Hovered { get; private set; }
  /// <summary>Where the unit can go.</summary>
  public HashSet<Vector2I> Reach { get; private set; } = [];
  /// <summary>Whom it can hit from where it stands.</summary>
  public List<AttackTargetInfo> Targets { get; private set; } = [];

  /// <summary>The city whose land is in question: the one selected, or the one that the selected ground belongs to.</summary>
  public uint City => Tile is { } at && state.IsTileExplored(at) && (IsGround || !state.Troops[at].IsValid()) && state.Grid[at] is { Owner: > 0 } ground ? (uint)ground.City : 0;

  /// <summary>What an enemy could do in its next turn, if it's one of them.</summary>
  public Threat? Threat => Tile is { } enemy && !IsGround ? state.ImagineThreat(enemy) : null;

  /// <summary>The attack below the pointer, or what would come out of it if the selected unit could.</summary>
  public AttackTargetInfo? Attack {
    get {
      if (Hovered is not { } target) return null;
      if (CanHit(target)) return Targets.Find(one => one.Position == target);
      return Tile is { } unit && !IsGround && !Reach.Contains(target) ? state.ImagineDuel(unit, target) : null;
    }
  }

  public bool CanHit(Vector2I tile) => Targets.Exists(target => target.Position == tile);

  public void Pick(Vector2I? tile, bool isGround = false) => (Tile, IsGround) = (tile, isGround);
  /// <summary>Looks at the other thing on the same tile.</summary>
  public void TurnOver() => IsGround = !IsGround;

  /// <summary>Goes along with a unit that has moved, or is gone.</summary>
  public void Follow(Vector2I from, Vector2I? to) {
    if (Tile == from) Pick(to);
  }

  /// <returns>Whether the pointer was somewhere else before.</returns>
  public bool Point(Vector2I? tile) {
    if (tile == Hovered) return false;
    Hovered = tile;
    return true;
  }

  /// <summary>Works out what the unit can do now.</summary>
  /// <param name="isFree">Whether it would listen to an order.</param>
  public void Refresh(bool isFree) {
    if (Tile is { } old && !state.IsInside(old)) Tile = null;
    if (Tile is { } at && !state.Troops[at].IsValid()) IsGround = false;
    (Reach, Targets) = Tile is { } unit && !IsGround && isFree ? (state.GetReachableTiles(unit), state.GetAttackableTargets(unit)) : ([], []);
  }
}
