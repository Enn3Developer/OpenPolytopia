namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>The pieces on the board: which ones there are, and how they look. A piece is only replaced when something about it can be seen.</summary>
internal sealed class Pieces(BoardRenderer board) : BoardPart(board) {
  private const float PICKED_UP = 0.075f;

  /// <summary>Clearly higher than a piece that is only selected.</summary>
  private const float SENT = 0.22f;

  private const float PICKED_LINE = 4f, FAMILY_LINE = 3.2f;
  private static readonly StringName _mark = "mark";
  private static readonly StringName _width = "width";
  private static readonly Color _targetLine = Color.FromHtml("#FF5A4A");

  private readonly Dictionary<Vector2I, Piece> _all = [];
  private readonly Dictionary<Vector2I, PieceLook> _fallen = [];
  private readonly Dictionary<Vector2I, Journey> _onTheWay = [];
  private readonly Dictionary<Vector2I, float> _heights = [];
  /// <summary>Where the ones are about to go that have been told to.</summary>
  private readonly Dictionary<Vector2I, Vector2I> _sent = [];
  private readonly List<Vector2I> _gone = [];
  private Vector2I? _pickedUp;

  /// <summary>Whose line isn't the usual one.</summary>
  private readonly HashSet<Vector2I> _traced = [];

  public IReadOnlyDictionary<Vector2I, Piece> All => _all;
  /// <summary>Pieces taken away by the last refresh, so that a fight can still show them falling.</summary>
  public IReadOnlyDictionary<Vector2I, PieceLook> Fallen => _fallen;
  /// <summary>Those of them that hadn't got there yet.</summary>
  public IReadOnlyDictionary<Vector2I, Journey> OnTheWay => _onTheWay;
  /// <summary>How high the pieces were that the last refresh has taken away: the ones that walk set out from there.</summary>
  public IReadOnlyDictionary<Vector2I, float> Heights => _heights;
  /// <summary>The pieces that have a line around them.</summary>
  internal IReadOnlyCollection<Vector2I> Traced => _traced;

  /// <summary>Clears the table.</summary>
  public void Clear() {
    foreach (var pile in (System.Collections.IDictionary[])[_all, _fallen, _onTheWay, _heights, _sent]) pile.Clear();
    _traced.Clear();
    _pickedUp = null;
  }

  public void Sync(ClientGameState state, bool animateArrivals) {
    _fallen.Clear();
    _onTheWay.Clear();
    _heights.Clear();
    _gone.Clear();
    foreach (var (pos, piece) in All) {
      var troop = state.IsInside(pos) ? state.Troops[pos] : default;
      if (!troop.IsValid() || !Sight.IsShown(state, pos) || troop.Player != piece.Look.Player || troop.Type != piece.Look.Type) _gone.Add(pos);
    }
    foreach (var pos in _gone) {
      var gone = All[pos];
      // Whoever knew where to go was already looking there.
      _fallen[pos] = _sent.ContainsKey(pos) && IsInstanceValid(gone.Root) ? gone.Look with { Yaw = gone.Pivot.Rotation.Y } : gone.Look;
      if (IsInstanceValid(gone.Root)) _heights[pos] = gone.Figure.Position.Y;
      if (gone.Journey is { } journey) _onTheWay[pos] = journey;
      Remove(pos);
    }
    foreach (var (index, _) in state.Troops.Troops()) Put(state, index, animateArrivals, wasThere: false);
    Centipedes.Link(state);
  }

