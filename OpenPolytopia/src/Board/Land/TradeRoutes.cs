namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>
/// The ways of trade: a line of dashes from harbor to harbor or around an atoll, as on a nautical chart, the trail of a sled where the
/// sea is frozen, and roots below the grass.
/// </summary>
internal sealed class TradeRoutes(BoardRenderer board) : BoardPart(board) {
  private const float DASH_GAP = 0.225f;

  /// <summary>How long the models of the trail are. Each piece gets as long as it has to be to touch the next one, and a little more.</summary>
  private const float TRAIL_LENGTH = 0.25f, TRAIL_OVERLAP = 1.05f;

  private static readonly string[] _trail = ["terrain/sled_trail_a", "terrain/sled_trail_b", "terrain/sled_trail_c"];

  /// <summary>Water left free in front of a harbor.</summary>
  private const float MOORING = 0.40f;

  private const float SAIL_TIME = 0.24f;
  private static readonly Color _dashColor = Color.FromHtml("#FFF3D2");

  /// <summary>How close to a dash of another way the next one can be.</summary>
  private const float CROWDED = 0.17f;

  public void Lay(ClientGameState state) {
    var dashes = new Dictionary<Vector2I, List<Vector3>>();
    foreach (var (_, route) in state.TradeRoutes) {
      if (route.Way == TradeWay.Roots) LayRoots(state, route.Tiles);
      else LayDashes(state, route.Tiles, dashes);
    }
  }

