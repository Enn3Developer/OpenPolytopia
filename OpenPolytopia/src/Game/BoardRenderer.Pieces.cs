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
  private const float LONG_PIECE_YAW = 14f;
  private const float FRONT_YAW = 45f;
  private const int LABEL_FONT_SIZE = 32;
  private const int LABEL_OUTLINE_SIZE = 10;
  private const int MAX_LABEL_POOL_SIZE = 256;

  private const float PICKED_LINE = 4f;

  private static readonly StringName _ink = "ink";
  private static readonly StringName _line = "line";
  private static readonly Color _readyColor = Color.FromHtml("#FFE9A8");
  private static readonly Color _labelOutline = Color.FromHtml("#2B2024");

  /// <summary>Everything that decides how a piece looks; the piece is replaced only when this changes.</summary>
  private readonly record struct PieceLook(
    ulong Raw, TroopType Type, uint Player, TribeType Tribe, byte TeamId, bool Spent, bool Ready, TroopStatusFlags Status, Vector3 Place, float Yaw, bool Afloat);

  /// <summary>A piece on the board: <c>Root</c> moves from tile to tile, <c>Figure</c> hops and tilts on the spot.</summary>
  private sealed record Piece(Node3D Root, Node3D Figure, PieceLook Look);

  private readonly Dictionary<Vector2I, Piece> _pieces = [];
  /// <summary>Pieces taken away by the last refresh, so that a fight can still show them falling.</summary>
  private readonly Dictionary<Vector2I, PieceLook> _fallen = [];
  private readonly List<Vector2I> _goneScratch = [];
  private readonly Dictionary<uint, Label3D> _cityLabels = [];
  private readonly Stack<Label3D> _labelPool = [];
  private Vector2I? _pickedUp;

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
    _goneScratch.Clear();
    foreach (var (pos, piece) in _pieces) {
      var troop = state.IsInside(pos) ? state.Troops[pos] : default;
      if (!troop.IsValid() || !state.IsTileExplored(pos) || troop.Player != piece.Look.Player || troop.Type != piece.Look.Type) _goneScratch.Add(pos);
    }
    foreach (var pos in _goneScratch) {
      _fallen[pos] = _pieces[pos].Look;
      RemovePiece(pos);
    }

    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      if (!state.IsTileExplored(pos)) continue;
      var look = Look(state, pos, troop);
      if (_pieces.TryGetValue(pos, out var current) && current.Look == look && IsInstanceValid(current.Root)) continue;
      var arrives = animateArrivals && !_pieces.ContainsKey(pos) && !CameFromElsewhere(look);
      RemovePiece(pos);
      PlacePiece(state, pos, troop, look);
      if (arrives) DropIn(_pieces[pos].Figure);
    }
  }

  private bool CameFromElsewhere(PieceLook look) {
    foreach (var gone in _fallen.Values) {
      if (gone.Player == look.Player && gone.Type == look.Type) return true;
    }
    return false;
  }

  private static PieceLook Look(ClientGameState state, Vector2I pos, TroopData troop) {
    var player = state.GetPlayer(troop.Player);
    var tribe = player != null ? (TribeType)player.Tribe : TribeType.Imperius;
    var mine = troop.Player == state.MyPlayerId && state.IsMyTurn;
    var spent = mine && !state.CanUnitAct(pos);
    return new PieceLook(
      troop.Raw, troop.Type, troop.Player, tribe, player?.TeamId ?? 0, spent, mine && !spent, state.GetTroopStatus(pos),
      StandingPlace(state, pos), StandingYaw(state, pos, troop.Type), IsSea(state.Grid[pos].Kind) && ModelLibrary.IsNavalUnit(troop.Type));
  }

  /// <summary>Puts together the figurine and whatever surrounds it: rings, ice, bubbles, wake.</summary>
  private void PlacePiece(ClientGameState state, Vector2I pos, TroopData troop, PieceLook look) {
    var color = TechCatalog.PlayerColor(look.Player);
    var root = new Node3D { Name = $"U_{pos.X}_{pos.Y}", Position = look.Place };
    var figure = Figurine(look);
    root.AddChild(figure);

    if (look.Ready) Surround(root, "markers/ready", _readyColor, "move");
    if (look.TeamId is >= 1 and <= 4) Surround(root, "markers/team", TeamColor(look.TeamId), "still");
    if (ModelLibrary.IsStealthyUnit(look.Type)) Surround(root, "fx/stealth", color, "target");
    if (look.Status.HasFlag(TroopStatusFlags.Frozen)) root.AddChild(_models["fx/frozen"].Place(color));
    if (look.Status.HasFlag(TroopStatusFlags.Poisoned)) Surround(root, "fx/poisoned", color, "dagger");
    if (look.Status.HasFlag(TroopStatusFlags.Boosted)) Surround(root, "fx/boosted", color, "dagger");

    _troopsRoot.AddChild(root);
    _pieces[pos] = new Piece(root, figure, look);
    _badges?.SetOccupied(pos, true);

    var maxHp = state.MaxHpAt(pos);
    var health = maxHp > 0 ? Mathf.Clamp((float)troop.Hp / maxHp, 0f, 1f) : 1f;
    if (health < 1f) _badges?.SetHealth(pos, root, (_models.UnitHeight(look.Type, look.Tribe) * PIECE_SIZE) + BADGE_GAP, troop.Hp, health);
  }

  private Node3D Figurine(PieceLook look) {
    var hidden = ModelLibrary.IsStealthyUnit(look.Type);
    var figure = _models.PlaceUnit(look.Type, look.Tribe, TechCatalog.PlayerColor(look.Player), look.Spent, LoadMaterial(hidden ? STEALTH_MATERIAL : FIGURINE_MATERIAL));
    if (look.Afloat) figure.AddChild(_models["fx/wake"].Place(Colors.White, castShadow: false));
    figure.RotationDegrees = new Vector3(0f, look.Yaw, 0f);
    figure.Scale = new Vector3(PIECE_SIZE, PIECE_SIZE, PIECE_SIZE);
    return figure;
  }

  private void Surround(Node3D root, string model, Color color, string motion) {
    var ring = _models[model].Place(color, material: MarkerMaterial(motion), castShadow: false);
    ring.Position = new Vector3(0f, 0.006f, 0f);
    root.AddChild(ring);
  }

  private void RemovePiece(Vector2I pos) {
    _badges?.RemoveHealth(pos);
    _badges?.SetOccupied(pos, false);
    if (_pieces.Remove(pos, out var piece) && IsInstanceValid(piece.Root)) {
      piece.Root.GetParent()?.RemoveChild(piece.Root);
      piece.Root.QueueFree();
    }
  }

  /// <summary>
  /// The selected piece gets a golden line around it, and the ones of the player are held a little above the board, as
  /// if between two fingers.
  /// </summary>
  private void LiftPiece(Vector2I? tile) {
    if (_pickedUp is { } before && before != tile && _pieces.TryGetValue(before, out var old)) {
      Trace(old, picked: false);
      Raise(old, 0f);
    }
    _pickedUp = tile;
    if (tile is not { } pos || !_pieces.TryGetValue(pos, out var piece)) return;
    Trace(piece, picked: true);
    if (piece.Look.Player == _lastState?.MyPlayerId) Raise(piece, PICKED_UP);
  }

  /// <summary>Draws the line around a piece in gold, or in the ink that all of them have.</summary>
  private static void Trace(Piece piece, bool picked) {
    if (!IsInstanceValid(piece.Figure)) return;
    var meshes = new List<GeometryInstance3D>();
    CollectMeshes(piece.Figure, meshes);
    foreach (var mesh in meshes) {
      mesh.SetInstanceShaderParameter(_ink, picked ? _selectColor : default(Variant));
      mesh.SetInstanceShaderParameter(_line, picked ? PICKED_LINE : default(Variant));
    }
  }

  private void Raise(Piece piece, float height) {
    if (!IsInstanceValid(piece.Figure) || Mathf.IsEqualApprox(piece.Figure.Position.Y, height)) return;
    var tween = piece.Figure.CreateTween();
    tween.TweenProperty(piece.Figure, "position:y", height, 0.14f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  private float PieceTop(ClientGameState state, Vector2I pos) {
    if (_pieces.TryGetValue(pos, out var piece)) return _models.UnitHeight(piece.Look.Type, piece.Look.Tribe) * PIECE_SIZE;
    var troop = state.IsInside(pos) ? state.Troops[pos] : default;
    return troop.IsValid() ? _models.UnitHeight(troop.Type, TribeType.Imperius) * PIECE_SIZE : 0.55f;
  }

  // Where pieces stand ---------------------------------------------------------------------------------------------

  /// <summary>
  /// Place of a piece on its tile: in front of whatever is built there, on the ledge of mountains, on the deck
  /// of bridges and beside the pier of ports.
  /// </summary>
  private static Vector3 StandingPlace(ClientGameState? state, Vector2I pos, bool? naval = null) {
    var origin = TileOrigin(pos);
    if (state == null || !state.IsInside(pos)) return origin + new Vector3(0f, LAND_TOP_Y, 0f);

    var tile = state.Grid[pos];
    var top = origin + new Vector3(0f, TileTopY(tile.Kind), 0f);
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
    if (IsPort(tile)) {
      var yaw = Mathf.DegToRad(PortYaw(state, pos));
      return top + new Vector3(0.27f, 0f, 0.13f).Rotated(Vector3.Up, yaw);
    }
    if (tile.Roads) return top + (ship ? new Vector3(0.24f, 0f, 0.24f) : new Vector3(0f, DECK_Y, 0f));
    if (tile.Building != 0 || tile.Ruin) return top + new Vector3(0.23f, 0f, 0.23f);
    return tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Normal ? top : top + new Vector3(0.12f, 0f, 0.12f);
  }

  private static float StandingYaw(ClientGameState state, Vector2I pos, TroopType type) {
    if (ModelLibrary.IsNavalUnit(type) && IsPort(state.Grid[pos])) return PortYaw(state, pos);
    return ModelLibrary.IsLongUnit(type) ? LONG_PIECE_YAW : FRONT_YAW;
  }

  // City labels ---------------------------------------------------------------------------------------------------------

  private void AttachCityLabel(ClientGameState state, uint index) {
    var pos = state.Grid.IndexToGridPosition(index);
    var tile = state.Grid[index];
    if (tile.Kind != TileKind.Village || !state.IsTileExplored(pos)) return;

    var anchor = TileOrigin(pos) + new Vector3(0.50f, LAND_TOP_Y, 0.50f);
    var city = tile.City != 0 ? tile.GetCustomData<CityData>() : default;
    var name = "Village";
    var text = name;
    if (city.Level > 0) {
      name = CityNames.NameFor(tile.Biome, (uint)tile.City, pos);
      var reward = (uint)city.Owner == state.MyPlayerId && city.PendingRewardLevel >= 2;
      text = $"{name} Lv.{city.Level} ★{city.Stars} ({city.Population}/{city.MaxPopulation}){(city.Connected ? " ✦" : "")}{(reward ? " [Lv+!]" : "")}";
      _badges?.SetCityBadge(index, pos, anchor, new CityBadge(
        name, TechCatalog.PlayerColor((uint)city.Owner), city.Level, city.Capital, reward, state.GetPlayer((uint)city.Owner)?.TeamId ?? 0));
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