  /// <summary>Puts the piece of a tile there, unless it is already and looks as it should.</summary>
  /// <param name="state">The match it belongs to.</param>
  /// <param name="index">The tile.</param>
  /// <param name="animate">Whether it can be seen arriving.</param>
  /// <param name="wasThere">Whether it was on the tile all along, and nobody knew: then it can't have come from the next one.</param>
  public void Put(ClientGameState state, uint index, bool animate, bool wasThere) {
    var (pos, troop) = (state.Grid.IndexToGridPosition(index), state.Troops[index]);
    if (!troop.IsValid() || !Sight.IsShown(state, pos) || Discovery.IsInTheAir(index)) return;
    var look = Look(state, pos, troop);
    var before = All.TryGetValue(pos, out var current) && IsInstanceValid(current.Root) ? current : null;
    if (before?.Look == look) return;
    var (yaw, height) = (before?.Pivot.Rotation.Y ?? look.Yaw, before?.Figure.Position.Y ?? 0f);
    Remove(pos);
    var piece = _all[pos] = Figurines.Make(state, pos, troop, look, animate && before?.Look.Player == look.Player ? before.Dial?.Health ?? 1f : null);
    Board.TroopsRoot.AddChild(piece.Root);
    // Only a wound has to wait for somebody to make it.
    if (piece.Dial is { } dial) Dials.Settle(piece, now: dial.Goal > dial.Health);
    Tides.Carry(index, pos);
    if (!animate) return;
    if (before != null) {
      if (height > 0.01f && !Tides.Holds(index)) {
        Moves.Hold(piece, height);
        Moves.Raise(piece, HeightOf(pos));
      }
      // Whoever hasn't got there yet goes on from where they are, however they look now.
      if (before.Journey is { } journey && (before.Look.Player, before.Look.Type, before.Look.Place) == (look.Player, look.Type, look.Place)) Moves.Go(piece, journey);
      else Moves.Turn(piece, yaw);
      if (before.Look.Player == look.Player && before.Look.Status.HasFlag(TroopStatusFlags.Bubbled) && !look.Status.HasFlag(TroopStatusFlags.Bubbled)) Effects.Splash(look.Place + new Vector3(0f, 0.30f, 0f), 9, 0.9f);
    }
    else if (look.Type != TroopType.Segment && (wasThere || !CameFromElsewhere(look))) Moves.DropIn(piece);
  }

  private bool CameFromElsewhere(PieceLook look) {
    foreach (var gone in _fallen.Values) {
      if (gone.Player == look.Player && gone.Type == look.Type) return true;
    }
    return false;
  }

  private PieceLook Look(ClientGameState state, Vector2I pos, TroopData troop) {
    var player = state.GetPlayer(troop.Player);
    // Everybody sees which units of the player on the move are done; a segment has nothing left when its head has.
    var playing = !state.Over && troop.Player == state.CurrentPlayerId;
    var spent = playing && !state.HasMovesLeft(state.HeadOf(pos));
    return new PieceLook(
      troop.Raw, troop.Type, troop.Player, state.EditionOf(troop.Player), player?.TeamId ?? 0, spent, playing && !spent && state.IsMyTurn, state.GetTroopStatus(pos),
      Sight.StandingPlace(state, pos), Sight.StandingYaw(state, pos, troop.Type), ModelLibrary.IsNavalUnit(troop.Type) && (IsSea(state.Grid[pos].Kind) || Sight.IsWet(state, pos)),
      Sight.IsWet(state, pos) && !ModelLibrary.IsNavalUnit(troop.Type) && !ModelLibrary.IsFlyingUnit(troop.Type),
      state.GetTroopNote(pos) is { Dragged: true, Tail: 0 }, state.Over ? 1f : Combat.CoverAt(state, pos), state.KitOf(troop.Player).Stand);
  }

  private void Remove(Vector2I pos) {
    Badges.RemovePiece(pos);
    if (_all.Remove(pos, out var piece) && IsInstanceValid(piece.Root)) {
      piece.Root.GetParent()?.RemoveChild(piece.Root);
      piece.Root.QueueFree();
    }
  }

  public float TopOf(ClientGameState state, Vector2I pos) {
    if (All.TryGetValue(pos, out var piece)) return Models.UnitHeight(piece.Look.Type, piece.Look.Edition) * PIECE_SIZE;
    var troop = state.IsInside(pos) ? state.Troops[pos] : default;
    return troop.IsValid() ? Models.UnitHeight(troop.Type, TribeType.Imperius) * PIECE_SIZE : 0.55f;
  }