  /// <summary>Draws a way over the water. Where others go already it goes along with them, and leaves them only where it has to.</summary>
  private void LayDashes(ClientGameState state, IReadOnlyList<Vector2I> tiles, Dictionary<Vector2I, List<Vector3>> others) {
    var i = 0u;
    var mine = new List<(Vector2I Tile, Vector3 Place)>();
    foreach (var (from, to) in Cut(tiles, DASH_GAP)) {
      var (place, way, turn) = ((from + to) * 0.5f, to - from, i++);
      var tile = new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Z));
      if (!state.IsInside(tile) || !Sight.IsShown(state, tile)) continue;
      if (others.TryGetValue(tile, out var there) && there.Exists(other => other.DistanceTo(place) < CROWDED)) continue;
      mine.Add((tile, place));
      var cover = Sight.CoverAt(state, tile);
      place.Y = Sight.TopY(state, tile) + OverlayRise(cover);
      var basis = new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z));
      if (cover == TileOverlay.Ice)
        Placer.Scenery.Add(Models[_trail[turn % _trail.Length]], new Transform3D(basis.ScaledLocal(new Vector3(1f, 1f, way.Length() / TRAIL_LENGTH * TRAIL_OVERLAP)), place), ModelBatcher.Dye(Colors.White, QuietSeed(0)), shadow: false);
      else Placer.Scenery.Add(Models["terrain/route"], new Transform3D(basis, place), ModelBatcher.Dye(_dashColor, QuietSeed(turn)), shadow: false);
    }
    foreach (var (tile, place) in mine) {
      if (!others.TryGetValue(tile, out var there)) others[tile] = there = [];
      there.Add(place);
    }
  }

  /// <summary>Cuts a way into pieces of the same length, more or less the one that is asked for, and leaves the water in front of both harbors out.</summary>
  private static IEnumerable<(Vector3 From, Vector3 To)> Cut(IReadOnlyList<Vector2I> tiles, float length) {
    const int finely = 16;
    var points = Enumerable.Range(0, ((tiles.Count - 1) * finely) + 1).Select(i => PointOn(tiles, (float)i / ((tiles.Count - 1) * finely)).Place).ToList();
    var walked = new float[points.Count];
    for (var i = 1; i < points.Count; i++) walked[i] = walked[i - 1] + points[i - 1].DistanceTo(points[i]);
    Vector3 After(float distance) {
      var next = 1;
      while (next < points.Count - 1 && walked[next] < distance) next++;
      return points[next - 1].Lerp(points[next], (distance - walked[next - 1]) / (walked[next] - walked[next - 1]));
    }
    var free = walked[^1] - (MOORING * 2f);
    var pieces = Math.Max(1, Mathf.RoundToInt(free / length));
    for (var i = 0; i < pieces; i++) yield return (After(MOORING + (free * i / pieces)), After(MOORING + (free * (i + 1) / pieces)));
  }

  private void LayRoots(ClientGameState state, IReadOnlyList<Vector2I> tiles) {
    for (var i = 1; i < tiles.Count; i++) {
      var (a, b) = (tiles[i - 1], tiles[i]);
      if (!Sight.IsShown(state, a) || !Sight.IsShown(state, b)) continue;
      LayRoot(state, a, b - a);
      LayRoot(state, b, a - b);
    }
  }

  private void LayRoot(ClientGameState state, Vector2I tile, Vector2I way) {
    var place = new Transform3D(new Basis(Vector3.Up, YawTowards(way)), Sight.TileTop(state, tile) + new Vector3(0f, OverlayRise(state.GetOverlay(tile)), 0f));
    Placer.Scenery.Add(Models[way.X != 0 && way.Y != 0 ? "terrain/root_diagonal" : "terrain/root"], place, ModelBatcher.Dye(Colors.White, QuietSeed(HashTile(tile.X, tile.Y))));
  }

  /// <summary>A place on a way that takes its bends gently, and where it leads from there; <paramref name="t"/> goes from 0 to 1.</summary>
  private static (Vector3 Place, Vector3 Way) PointOn(IReadOnlyList<Vector2I> tiles, float t) {
    Vector3 At(int i) => TileOrigin(tiles[Math.Clamp(i, 0, tiles.Count - 1)]);
    Vector3 On(float along) {
      var i = Math.Clamp((int)along, 0, tiles.Count - 2);
      return At(i).CubicInterpolate(At(i + 1), At(i - 1), At(i + 2), along - i);
    }
    var along = Mathf.Clamp(t, 0f, 1f) * (tiles.Count - 1);
    return (On(along), On(Mathf.Min(along + 0.05f, tiles.Count - 1)) - On(Mathf.Max(along - 0.05f, 0f)));
  }

  /// <summary>
  /// The first merchant leaves as soon as there is a way: over the water by boat, over the ice on a sled, or along the roots as a
  /// spore.
  /// </summary>
  public void Sail(TradeRoute route, Color color) {
    if (State is not { } state || route.Tiles.Count < 2) return;
    var tiles = route.Tiles.ToList();
    var atSea = route.Way != TradeWay.Roots;
    var merchant = new Node3D { Visible = false };
    Effects.Root.AddChild(merchant);
    var boat = Models[atSea ? "fx/merchant" : "fx/venom"].Place(color);
    var sled = atSea ? Models["fx/merchant_sled"].Place(color) : null;
    merchant.AddChild(boat);
    if (sled != null) merchant.AddChild(sled);

    var tween = Effects.Animate(merchant);
    tween.TweenMethod(Callable.From<float>(t => {
      var (place, way) = PointOn(tiles, t);
      var tile = new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Z));
      if (!state.IsInside(tile)) return;
      var size = Mathf.Clamp(Mathf.Min(t, 1f - t) * tiles.Count * 2f, 0.01f, 1f);
      var cover = Sight.CoverAt(state, tile);
      place.Y = Sight.TopY(state, tile) + (atSea ? OverlayRise(cover) : 0.10f);
      if (sled != null) (boat.Visible, sled.Visible) = (cover != TileOverlay.Ice, cover == TileOverlay.Ice);
      merchant.Position = merchant.Visible ? new Vector3(place.X, Mathf.Lerp(merchant.Position.Y, place.Y, 0.3f), place.Z) : place;
      merchant.Rotation = new Vector3(0f, Mathf.Atan2(way.X, way.Z), 0f);
      merchant.Scale = Vector3.One * size;
      merchant.Visible = true;
    }), 0f, 1f, SAIL_TIME * (tiles.Count + 1)).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    tween.TweenCallback(Callable.From(() => {
      Effects.Throw("fx/star", merchant.Position + new Vector3(0f, 0.2f, 0f), 6, 0.8f, [Colors.White]);
      merchant.QueueFree();
    }));
  }
}
