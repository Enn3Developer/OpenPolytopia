namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Ice that gives way: whoever breaks it jumps, and from where they come down the cracks run around them.</summary>
internal sealed class IceBreaker(BoardRenderer board) : BoardPart(board) {
  /// <summary>How long a unit is in the air before it comes down on the ice, and how much later each sheet breaks than the one before it.</summary>
  private const float STOMP = 0.30f, NEXT_SHEET = 0.065f;

  private const int FLOES = 5;

  /// <summary>Remembers what there is on some ice that is about to break: as soon as the news are told it's gone, but it can't be seen yet that it is.</summary>
  /// <param name="state">The match, before the news.</param>
  /// <param name="tile">Where the ice is.</param>
  public Sheet SheetAt(ClientGameState state, Vector2I tile) {
    var level = Buildings.LevelAt(state, tile);
    var building = Construction.TypeAt(state, tile) switch {
      BuildingType.IceTemple => $"{ModelLibrary.BuildingFile(BuildingType.IceTemple)}_{Math.Clamp(level, 1, ModelLibrary.TEMPLE_LEVELS)}",
      BuildingType.IceBank => ModelLibrary.BuildingFile(BuildingType.IceBank, level),
      BuildingType.Outpost => ModelLibrary.BuildingFile(BuildingType.Outpost),
      _ => null,
    };
    var site = Landscape.SiteAt(state, tile);
    return new Sheet(tile, building, state.ColorOf((uint)state.Grid[tile].Owner), site.BuildingSpot, site.BuildingSize);
  }

  /// <summary>
  /// The ice around a unit gives way: the unit jumps, and from where it comes down the cracks run around it on both sides, beginning in front of
  /// its eyes.
  /// </summary>
  /// <param name="ice">What was there, see <see cref="SheetAt"/>.</param>
  /// <param name="unit">Who breaks it. Without anybody it gives way by itself.</param>
  public void Break(IEnumerable<Sheet> ice, Vector2I? unit = null) {
    if (Board.IsTooFast || State is not { } state) return;
    var (piece, center) = (unit is { } who && Pieces.All.TryGetValue(who, out var found) ? found : null, unit ?? default);
    // How far around the unit it is, in tiles: 0 in front of it, 4 behind its back.
    float Around(Vector2I tile) => piece == null || tile == center ? 0f : Mathf.Abs(Mathf.Wrap(YawTowards(tile - center) - piece.Look.Yaw, -Mathf.Pi, Mathf.Pi)) / (Mathf.Pi * 0.25f);
    var sheets = ice.Where(sheet => Sight.IsShown(state, sheet.Tile)).Select(sheet => (Sheet: sheet, Turn: Around(sheet.Tile))).OrderBy(sheet => sheet.Turn).ToList();
    if (sheets.Count == 0) return;
    if (piece != null) Stomp(piece);
    var start = piece == null ? 0f : STOMP;
    for (var i = 0; i < sheets.Count; i++) BreakSheet(state, sheets[i].Sheet, start + (sheets[i].Turn * NEXT_SHEET), isAlone: sheets.Count < 4, isHeard: i == 0 || i == sheets.Count - 1);
    var landing = Effects.Animate();
    landing.TweenInterval(start + 0.001f);
    landing.TweenCallback(Callable.From(() => Board.Make(Noise.Crack)));
  }

  /// <summary>A piece bends its knees, jumps, and comes down as hard as it can.</summary>
  private void Stomp(Piece piece) {
    const float crouch = 0.08f, length = 0.62f, height = 0.30f;
    var pivot = piece.Pivot;
    if (!IsInstanceValid(pivot)) return;
    Effects.Animate(pivot).TweenMethod(Callable.From<float>(t => {
      var (up, tall) = (0f, 1f);
      if (t < crouch) tall = 1f - (0.18f * Mathf.Sin(t / crouch * Mathf.Pi * 0.5f));
      else if (t < STOMP) {
        var part = (t - crouch) / (STOMP - crouch);
        (up, tall) = (4f * height * part * (1f - part), 1f + (0.12f * Mathf.Sin(part * Mathf.Pi)));
      }
      else if (t < length) tall = 1f - (0.24f * Mathf.Cos((t - STOMP) * 22f) * Mathf.Exp((STOMP - t) * 12f));
      (pivot.Position, pivot.Scale) = (new Vector3(0f, up, 0f), new Vector3(1f / Mathf.Sqrt(tall), tall, 1f / Mathf.Sqrt(tall)));
    }), 0f, length, length);
  }