  /// <summary>Whoever stands on a tile and isn't on the way to another one.</summary>
  public Piece? Standing(Vector2I pos) => All.TryGetValue(pos, out var piece) && !piece.IsTraveling && IsInstanceValid(piece.Root) ? piece : null;

  /// <summary>The selected piece of the player is held a little above the board, as if between two fingers.</summary>
  public void Lift(Vector2I? tile) {
    var before = _pickedUp;
    _pickedUp = tile;
    if (before is { } last && last != tile && All.TryGetValue(last, out var old)) Moves.Raise(old, HeightOf(last));
    if (tile is { } pos && All.TryGetValue(pos, out var piece) && piece.Look.Player == State?.MyPlayerId) Moves.Raise(piece, HeightOf(pos));
  }

  private float HeightOf(Vector2I tile) => _sent.ContainsKey(tile) ? SENT : tile == _pickedUp ? PICKED_UP : 0f;

  /// <summary>A piece has something to do: it's up in the hand, and looks where it's about to go.</summary>
  public void SendOut(Vector2I from, Vector2I to) {
    if (!_sent.TryAdd(from, to) || !_all.TryGetValue(from, out var piece) || !IsInstanceValid(piece.Root)) return;
    Moves.Raise(piece, SENT);
    if (!piece.IsTraveling) Moves.Turn(piece, piece.Pivot.Rotation.Y, YawTowards(Compass.Towards(from, to)));
  }

  /// <summary>Whoever isn't among them any more has done it, or doesn't have to.</summary>
  public void KeepSent(IReadOnlyCollection<(Vector2I From, Vector2I To)> orders) {
    foreach (var done in _sent.Keys.Where(from => orders.All(order => order.From != from)).ToList()) {
      _sent.Remove(done);
      if (!_all.TryGetValue(done, out var piece) || !IsInstanceValid(piece.Root)) continue;
      Moves.Raise(piece, HeightOf(done));
      if (!piece.IsTraveling) Moves.Turn(piece, piece.Pivot.Rotation.Y);
    }
  }

  /// <summary>
  /// Draws a line around the pieces that matter now: in gold for the selected one and for all the units of the selected city, in red
  /// for whoever can be hit. The city that the selected unit comes from gets a golden edge, and its sign lights up.
  /// </summary>
  public void ShowFamily(ClientGameState state, Vector2I? picked, Vector2I? ground, List<Vector2I> targets) {
    Dictionary<Vector2I, (Color Color, float Width)> lines = [];
    foreach (var target in targets) lines[target] = (_targetLine, FAMILY_LINE);
    var home = picked is { } unit ? state.HomeOf(unit) : null;
    if (home is { } city && city != picked) Markers.LayRails(state, city, pos => pos == city);
    if (ground is { } place) {
      foreach (var member in state.UnitsFrom(place)) lines[member] = (Markers.GOLD, FAMILY_LINE);
    }
    if (picked is { } one) lines[one] = (Markers.GOLD, PICKED_LINE);
    // Gold is for whatever has been selected, and for where it comes from.
    Badges.Light(home ?? (ground is { } town && state.GetCityAt(town) != null ? town : null));

    foreach (var tile in _traced) {
      if (!lines.ContainsKey(tile) && All.TryGetValue(tile, out var piece)) Trace(piece, null);
    }
    _traced.Clear();
    foreach (var (tile, line) in lines) {
      if (!All.TryGetValue(tile, out var piece)) continue;
      Trace(piece, line);
      _traced.Add(tile);
    }
  }

  /// <summary>Draws the line around a piece, or takes it away.</summary>
  private void Trace(Piece piece, (Color Color, float Width)? line) {
    if (!IsInstanceValid(piece.Figure)) return;
    foreach (var mesh in piece.Figure.Meshes()) {
      mesh.MaterialOverlay = line == null ? null : Materials.Mark;
      mesh.SetInstanceShaderParameter(_mark, line?.Color ?? default(Variant));
      mesh.SetInstanceShaderParameter(_width, line?.Width ?? default(Variant));
    }
  }
}
