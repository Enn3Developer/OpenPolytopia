namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>What is laid on the board while somebody thinks: what is selected, where it can go, whom it can hit, whose land it is, and what would come out of it.</summary>
internal sealed class Markers(BoardRenderer board, Node3D root, Node3D hoverRoot) : BoardPart(board) {
  private const float MARKER_OFFSET = 0.012f;
  private const float LAND_MARK_RISE = 0.006f;
  public static readonly Color GOLD = Color.FromHtml("#F2BF4A");
  private static readonly Color _landColor = Color.FromHtml("#FFF0B8");
  private static readonly Color _hoverColor = Color.FromHtml("#FFF6E0");
  private static readonly Color _moveColor = Color.FromHtml("#F7EBCB");
  private static readonly Color _embarkColor = Color.FromHtml("#5CD3C2");
  private static readonly Color _disembarkColor = Color.FromHtml("#A5D95C");
  private static readonly Color _attackColor = Color.FromHtml("#E5433D");

  /// <summary>Where somebody else could go.</summary>
  private static readonly Color _threatColor = Color.FromHtml("#E98A78");

  private static readonly Color _magicColor = Color.FromHtml("#B55CE0");
  private static readonly Color _waterColor = Color.FromHtml("#4DB4D6");

  /// <summary>Markers on tiles that are not down yet.</summary>
  private readonly List<(uint Index, Node3D Marker)> _waiting = [];

  /// <summary>The frame around the tile below the pointer.</summary>
  private readonly Node3D _hoverFrame = FrameOf(board, hoverRoot);
  private Vector2I? _hoveredTile;
  private Vector2I? _selectedTile;

  private static Node3D FrameOf(BoardRenderer board, Node3D root) {
    var frame = board.Models["markers/hover"].Place(_hoverColor, material: board.Materials.Marker("still"), castShadow: false);
    frame.Visible = false;
    root.AddChild(frame);
    return frame;
  }

  /// <summary>Takes all of it away.</summary>
  public void Clear() {
    _selectedTile = null;
    _waiting.Clear();
    root.RemoveChildren();
  }

  /// <summary>Tiles may have other heights now: what is below the pointer is marked again.</summary>
  public void HoverAgain() => Hover(_hoveredTile);

  public void Show(
    ClientGameState state,
    Vector2I? selectedTile,
    HashSet<Vector2I> reachableTiles,
    List<AttackTargetInfo> attackTargets,
    uint selectedCity = 0,
    Threat? threat = null) {
    Clear();
    _selectedTile = selectedTile;
    // With the ground selected the piece on it stays down.
    var picked = selectedCity == 0 ? selectedTile : null;
    Pieces.Lift(picked);
    Pieces.ShowFamily(state, picked, selectedCity != 0 ? selectedTile : null, [.. attackTargets.Select(target => target.Position), .. threat?.Targets ?? []]);
    if (selectedCity != 0) OutlineTerritory(state, selectedCity);

    var selected = selectedTile is { } at && state.IsInside(at) ? state.Troops[at] : default;
    if (selectedTile is { } sel && state.IsInside(sel)) Lay("markers/select", "select", GOLD, Sight.SurfaceOf(state, sel), sel);
    foreach (var pos in reachableTiles.Where(state.IsInside)) MarkWay(state, selected, pos);
    foreach (var target in attackTargets.Where(target => state.IsInside(target.Position))) MarkTarget(state, selected, target.Position, target.Drenches);
    if (threat == null) return;
    foreach (var pos in threat.Reach) Lay("markers/move", "move", _threatColor, Sight.StandingPlace(state, pos, Swims(selected)), pos);
    foreach (var pos in threat.Targets) MarkBlow(state, selected, pos);
  }

  private static bool Swims(TroopData unit) => unit.IsValid() && unit.Type.Floats();
  private static bool Can(ClientGameState state, TroopData unit, Skill skill) => unit.IsValid() && state.Troops[unit.Type].Skills.HasSkill(skill);

  /// <summary>Where a unit can go: aboard, ashore, or just there.</summary>
  private void MarkWay(ClientGameState state, TroopData unit, Vector2I pos) {
    if (unit.IsValid() && state.EmbarksAt((int)unit.Player, unit.Type, pos)) {
      Lay("markers/embark", "move", _embarkColor, Sight.StandingPlace(state, pos, naval: true), pos);
      return;
    }
    var landsThere = Swims(unit) && TroopMovement.IsLanding(state.Grid[pos], state.GetOverlay(pos));
    Lay("markers/move", "move", landsThere ? _disembarkColor : _moveColor, Sight.StandingPlace(state, pos, Swims(unit)), pos);
  }

  /// <summary>What a unit can do to a tile. Agents slip into enemy cities instead of attacking them.</summary>
  private void MarkTarget(ClientGameState state, TroopData unit, Vector2I pos, bool drenches) {
    if (drenches) Lay("markers/drench", "still", _waterColor, Sight.StandingPlace(state, pos), pos);
    else if (Can(state, unit, Skill.Infiltrate)) Lay("markers/infiltrate", "dagger", _magicColor, Sight.TileTop(state, pos), pos);
    else MarkBlow(state, unit, pos);
  }

  private void MarkBlow(ClientGameState state, TroopData unit, Vector2I pos) {
    var (model, color) = Can(state, unit, Skill.Convert) ? ("markers/convert", _magicColor) : ("markers/attack", _attackColor);
    Lay(model, "target", color, Sight.StandingPlace(state, pos), pos);
  }

