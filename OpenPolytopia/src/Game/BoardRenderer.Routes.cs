namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// The ways of trade: a line of dashes from harbor to harbor or around an atoll, as on a nautical chart, the tracks of a sled where
/// the sea is frozen, and roots below the grass.
/// </summary>
public partial class BoardRenderer {
  private const float DASH_GAP = 0.225f;
  /// <summary>How long the model of the tracks is. Each piece gets as long as it has to be to touch the next one, and a little more.</summary>
  private const float TRACK_LENGTH = 0.25f, TRACK_OVERLAP = 1.05f;
  /// <summary>Water left free in front of a harbor.</summary>
  private const float MOORING = 0.40f;
  private const float SAIL_TIME = 0.24f;

  private static readonly Color _dashColor = Color.FromHtml("#FFF3D2");

  private void LayTradeRoutes(ClientGameState state) {
    foreach (var (_, route) in state.TradeRoutes) {
      if (route.Way == TradeWay.Roots) LayRoots(state, route.Tiles);
      else LayDashes(state, route.Tiles);
    }
  }

  private void LayDashes(ClientGameState state, IReadOnlyList<Vector2I> tiles) {
    var distance = 0f;
    for (var i = 1; i < tiles.Count; i++) distance += TileOrigin(tiles[i - 1]).DistanceTo(TileOrigin(tiles[i]));
    var dashes = Math.Max(1, Mathf.RoundToInt((distance - (MOORING * 2f)) / DASH_GAP));
    var share = MOORING / distance;
    for (var i = 0; i < dashes; i++) {
      var (place, way) = PointOn(tiles, Mathf.Lerp(share, 1f - share, (i + 0.5f) / dashes));
      var tile = new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Z));
      if (!state.IsInside(tile) || !IsShown(state, tile)) continue;
      var cover = CoverAt(state, tile);
      place.Y = TopY(state, tile) + OverlayRise(cover);
      if (cover == TileOverlay.Ice) {
        var (from, to) = (PointOn(tiles, Mathf.Lerp(share, 1f - share, (float)i / dashes)).Place, PointOn(tiles, Mathf.Lerp(share, 1f - share, (i + 1f) / dashes)).Place);
        way = to - from;
        var length = new Vector3(1f, 1f, way.Length() / TRACK_LENGTH * TRACK_OVERLAP);
        _scenery.Add(_models["terrain/sled_track"], new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z)).ScaledLocal(length), ((from + to) * 0.5f) with { Y = place.Y }), ModelBatcher.Dye(Colors.White, QuietSeed(0)), shadow: false);
      }
      else {
        _scenery.Add(_models["terrain/route"], new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z)), place), ModelBatcher.Dye(_dashColor, QuietSeed((uint)i)), shadow: false);
      }
    }
  }

  private void LayRoots(ClientGameState state, IReadOnlyList<Vector2I> tiles) {
    for (var i = 1; i < tiles.Count; i++) {
      var (a, b) = (tiles[i - 1], tiles[i]);
      if (!IsShown(state, a) || !IsShown(state, b)) continue;
      LayRoot(state, a, b - a);
      LayRoot(state, b, a - b);
    }
  }

  private void LayRoot(ClientGameState state, Vector2I tile, Vector2I way) {
    var place = new Transform3D(new Basis(Vector3.Up, YawTowards(way)), TileTop(state, tile) + new Vector3(0f, OverlayRise(state.GetOverlay(tile)), 0f));
    _scenery.Add(_models[way.X != 0 && way.Y != 0 ? "terrain/root_diagonal" : "terrain/root"], place, ModelBatcher.Dye(Colors.White, QuietSeed(HashTile(tile.X, tile.Y))));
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
  public void AnimateTrade(TradeRoute route, Color color) {
    ArgumentNullException.ThrowIfNull(route);
    EnsureInitialized();
    if (_lastState is not { } state || route.Tiles.Count < 2) return;
    var tiles = route.Tiles.ToList();
    var atSea = route.Way != TradeWay.Roots;
    var merchant = new Node3D { Visible = false };
    _effectsRoot.AddChild(merchant);
    var boat = _models[atSea ? "fx/merchant" : "fx/venom"].Place(color);
    var sled = atSea ? _models["fx/merchant_sled"].Place(color) : null;
    merchant.AddChild(boat);
    if (sled != null) merchant.AddChild(sled);

    var tween = Animate(merchant);
    tween.TweenMethod(Callable.From<float>(t => {
      var (place, way) = PointOn(tiles, t);
      var tile = new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Z));
      if (!state.IsInside(tile)) return;
      var size = Mathf.Clamp(Mathf.Min(t, 1f - t) * tiles.Count * 2f, 0.01f, 1f);
      var cover = CoverAt(state, tile);
      place.Y = TopY(state, tile) + (atSea ? OverlayRise(cover) : 0.10f);
      if (sled != null) (boat.Visible, sled.Visible) = (cover != TileOverlay.Ice, cover == TileOverlay.Ice);
      merchant.Position = merchant.Visible ? new Vector3(place.X, Mathf.Lerp(merchant.Position.Y, place.Y, 0.3f), place.Z) : place;
      merchant.Rotation = new Vector3(0f, Mathf.Atan2(way.X, way.Z), 0f);
      merchant.Scale = Vector3.One * size;
      merchant.Visible = true;
    }), 0f, 1f, SAIL_TIME * (tiles.Count + 1)).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    tween.TweenCallback(Callable.From(() => {
      Throw("fx/star", merchant.Position + new Vector3(0f, 0.2f, 0f), 6, 0.8f, [Colors.White]);
      merchant.QueueFree();
    }));
  }
}