  /// <summary>One sheet of ice cracks into floes that drift apart, tip over one after the other, and are gone.</summary>
  /// <param name="state">The match.</param>
  /// <param name="sheet">Where it was, and what was on it.</param>
  /// <param name="wait">How long it still holds.</param>
  /// <param name="isAlone">Whether there are no more than a few of them: then there is room for more splinters.</param>
  /// <param name="isHeard">Whether it can be heard when it goes under: not all of them can.</param>
  private void BreakSheet(ClientGameState state, Sheet sheet, float wait, bool isAlone, bool isHeard) {
    // Exactly where the sheet was, and turned the same way.
    var site = Landscape.SiteAt(state, sheet.Tile);
    var (place, hash) = (site.Top, HashTile(sheet.Tile.X, sheet.Tile.Y));
    if (sheet.Building is { } building) GoDown(Models[building].Place(sheet.Color), place + sheet.Spot, sheet.Size, Chance(hash, 80) * Mathf.Tau, wait);
    var root = new Node3D { Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(site.Hash % 4 * 90f)), place) };
    Effects.Root.AddChild(root);
    // Until it's its turn it's as whole as ever.
    var whole = Models[Landscape.ICE].Place(Colors.White);
    root.AddChild(whole);
    var floes = new (Node3D Node, Vector3 Heart, Vector3 Axis, float Late, float Tip)[FLOES];
    for (var i = 0; i < FLOES; i++) {
      var model = Models[$"{Landscape.ICE}_floe_{i + 1}"];
      var node = model.Place(Colors.White);
      node.Visible = false;
      root.AddChild(node);
      var heart = model.Sockets.TryGetValue("heart", out var socket) ? socket.Origin : Vector3.Zero;
      // Whatever is on the outside goes down first.
      var way = (heart with { Y = 0f }).IsZeroApprox() ? Vector3.Right : (heart with { Y = 0f }).Normalized();
      floes[i] = (node, heart, Vector3.Up.Cross(way), 0.10f + (0.22f * Chance(hash, 60 + i)), 0.55f + (0.45f * Chance(hash, 70 + i)));
    }
    var tween = Effects.Animate(root);
    if (wait > 0f) tween.TweenInterval(wait);
    tween.TweenCallback(Callable.From(() => {
      whole.Visible = false;
      foreach (var floe in floes) floe.Node.Visible = true;
      Effects.Throw("fx/flake", place + new Vector3(0f, 0.08f, 0f), isAlone ? 9 : 5, 0.85f, [Colors.White], 1.0f, gravity: 2.0f, lift: 1.5f);
    }));
    tween.TweenMethod(Callable.From<float>(t => {
      foreach (var (node, heart, axis, late, tip) in floes) {
        // A jolt, and then each of them for itself.
        var jolt = 0.035f * Mathf.Sin(Mathf.Min(t / 0.14f, 1f) * Mathf.Pi);
        var since = Mathf.Max(0f, t - late);
        var (drift, bob) = (0.13f * (1f - Mathf.Exp(-3.2f * since)), 0.016f * Mathf.Sin(since * 13f) * Mathf.Exp(-3f * since));
        var sink = 0.62f * since * since;
        var turn = new Basis(axis, tip * Mathf.SmoothStep(0.05f, 0.75f, since));
        node.Transform = new Transform3D(turn, heart - (turn * heart) + ((heart with { Y = 0f }).Normalized() * drift) + new Vector3(0f, jolt + bob - sink, 0f));
      }
    }), 0f, 1.05f, 1.05f);
    tween.TweenCallback(Callable.From(root.QueueFree));
    var splash = Effects.Animate(root);
    splash.TweenInterval(wait + 0.30f);
    splash.TweenCallback(Callable.From(() => {
      Effects.Splash(place + new Vector3(0f, 0.04f, 0f), isAlone ? 12 : 7, 0.95f);
      if (isHeard) Board.Make(Noise.Plunge);
    }));
  }

  /// <summary>What stood on the ice leans over, and goes under with it.</summary>
  private void GoDown(Node3D building, Vector3 place, float size, float way, float wait) {
    building.Transform = new Transform3D(Basis.FromScale(Vector3.One * size), place);
    Effects.Root.AddChild(building);
    var axis = new Vector3(Mathf.Cos(way), 0f, Mathf.Sin(way));
    var tween = Effects.Animate(building);
    if (wait > 0f) tween.TweenInterval(wait);
    tween.TweenMethod(Callable.From<float>(t => {
      var (shiver, since) = (0.035f * Mathf.Sin(t * 44f) * Mathf.Exp(-9f * t), Mathf.Max(0f, t - 0.14f));
      building.Transform = new Transform3D(new Basis(axis, shiver + (0.75f * Mathf.SmoothStep(0f, 1.1f, since))).Scaled(Vector3.One * size), place + new Vector3(0f, -0.95f * since * since, 0f));
    }), 0f, 1.15f, 1.15f);
    tween.TweenCallback(Callable.From(building.QueueFree));
  }
}
