namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The figurines of the players and the labels of their cities.</summary>
public partial class BoardRenderer {
  private const float PIECE_SIZE = 0.88f;
  private const float BADGE_GAP = 0.10f;
  private const float PICKED_UP = 0.075f;
  private const float TURN_TIME = 0.20f;
  private const float SEGMENT_END = 0.19f;
  private const int LABEL_FONT_SIZE = 32;
  private const int LABEL_OUTLINE_SIZE = 10;
  private const int MAX_LABEL_POOL_SIZE = 256;

  private const float PICKED_LINE = 4f, FAMILY_LINE = 3.2f;
  /// <summary>How deep pieces stand in the water of flooded land: whose they are is written on the edge of their base.</summary>
  private const float DIP = 0.012f;

  private static readonly StringName _mark = "mark";
  private static readonly StringName _width = "width";
  private static readonly StringName _poison = "poison";
  private static readonly Color _readyColor = Color.FromHtml("#FFE9A8");
  private static readonly Color _targetLine = Color.FromHtml("#FF5A4A");
  private static readonly Color _labelOutline = Color.FromHtml("#2B2024");

  /// <summary>Everything that decides how a piece looks; the piece is replaced only when this changes.</summary>
  private readonly record struct PieceLook(
    ulong Raw, TroopType Type, uint Player, Edition Edition, byte TeamId, bool Spent, bool Ready, TroopStatusFlags Status, Vector3 Place, float Yaw, bool Afloat, bool Wades, bool IsTail, float Cover, StandWood Stand);

  /// <summary>
  /// A piece on the board: <c>Root</c> goes from tile to tile, <c>Pivot</c> turns, <c>Figure</c> hops and tilts on the spot.
  /// </summary>
  private sealed record Piece(Node3D Root, Node3D Pivot, Node3D Figure, PieceLook Look) {
    /// <summary>The way that it's still on.</summary>
    public Journey? Journey { get; set; }
    /// <summary>Whether it's between two tiles.</summary>
    public bool IsTraveling => Journey != null;
    /// <summary>The ring in the water around it. It doesn't come along when the piece jumps.</summary>
    public Node3D? Foam { get; init; }
    /// <summary>How much of it is left, unless it has never been hurt.</summary>
    public HealthDial? Dial { get; init; }
    /// <summary>What protects it where it stands. It isn't there before the piece is.</summary>
    public Node3D? Cover { get; init; }
  }

  private readonly Dictionary<Vector2I, Piece> _pieces = [];
  /// <summary>Pieces taken away by the last refresh, so that a fight can still show them falling.</summary>
  private readonly Dictionary<Vector2I, PieceLook> _fallen = [];
  /// <summary>Those of them that hadn't got there yet.</summary>
  private readonly Dictionary<Vector2I, Journey> _onTheWay = [];
  private readonly List<Vector2I> _goneScratch = [];
  private readonly Dictionary<uint, Label3D> _cityLabels = [];
  private readonly Stack<Label3D> _labelPool = [];
  private Vector2I? _pickedUp;
  /// <summary>Whose line isn't the usual one.</summary>
  private readonly HashSet<Vector2I> _traced = [];

  /// <summary>Color of the four teams, shared with the badges.</summary>
  internal static Color TeamColor(byte teamId) => teamId switch {
    1 => Color.FromHtml("#3FA7D6"),
    2 => Color.FromHtml("#E9A23B"),
    3 => Color.FromHtml("#4DB37E"),
    4 => Color.FromHtml("#DE6480"),
    _ => Colors.White,
  };

