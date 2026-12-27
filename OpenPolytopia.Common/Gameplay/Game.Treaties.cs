namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What treaties do to the board, and to whoever is in the wrong place when they end.</summary>
public partial class Game {
  public GameActionResult PerformDiplomacyAction(int actorId, int targetId, DiplomacyAction action) {
    var turnResult = CheckTurn(actorId, out var actor);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (this[targetId] is not { } target) return GameActionResult.InvalidParameters;
    var check = Diplomacy.Check(actor, target, action, Turn);
    if (check != GameActionResult.Ok) return check;

    actor.Stars -= Diplomacy.CostOf(actor, action);
    Diplomacy.Do(actor, target, action, Turn);
    if (action == DiplomacyAction.EstablishEmbassy) {
      // The ambassador sees the city that they live in, and what is around it.
      if (HeartOf(target) is > 0 and var home) RevealAround(actor, Grid.IndexToGridPosition(Cities.GetIndex(home)), radius: 1);
      Settle();
    }
    else if (action == DiplomacyAction.BreakPeace) {
      LeaveLandOf(target.Id, actor);
      Settle();
    }
    return GameActionResult.Ok;
  }

  /// <summary>
  /// Whoever breaks a treaty has to leave: their troops go to the closest place outside of the borders, and are gone if there is none.
  /// </summary>
  private void LeaveLandOf(int owner, PlayerState guest) {
    var guests = Troops.Troops().Where(e => e.Troop.Player == (uint)guest.Id && Grid[e.Index].Owner == owner).Select(e => e.Index).ToList();
    foreach (var from in guests.Select(Grid.IndexToGridPosition)) {
      if (!Troops[from].IsValid()) continue;
      if (FindWayOut(from, owner) is not { } to) {
        Board.Remove(from);
        continue;
      }
      Board.Push(from, to);
      RevealAround(guest, to, VisionRadiusAt(to, Troops[to].Type));
    }
  }

  /// <summary>The closest place out of somebody's land; between two of them, the one on the way the troop came from.</summary>
  private Vector2I? FindWayOut(Vector2I start, int owner) {
    var (troop, ways) = (Troops[start], Compass.FanOut(-this.FacingAt(start)).ToList());
    var visited = new HashSet<Vector2I> { start };
    var queue = new Queue<Vector2I>([start]);
    while (queue.TryDequeue(out var at)) {
      foreach (var next in ways.Select(way => at + way)) {
        if (!Board.IsInside(next) || !visited.Add(next)) continue;
        if (Grid[next].Owner != owner && !Troops[next].IsValid() && this.CanStand((int)troop.Player, troop.Type, next)) return next;
        queue.Enqueue(next);
      }
    }
    return null;
  }
}
