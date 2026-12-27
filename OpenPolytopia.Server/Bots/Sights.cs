namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Everything worth walking to that a bot has seen.</summary>
internal sealed class Sights {
  private readonly BotTurn _turn;
  private readonly List<Vector2I> _prizes = [], _ruins = [], _enemies = [], _inNeed;

  public IReadOnlyList<Vector2I> Enemies => _enemies;

  public Sights(BotTurn turn) {
    (_turn, _inNeed) = (turn, turn.IsBeginner ? [] : Guard.CitiesInNeed(turn));
    foreach (var index in turn.Visible) {
      var at = turn.Game.Grid.IndexToGridPosition(index);
      if (turn.IsPrize(at)) _prizes.Add(at);
      if (turn.Game.Grid[index].Ruin) _ruins.Add(at);
      if (turn.HoldsEnemy(at)) _enemies.Add(at);
    }
  }

  /// <summary>How good it is for a unit to be somewhere, before anybody thinks of what could happen to it there.</summary>
  public double WorthOf(Vector2I at, Troop unit) {
    var (game, nature, tile) = (_turn.Game, _turn.Nature, _turn.Game.Grid[at]);
    var worth = 0.0;
    if (_turn.IsPrize(at)) worth += 100.0;
    if (tile.Ruin) worth += 80.0;
    if (_prizes.Count > 0) worth += Math.Max(0.0, 24.0 - (WayTo(_prizes, at) * 3.5));
    if (_ruins.Count > 0) worth += Math.Max(0.0, 18.0 - (WayTo(_ruins, at) * 3.0));
    if (_enemies.Count > 0) {
      var way = WayTo(_enemies, at);
      // Archers and catapults don't have to stand in the front row.
      var isTooClose = unit.Range > 1 && way == 1;
      if (unit.Skills.HasSkill(Skill.Dash) && way <= (int)unit.Range) worth += (isTooClose ? 11.0 : 16.0) * nature.Chase;
      else worth += (Math.Max(0.0, 14.0 - (way * 2.5)) * nature.Chase) - (isTooClose ? 6.0 : 0.0);
    }
    // Whoever can't help themselves has to be helped.
    if (_inNeed.Count > 0) worth += Math.Max(0.0, 30.0 - (WayTo(_inNeed, at) * 7.0));

    var radius = tile.Kind == TileKind.Mountain || unit.Skills.HasSkill(Skill.Scout) ? 2 : 1;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var next = at + new Vector2I(dx, dy);
        if (game.IsInside(next) && !_turn.Sees(next)) worth += 4.0 * nature.Wander;
      }
    }
    return worth;
  }

  private static int WayTo(List<Vector2I> places, Vector2I from) {
    var shortest = int.MaxValue;
    foreach (var place in places) shortest = Math.Min(shortest, MatchExtensions.Distance(from, place));
    return shortest;
  }
}