  private void SyncPieces(ClientGameState state, bool animateArrivals) {
    _fallen.Clear();
    _onTheWay.Clear();
    _heights.Clear();
    _goneScratch.Clear();
    foreach (var (pos, piece) in _pieces) {
      var troop = state.IsInside(pos) ? state.Troops[pos] : default;
      if (!troop.IsValid() || !IsShown(state, pos) || troop.Player != piece.Look.Player || troop.Type != piece.Look.Type) _goneScratch.Add(pos);
    }
    foreach (var pos in _goneScratch) {
      var gone = _pieces[pos];
      // Whoever knew where to go was already looking there.
      _fallen[pos] = _sent.ContainsKey(pos) && IsInstanceValid(gone.Root) ? gone.Look with { Yaw = gone.Pivot.Rotation.Y } : gone.Look;
      if (IsInstanceValid(gone.Root)) _heights[pos] = gone.Figure.Position.Y;
      if (gone.Journey is { } journey) _onTheWay[pos] = journey;
      RemovePiece(pos);
    }
    foreach (var (index, _) in state.Troops.Troops()) PutPiece(state, index, animateArrivals, wasThere: false);
    LinkCentipedes(state);
  }

  /// <summary>Puts the piece of a tile there, unless it is already and looks as it should.</summary>
  /// <param name="state">The match it belongs to.</param>
  /// <param name="index">The tile.</param>
  /// <param name="animate">Whether it can be seen arriving.</param>
  /// <param name="wasThere">Whether it was on the tile all along, and nobody knew: then it can't have come from the next one.</param>
  private void PutPiece(ClientGameState state, uint index, bool animate, bool wasThere) {
    var (pos, troop) = (state.Grid.IndexToGridPosition(index), state.Troops[index]);
    if (!troop.IsValid() || !IsShown(state, pos) || IsInTheAir(index)) return;
    var look = Look(state, pos, troop);
    var before = _pieces.TryGetValue(pos, out var current) && IsInstanceValid(current.Root) ? current : null;
    if (before?.Look == look) return;
    var (yaw, height) = (before?.Pivot.Rotation.Y ?? look.Yaw, before?.Figure.Position.Y ?? 0f);
    RemovePiece(pos);
    PlacePiece(state, pos, troop, look, animate && before?.Look.Player == look.Player ? before.Dial?.Health ?? 1f : null);
    if (_diving.TryGetValue(index, out var dive)) Carry(pos, dive);
    if (!animate) return;
    if (before != null) {
      if (height > 0.01f && !_diving.ContainsKey(index)) {
        Hold(_pieces[pos], height);
        Raise(_pieces[pos], HeightOf(pos));
      }
      // Whoever hasn't got there yet goes on from where they are, however they look now.
      if (before.Journey is { } journey && (before.Look.Player, before.Look.Type, before.Look.Place) == (look.Player, look.Type, look.Place)) Go(_pieces[pos], journey);
      else Turn(_pieces[pos], yaw);
      if (before.Look.Player == look.Player && before.Look.Status.HasFlag(TroopStatusFlags.Bubbled) && !look.Status.HasFlag(TroopStatusFlags.Bubbled)) Splash(look.Place + new Vector3(0f, 0.30f, 0f), 9, 0.9f);
    }
    else if (look.Type != TroopType.Segment && (wasThere || !CameFromElsewhere(look))) DropIn(_pieces[pos]);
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
      StandingPlace(state, pos), StandingYaw(state, pos, troop.Type), ModelLibrary.IsNavalUnit(troop.Type) && (IsSea(state.Grid[pos].Kind) || IsWet(state, pos)),
      IsWet(state, pos) && !ModelLibrary.IsNavalUnit(troop.Type) && !ModelLibrary.IsFlyingUnit(troop.Type),
      state.GetTroopNote(pos) is { Dragged: true, Tail: 0 }, state.Over ? 1f : Combat.CoverAt(state, pos), state.KitOf(troop.Player).Stand);
  }

  /// <summary>Puts together the figurine and whatever surrounds it: rings, ice, bubbles, wake, what is left of it.</summary>
  private void PlacePiece(ClientGameState state, Vector2I pos, TroopData troop, PieceLook look, float? healthBefore = null) {
    var color = ColorOf(look.Player);
    var root = new Node3D { Name = $"U_{pos.X}_{pos.Y}", Position = look.Place };
    var (pivot, figure) = Figurine(look);
    root.AddChild(pivot);
    var foam = look.Wades ? Ring(look) : null;
    if (foam != null) pivot.AddChild(foam);

    var ring = Mathf.Max(1f, _models.RingSize(look.Type, look.Edition));
    // These two don't shine through the piece as the other markers do: its face is right in front of them.
    if (look.Ready) Surround(root, "markers/ready", _readyColor, "ready", ring);
    if (look.TeamId is >= 1 and <= 4) Surround(root, "markers/team", TeamColor(look.TeamId), "solid", ring);
    var cover = Shelter(look, ring);
    if (cover != null) root.AddChild(cover);
    if (ModelLibrary.IsStealthyUnit(look.Type)) Surround(root, "fx/stealth", color, "target");
    if (look.Status.HasFlag(TroopStatusFlags.Frozen)) root.AddChild(_models["fx/frozen"].Place(color));
    if (look.Status.HasFlag(TroopStatusFlags.Poisoned)) Surround(root, "fx/poisoned", color, "bubbles");
    if (look.Status.HasFlag(TroopStatusFlags.Boosted)) Surround(root, "fx/boosted", color, "dagger");
    if (look.Status.HasFlag(TroopStatusFlags.Bubbled)) root.AddChild(_models["fx/bubble"].Place(color, material: LoadMaterial(BUBBLE_MATERIAL), castShadow: false));

    var dial = state.Over ? null : Dial(look.Type, HealthAt(state, pos, troop), state.MaxHpAt(pos), healthBefore, look.Edition);
    if (dial != null) root.AddChild(dial.Node);

    _troopsRoot.AddChild(root);
    var piece = _pieces[pos] = new Piece(root, pivot, figure, look) { Foam = foam, Dial = dial, Cover = cover };
    _badges?.SetPiece(pos, new BoardBadges.Figure(look.Place, _models.UnitHeight(look.Type, look.Edition) * PIECE_SIZE, ring, dial != null));
    // Only a wound has to wait for somebody to make it.
    if (dial != null) Settle(piece, now: dial.Goal > dial.Health);
  }

  /// <summary>What makes a piece hard to hit where it stands: two shields on its sides, or a wall behind its back.</summary>
  private Node3D? Shelter(PieceLook look, float ring) {
    if (look.Cover <= 1f) return null;
    var cover = _models[look.Cover >= 4f ? "markers/cover_wall" : "markers/cover"].Place(ColorOf(look.Player));
    cover.Scale = new Vector3(ring, 1f, ring);
    if (look.Wades) cover.Position = new Vector3(0f, -DIP, 0f);
    return cover;
  }

  private (Node3D Pivot, Node3D Figure) Figurine(PieceLook look) {
    var material = LoadMaterial(ModelLibrary.IsStealthyUnit(look.Type) ? STEALTH_MATERIAL : FIGURINE_MATERIAL);
    var figure = _models.PlaceUnit(look.Type, look.Edition, ColorOf(look.Player), look.Spent, material, Crests.StandOf(new Kit { Stand = look.Stand }));
    if (look.IsTail) {
      var tail = _models[ModelLibrary.BodyFile("units/tail", look.Edition)].Place(ColorOf(look.Player), look.Spent, material);
      tail.Position = new Vector3(0f, 0f, -SEGMENT_END);
      figure.AddChild(tail);
    }
    if (look.Afloat) figure.AddChild(_models["fx/wake"].Place(Colors.White, castShadow: false));
    if (look.Status.HasFlag(TroopStatusFlags.Poisoned)) Sicken(figure);
    figure.Scale = new Vector3(PIECE_SIZE, PIECE_SIZE, PIECE_SIZE);
    var pivot = new Node3D { Rotation = new Vector3(0f, look.Yaw, 0f) };
    if (look.Wades) pivot.Position = new Vector3(0f, -DIP, 0f);
    pivot.AddChild(figure);
    return (pivot, figure);
  }

  /// <summary>The foam around the base of a piece that stands in the water.</summary>
  private Node3D? Ring(PieceLook look) {
    if (_models[ModelLibrary.UnitFile(look.Type, look.Edition)].Foam is not { } foam) return null;
    var ring = foam.Place(Colors.White, castShadow: false);
    ring.Scale = new Vector3(PIECE_SIZE, PIECE_SIZE, PIECE_SIZE);
    ring.Position = new Vector3(0f, DIP - (WADE * PIECE_SIZE), 0f);
    return ring;
  }

  /// <summary>Poison soaks a piece from the feet up.</summary>
  private static void Sicken(Node3D figure) {
    var meshes = new List<GeometryInstance3D>();
    CollectMeshes(figure, meshes);
    foreach (var mesh in meshes) mesh.SetInstanceShaderParameter(_poison, 1f);
  }

  private void Surround(Node3D root, string model, Color color, string motion, float size = 1f) {
    var ring = _models[model].Place(color, material: MarkerMaterial(motion), castShadow: false);
    ring.Position = new Vector3(0f, 0.006f, 0f);
    if (size != 1f) ring.Scale = new Vector3(size, 1f, size);
    root.AddChild(ring);
  }

  /// <summary>Turns a piece from where it looked to where it looks now, the shorter way round.</summary>
  private void Turn(Piece piece, float from) => Turn(piece, from, piece.Look.Yaw);

  private void Turn(Piece piece, float from, float to) {
    var pivot = piece.Pivot;
    if (Mathf.Abs(Mathf.AngleDifference(from, to)) < 0.01f) return;
    pivot.Rotation = new Vector3(0f, from, 0f);
    Animate(pivot).TweenMethod(Callable.From<float>(t => pivot.Rotation = new Vector3(0f, Mathf.LerpAngle(from, to, t), 0f)), 0f, 1f, TURN_TIME)
      .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
  }

  private void RemovePiece(Vector2I pos) {
    _badges?.RemovePiece(pos);
    if (_pieces.Remove(pos, out var piece) && IsInstanceValid(piece.Root)) {
      piece.Root.GetParent()?.RemoveChild(piece.Root);
      piece.Root.QueueFree();
    }
  }

  /// <summary>The selected piece of the player is held a little above the board, as if between two fingers.</summary>
  private void LiftPiece(Vector2I? tile) {
    var before = _pickedUp;
    _pickedUp = tile;
    if (before is { } last && last != tile && _pieces.TryGetValue(last, out var old)) Raise(old, HeightOf(last));
    if (tile is { } pos && _pieces.TryGetValue(pos, out var piece) && piece.Look.Player == _lastState?.MyPlayerId) Raise(piece, HeightOf(pos));
  }

  /// <summary>
  /// Draws a line around the pieces that matter now: in gold for the selected one and for all the units of the selected city, in red
  /// for whoever can be hit. The city that the selected unit comes from gets a golden edge, and its sign lights up.
  /// </summary>
  private void ShowFamily(ClientGameState state, Vector2I? picked, Vector2I? ground, List<Vector2I> targets) {
    Dictionary<Vector2I, (Color Color, float Width)> lines = [];
    foreach (var target in targets) lines[target] = (_targetLine, FAMILY_LINE);
    var home = picked is { } unit ? state.HomeOf(unit) : null;
    if (home is { } city && city != picked) LayRails(state, city, pos => pos == city);
    if (ground is { } place) {
      foreach (var member in state.UnitsFrom(place)) lines[member] = (_selectColor, FAMILY_LINE);
    }
    if (picked is { } one) lines[one] = (_selectColor, PICKED_LINE);
    // Gold is for whatever has been selected, and for where it comes from.
    _badges?.Light(home ?? (ground is { } town && state.GetCityAt(town) != null ? town : null));

    foreach (var tile in _traced) {
      if (!lines.ContainsKey(tile) && _pieces.TryGetValue(tile, out var piece)) Trace(piece, null);
    }
    _traced.Clear();
    foreach (var (tile, line) in lines) {
      if (!_pieces.TryGetValue(tile, out var piece)) continue;
      Trace(piece, line);
      _traced.Add(tile);
    }
  }

  /// <summary>Draws the line around a piece, or takes it away.</summary>
  private void Trace(Piece piece, (Color Color, float Width)? line) {
    if (!IsInstanceValid(piece.Figure)) return;
    var meshes = new List<GeometryInstance3D>();
    CollectMeshes(piece.Figure, meshes);
    foreach (var mesh in meshes) {
      mesh.MaterialOverlay = line == null ? null : LoadMaterial(MARK_MATERIAL);
      mesh.SetInstanceShaderParameter(_mark, line?.Color ?? default(Variant));
      mesh.SetInstanceShaderParameter(_width, line?.Width ?? default(Variant));
    }
  }

  private void Raise(Piece piece, float height, float time = 0.14f, Tween.TransitionType way = Tween.TransitionType.Back) {
    if (!IsInstanceValid(piece.Figure) || Mathf.IsEqualApprox(piece.Figure.Position.Y, height)) return;
    var tween = Animate(piece.Figure).SetParallel();
    tween.TweenProperty(piece.Figure, "position:y", height, time).SetTrans(way).SetEase(Tween.EaseType.Out);
    if (piece.Dial is { } dial) tween.TweenProperty(dial.Node, "position:y", height, time).SetTrans(way).SetEase(Tween.EaseType.Out);
  }

  private float PieceTop(ClientGameState state, Vector2I pos) {
    if (_pieces.TryGetValue(pos, out var piece)) return _models.UnitHeight(piece.Look.Type, piece.Look.Edition) * PIECE_SIZE;
    var troop = state.IsInside(pos) ? state.Troops[pos] : default;
    return troop.IsValid() ? _models.UnitHeight(troop.Type, TribeType.Imperius) * PIECE_SIZE : 0.55f;
  }

  // Where pieces stand ---------------------------------------------------------------------------------------------

  /// <summary>
  /// Place of a piece on its tile: in front of whatever is built there, on the ledge of mountains, on the deck
  /// of bridges and beside the pier of ports.
  /// </summary>
  private Vector3 StandingPlace(ClientGameState? state, Vector2I pos, bool? naval = null) {
    var origin = TileOrigin(pos);
    if (state == null || !state.IsInside(pos)) return origin + new Vector3(0f, LAND_TOP_Y, 0f);

    var tile = state.Grid[pos];
    var top = origin + new Vector3(0f, TopY(state, pos), 0f);
    // In front of the lighthouse there is always some room.
    if (Construction.IsLighthouse(tile)) return top + new Vector3(LANDING, OverlayRise(state.GetOverlay(pos)), LANDING);
    if (Construction.IsPort(tile)) return top + new Vector3(0.27f, 0f, 0.13f).Rotated(Vector3.Up, Mathf.DegToRad(PortYaw(state, pos)));
    switch (tile.Kind) {
      case TileKind.Village:
        return top + new Vector3(0.17f, PLAZA_Y, 0.17f);
      case TileKind.Mountain:
        return top + new Vector3(0.138f, LEDGE_Y * 0.95f, 0.138f);
      case TileKind.Forest:
        return top + (tile.Building != 0 || tile.Ruin ? new Vector3(0.23f, 0f, 0.23f) : new Vector3(0.10f, 0f, 0.10f));
      case TileKind.Field when tile.GetTileBuilding<FieldTileBuilding>() == FieldTileBuilding.Farm:
        return top + new Vector3(0.17f, FARM_Y, 0.17f);
      case TileKind.Field when tile.Building != 0 || tile.Ruin:
        return top + new Vector3(0.23f, 0f, 0.23f);
      case TileKind.Field:
        return top + (tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Normal ? Vector3.Zero : new Vector3(0.12f, 0f, 0.12f));
    }

    // Water and ocean.
    var ship = naval ?? (state.Troops[pos] is var troop && troop.IsValid() && ModelLibrary.IsNavalUnit(troop.Type));
    top.Y += OverlayRise(state.GetOverlay(pos));
    if (tile.Roads) return top + (ship ? new Vector3(0.24f, 0f, 0.24f) : new Vector3(0f, DECK_Y, 0f));
    if (tile.Building != 0 || tile.Ruin) return top + new Vector3(0.23f, 0f, 0.23f);
    return tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Normal ? top : top + new Vector3(0.12f, 0f, 0.12f);
  }

  /// <summary>
  /// Pieces look where their last step went, because that decides where they end up when somebody pushes them. Ships in a
  /// port lie along the pier.
  /// </summary>
  private static float StandingYaw(ClientGameState state, Vector2I pos, TroopType type) =>
    ModelLibrary.IsNavalUnit(type) && Construction.IsPort(state.Grid[pos]) ? Mathf.DegToRad(PortYaw(state, pos)) : YawTowards(state.FacingAt(pos));

  // City labels ---------------------------------------------------------------------------------------------------------

  private void AttachCityLabel(ClientGameState state, uint index) {
    var pos = state.Grid.IndexToGridPosition(index);
    var tile = state.Grid[index];
    if (tile.Kind != TileKind.Village || !IsShown(state, pos) || IsInTheAir(index)) return;

    var anchor = TileOrigin(pos) + new Vector3(0.50f, LAND_TOP_Y, 0.50f);
    var city = tile.City != 0 ? tile.GetCustomData<CityData>() : default;
    var name = "Village";
    var text = name;
    if (city.Level > 0) {
      name = state.CityNameAt(pos);
      var reward = (uint)city.Owner == state.MyPlayerId && city.PendingRewardLevel >= 2;
      text = $"{name} Lv.{city.Level} ✪{city.Stars} ({city.Population}/{city.MaxPopulation}){(city.Connected ? " ✦" : "")}{(reward ? " [Lv+!]" : "")}";
      var trades = city.Connected && ((uint)city.Owner == state.MyPlayerId || state.IsSpectator || state.AreTeammates((uint)city.Owner, state.MyPlayerId));
      _badges?.SetCityBadge(index, pos, anchor, new CityBadge(
        name, state.ColorOf((uint)city.Owner), city.Level, city.Capital, trades, reward, state.GetPlayer((uint)city.Owner)?.TeamId ?? 0));
    }

    // The visible sign is a badge on the canvas; the label keeps the same text in the scene tree.
    var label = AcquireLabel(text, Colors.White, 0.0030f);
    label.Position = anchor;
    label.Visible = false;
    _tilesRoot.AddChild(label);
    _cityLabels[index] = label;
  }

  private void ReleaseCityLabel(uint index) {
    if (_cityLabels.Remove(index, out var label)) ReleaseLabel(label);
    _badges?.RemoveCityBadge(index);
  }

  private void ReleaseAllCityLabels() {
    foreach (var label in _cityLabels.Values) ReleaseLabel(label);
    _cityLabels.Clear();
    _badges?.ClearCityBadges();
  }

  private Label3D AcquireLabel(string text, Color color, float pixelSize) {
    Label3D? label = null;
    while (label == null && _labelPool.Count > 0) {
      var candidate = _labelPool.Pop();
      if (IsInstanceValid(candidate)) label = candidate;
    }
    label ??= new Label3D {
      Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
      Font = ThemeDB.GetProjectTheme()?.DefaultFont ?? ThemeDB.FallbackFont,
      FontSize = LABEL_FONT_SIZE,
      OutlineSize = LABEL_OUTLINE_SIZE,
      NoDepthTest = true,
      RenderPriority = 20,
      OutlineRenderPriority = 19,
    };

    label.Text = text;
    label.PixelSize = pixelSize;
    label.Modulate = color;
    label.OutlineModulate = _labelOutline;
    label.Position = Vector3.Zero;
    label.Scale = Vector3.One;
    label.Visible = true;
    return label;
  }

  private void ReleaseLabel(Label3D label) {
    if (!IsInstanceValid(label)) return;
    label.GetParent()?.RemoveChild(label);
    label.Visible = false;
    if (_initialized && _labelPool.Count < MAX_LABEL_POOL_SIZE) _labelPool.Push(label);
    else label.QueueFree();
  }
}
