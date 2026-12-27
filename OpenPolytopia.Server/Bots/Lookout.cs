namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// The board as a bot knows it, to try things out: who would walk into a city if nobody was there. What it can't see is not on it.
/// </summary>
internal sealed class Lookout {
  private readonly BotTurn _turn;
  private readonly TroopManager _board;
  private readonly TroopMovement _movement;
  private readonly byte[] _overlays;
  private readonly byte[] _statuses;
  private readonly List<Vector2I> _enemies = [];
  private readonly Dictionary<Vector2I, List<Vector2I>> _comers = [];

  public Lookout(BotTurn turn) {
    var game = turn.Game;
    (_turn, _board) = (turn, new TroopManager(game.Grid.Size, game.Data.Troops));
    foreach (var (index, troop) in game.Troops.Troops()) {
      var position = game.Grid.IndexToGridPosition(index);
      if (!turn.Visible.Contains(index) || game.IsTroopHiddenFrom(turn.Id, position)) continue;
      _board.SetRaw(index, troop.Raw);
      // Segments can't take anything on their own.
      if (troop.Type != TroopType.Segment && IsHostile((int)troop.Player)) _enemies.Add(position);
    }
    _movement = new TroopMovement(_board, game.Grid);
    (_overlays, _statuses) = (game.Board.CopyOverlays(), game.Board.CopyStatuses());
  }

  /// <summary>The enemies that can be in a city on their next turn if nobody stands in it.</summary>
  public List<Vector2I> ComersTo(Vector2I city) =>
    _comers.TryGetValue(city, out var known) ? known : _comers[city] = FindComers(city, null);

  /// <summary>Whether somebody can walk into a city after whoever is in it has gone out to take the place of an enemy.</summary>
  public bool IsOpenAfter(Vector2I city, Vector2I beaten) => FindComers(city, beaten).Count > 0;

  /// <summary>How many tiles away a unit can be at most after a move, on the best of roads.</summary>
  public static int StridesOf(Game game, Vector2I position) => 2 * (int)TroopMovement.PointsOf(game.Troops[game.Troops[position].Type],
    game.GetTroopStatus(position), game.GetTroopNote(position).Tail);

  private List<Vector2I> FindComers(Vector2I city, Vector2I? beaten) {
    var inside = _board[city].Raw;
    var enemy = beaten is { } target ? _board[target].Raw : 0;
    Place(city, 0);
    if (beaten is { } ground) Place(ground, inside);
    try {
      return [.. _enemies.Where(from => from != city && from != beaten && CanReach(from, city))];
    }
    finally {
      if (beaten is { } back) Place(back, enemy);
      Place(city, inside);
    }
  }

  private void Place(Vector2I position, uint troop) => _board.SetRaw(_board.GridPositionToIndex(position), troop);

  private bool CanReach(Vector2I from, Vector2I city) => MatchExtensions.Distance(from, city) <= StridesOf(_turn.Game, from) &&
    _turn.Game.ImagineReach(_movement, from, _overlays, _statuses, _turn.Visible.Contains).Contains(city);

  /// <summary>Whether somebody may attack the bot, which isn't the same as the other way round.</summary>
  private bool IsHostile(int player) => !_turn.Game.AreFriends(_turn.Id, player) && !_turn.Game.IsAttackLocked(player, _turn.Id);
}