  /// <summary>Shows which pieces have something to do. Whoever isn't among them any more has done it, or doesn't have to.</summary>
  public void ShowOrders(ClientGameState state, IReadOnlyCollection<(Vector2I From, Vector2I To)> orders) {
    Pieces.KeepSent(orders);
    foreach (var (from, to) in orders) {
      if (state.Troops[to].IsValid()) Lay("markers/attack", "target", _attackColor, Sight.StandingPlace(state, to), to);
      else Lay("markers/select", "select", GOLD, Sight.SurfaceOf(state, to), to);
      Pieces.SendOut(from, to);
    }
  }

  public void Hover(Vector2I? tile) {
    if (tile is { } next && next != _hoveredTile && State is { } state) Bells.Strum(state, next);
    _hoveredTile = tile;
    _hoverFrame.Visible = tile is { } pos && State != null && State.IsInside(pos);
    if (_hoverFrame.Visible) _hoverFrame.Position = Sight.SurfaceOf(State!, tile!.Value) + new Vector3(0f, MARKER_OFFSET, 0f);
  }

  public void ShowWaiting() => _waiting.RemoveAll(waiting => {
    if (Discovery.IsInTheAir(waiting.Index)) return false;
    if (IsInstanceValid(waiting.Marker)) waiting.Marker.Visible = true;
    return true;
  });

  public void Preview(ClientGameState state, AttackTargetInfo? preview) {
    ArgumentNullException.ThrowIfNull(state);
    Badges.ClearForecast();
    if (preview is not { Drenches: false } info || !state.IsInside(info.Position)) return;

    var from = _selectedTile is { } sel && state.IsInside(sel) ? sel : (Vector2I?)null;
    var attacker = from is { } a ? state.Troops[a] : default;
    if (Can(state, attacker, Skill.Infiltrate)) {
      Forecast(state, info.Position, "Infiltrate", UiTheme.Magic);
      return;
    }
    if (info is { Converts: true, ExpectedDamage: 0 }) {
      Forecast(state, info.Position, "Convert", info.Imagined ? UiTheme.Sea : UiTheme.Magic);
      return;
    }

    // Red is for what a click would do, blue for what is only a thought.
    var loss = Loss(state.Troops[info.Position].Hp, info.ExpectedDamage, info.KillsTarget);
    Forecast(state, info.Position, info.Converts ? $"{loss}, converted" : loss, info.Imagined ? UiTheme.Sea : info.Converts ? UiTheme.Magic : UiTheme.Danger);
    if (from is { } mine && (info.RetaliationDamage > 0 || info.Imagined)) Forecast(state, mine, Loss(attacker.Hp, info.RetaliationDamage, info.KillsAttacker), UiTheme.Walnut);
  }

  private static string Loss(uint health, uint damage, bool dies) => damage == 0 && !dies ? $"{health}" : $"{health} → {(dies || damage >= health ? 0 : health - damage)}";

  private void Forecast(ClientGameState state, Vector2I pos, string text, Color color) =>
    Badges.Forecast(pos, Sight.StandingPlace(state, pos) + new Vector3(0f, Pieces.TopOf(state, pos) + 0.12f, 0f), text, color);

  public void Lay(string model, string motion, Color color, Vector3 place, Vector2I tile) {
    var marker = Models[model].Place(color, material: Materials.Marker(motion), castShadow: false);
    marker.Position = place + new Vector3(0f, MARKER_OFFSET, 0f);
    root.AddChild(marker);
    if (State is not { } state || !Discovery.IsInTheAir(state.Grid.GridPositionToIndex(tile))) return;
    marker.Visible = false;
    _waiting.Add((state.Grid.GridPositionToIndex(tile), marker));
  }

  private void LayLandMark(string model, string look, Vector3 place, float yaw = 0f, Color? color = null) {
    var mark = Models[model].Place(color ?? GOLD, material: Materials.Marker(look), castShadow: false);
    mark.Position = place;
    mark.RotationDegrees = new Vector3(0f, yaw, 0f);
    root.AddChild(mark);
  }

  /// <summary>
  /// Colors the land of one city and runs a golden rail around it, so that it can be told from the cities next to it
  /// even when they have the same owner.
  /// </summary>
  private void OutlineTerritory(ClientGameState state, uint cityId) {
    bool Belongs(Vector2I pos) => state.IsInside(pos) && Sight.IsShown(state, pos) && state.Grid[pos].City == (int)cityId && state.Grid[pos].Owner > 0;
    foreach (var pos in state.TerritoryOf(cityId)) {
      if (!Sight.IsShown(state, pos)) continue;
      // On ice, which is all over the tile, but below leaves: their green is what one looks for.
      var ground = Sight.CoverAt(state, pos) == TileOverlay.Algae ? Sight.TileTop(state, pos) : Sight.SurfaceOf(state, pos);
      LayLandMark("markers/land", "land", ground + new Vector3(0f, LAND_MARK_RISE, 0f), color: _landColor);
      LayRails(state, pos, Belongs);
    }
  }

  /// <summary>
  /// Golden rails on the sides of a tile where something ends, with posts at the corners. Whatever stands in front covers them: they
  /// don't shine through it, or they would go across the faces of the pieces.
  /// </summary>
  public void LayRails(ClientGameState state, Vector2I pos, Func<Vector2I, bool> belongs) {
    var top = Sight.SurfaceOf(state, pos);
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (CARDINALS[i], CARDINALS[(i + 1) % 4]);
      var (edge, next) = (!belongs(pos + dir), !belongs(pos + side));
      if (edge) LayLandMark("markers/land_edge", "solid", top, i * 90f);
      if ((edge && next) || (!edge && !next && !belongs(pos + dir + side)))
        LayLandMark("markers/land_post", "solid", top + new Vector3((dir.X + side.X) * RAIL, 0f, (dir.Y + side.Y) * RAIL));
    }
  }
}
