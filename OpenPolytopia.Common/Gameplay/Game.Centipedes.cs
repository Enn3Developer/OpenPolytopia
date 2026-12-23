namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Centipedes: a head that takes the orders, and segments that walk in the footsteps of the one in front.</summary>
public partial class Game {
  /// <summary>The segments behind every head that has some, the closest first.</summary>
  private readonly Dictionary<uint, List<uint>> _centipedeChains = [];

  public IReadOnlyList<Vector2I> GetCentipedeSegments(Vector2I head) =>
    IsInside(head) && _centipedeChains.TryGetValue(Grid.GridPositionToIndex(head), out var segments)
      ? [.. segments.Select(Grid.IndexToGridPosition)]
      : [];

  /// <summary>How many segments follow a part of a centipede, and whether it follows somebody itself.</summary>
  private (uint Behind, bool Dragged) PlaceInCentipede(uint index) {
    if (_centipedeChains.TryGetValue(index, out var tail)) return ((uint)tail.Count, false);
    foreach (var segments in _centipedeChains.Values) {
      var place = segments.IndexOf(index);
      if (place >= 0) return ((uint)(segments.Count - place - 1), true);
    }
    return (0, false);
  }

  /// <summary>All the tiles of the centipede that has a part on this one, head first; any other troop is alone.</summary>
  private List<Vector2I> WholeBodyOf(Vector2I position) {
    var index = Grid.GridPositionToIndex(position);
    foreach (var (head, segments) in _centipedeChains) {
      if (head == index || segments.Contains(index))
        return [Grid.IndexToGridPosition(head), .. segments.Select(Grid.IndexToGridPosition)];
    }
    return [position];
  }

  /// <summary>A centipede that has eaten leaves a new segment where it was, in front of the others.</summary>
  private void GrowTail(PlayerState player, Vector2I segment, Vector2I head) {
    Troops.SpawnTroop(segment, (uint)player.Id, 0, TroopType.Segment);
    SpendTurn(segment);
    var index = Grid.GridPositionToIndex(segment);
    if (!_centipedeChains.Remove(index, out var tail)) tail = [];
    tail.Insert(0, index);
    _centipedeChains[Grid.GridPositionToIndex(head)] = tail;
    LineUp(head);
  }

  /// <summary>Brings the segments along: each goes where the one in front of it was.</summary>
  private void DragTail(Vector2I from, Vector2I to) {
    var free = Grid.GridPositionToIndex(from);
    if (!_centipedeChains.Remove(free, out var tail)) return;
    for (var i = 0; i < tail.Count; i++) {
      var (old, now) = (tail[i], free);
      Troops.MoveTroop(Grid.IndexToGridPosition(old), Grid.IndexToGridPosition(now));
      MoveTroopAuxState(Grid.IndexToGridPosition(old), Grid.IndexToGridPosition(now));
      (tail[i], free) = (now, old);
    }
    _centipedeChains[Grid.GridPositionToIndex(to)] = tail;
    LineUp(to);
  }

  /// <summary>Every segment looks at the part it hangs from.</summary>
  private void LineUp(Vector2I head) {
    var front = head;
    foreach (var segment in GetCentipedeSegments(head)) {
      Face(segment, Compass.Towards(segment, front));
      front = segment;
    }
  }

  /// <summary>A part that was moved by somebody else keeps its place in the centipede.</summary>
  private void Reattach(Vector2I from, Vector2I to) {
    var (old, now) = (Grid.GridPositionToIndex(from), Grid.GridPositionToIndex(to));
    if (_centipedeChains.Remove(old, out var tail)) _centipedeChains[now] = tail;
    foreach (var segments in _centipedeChains.Values) {
      var place = segments.IndexOf(old);
      if (place >= 0) segments[place] = now;
    }
    LineUp(WholeBodyOf(to)[0]);
  }

  /// <summary>Takes a part out of its centipede. Returns what was hanging from it, now on its own.</summary>
  private List<uint> CutTail(uint index) {
    if (_centipedeChains.Remove(index, out var tail)) return tail;
    foreach (var (head, segments) in _centipedeChains) {
      var place = segments.IndexOf(index);
      if (place < 0) continue;
      var behind = segments[(place + 1)..];
      segments.RemoveRange(place, segments.Count - place);
      if (segments.Count == 0) _centipedeChains.Remove(head);
      return behind;
    }
    return [];
  }

  /// <summary>Segments left behind go on as a centipede of their own: the first one is the head, with the wounds it had.</summary>
  private void GrowHead(List<uint> parts) {
    var (index, head) = (parts[0], Grid.IndexToGridPosition(parts[0]));
    var wounds = this.MaxHpAt(head) - Math.Min(Troops[index].Hp, this.MaxHpAt(head));
    Troops.ModifyTroop(index, (ref TroopData data) => data.Type = TroopType.Centipede);
    var maxHp = this.MaxHpAt(head);
    Troops.ModifyTroop(index, (ref TroopData data) => data.Hp = maxHp - wounds);
    if (parts.Count > 1) _centipedeChains[index] = parts[1..];
  }
}
