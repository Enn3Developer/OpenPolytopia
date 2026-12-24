namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Which unit comes from which city: a thread of wool, sewn on the board from one to the other. A unit shows the way to its city, and
/// a city to all of its units.
/// </summary>
public partial class BoardRenderer {
  /// <summary>Board between two stitches, and what is left free around a unit.</summary>
  private const float STITCH_GAP = 0.205f, STITCH_ROOM = 0.36f;
  /// <summary>A city is a patch: its thread goes around it, this far from the middle.</summary>
  private const float PATCH = 0.462f;
  private const int PATCH_STITCHES = 4;
  /// <summary>Seconds that it takes to sew: a while for anything, and some more for every tile.</summary>
  private const float SEWING = 0.22f, SEWING_TILE = 0.035f, LONGEST_SEWING = 0.55f;
  /// <summary>When it gets there, compared with when the whole patch is done.</summary>
  private const float ARRIVAL = 0.72f;

  private static readonly StringName _sewn = "sewn";

  /// <summary>What has been sewn last: it isn't done again whenever something else changes.</summary>
  private (Vector2I City, string Units) _pattern;

  /// <summary>Sews the threads of a city to its units, or of one of them to its city.</summary>
  /// <param name="state">The match.</param>
  /// <param name="city">The tile of the city.</param>
  /// <param name="units">Where its units are.</param>
  /// <param name="fromCity">Whether the needle starts there.</param>
  private void Sew(ClientGameState state, Vector2I city, IReadOnlyList<Vector2I> units, bool fromCity) {
    var stitches = new List<(Transform3D Place, float Turn)>();
    var away = units.Where(unit => unit != city).ToList();
    var longest = away.Count == 0 ? 0f : away.Max(unit => TileOrigin(unit).DistanceTo(TileOrigin(city)));
    foreach (var unit in away) SewThread(state, city, unit, longest, fromCity, stitches);
    if (!fromCity && away.Count > 0) SewPatch(state, city, away[0], stitches);

    var pattern = (city, string.Join(' ', units));
    var isNew = pattern != _pattern;
    _pattern = pattern;
    if (stitches.Count == 0) return;

    var wool = _models["markers/stitch"].Parts[0];
    var thread = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = wool.Mesh, InstanceCount = stitches.Count };
    for (var i = 0; i < stitches.Count; i++) {
      thread.SetInstanceTransform(i, stitches[i].Place * wool.Transform);
      thread.SetInstanceCustomData(i, new Color(stitches[i].Turn, 0f, 0f));
    }
    var node = new MultiMeshInstance3D { Multimesh = thread, MaterialOverride = LoadMaterial(THREAD_MATERIAL), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    node.SetInstanceShaderParameter("tint", _selectColor);
    _highlightsRoot.AddChild(node);
    if (!isNew || Pace >= BLUR) return;

    node.SetInstanceShaderParameter(_sewn, 0f);
    Animate(node).TweenMethod(Callable.From<float>(done => node.SetInstanceShaderParameter(_sewn, done)), 0f, 1f, Mathf.Min(LONGEST_SEWING, SEWING + (longest * SEWING_TILE)))
      .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
  }

  private void SewThread(ClientGameState state, Vector2I city, Vector2I unit, float longest, bool fromCity, List<(Transform3D Place, float Turn)> stitches) {
    var (start, middle) = (Flat(StandingPlace(state, unit)), TileOrigin(city));
    var way = middle - start;
    // It ends where the patch begins, and that has corners.
    var end = way.Length() - (PATCH * way.Length() / Mathf.Max(Mathf.Abs(way.X), Mathf.Abs(way.Z)));
    var room = _pieces.TryGetValue(unit, out var piece) ? STITCH_ROOM * Mathf.Max(1f, _models.RingSize(piece.Look.Type)) : STITCH_ROOM;
    var free = end - room;
    if (free < STITCH_GAP * 0.4f) return;
    var (count, direction) = (Math.Max(1, Mathf.RoundToInt(free / STITCH_GAP)), way.Normalized());
    var turned = new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z));
    for (var i = 0; i < count; i++) {
      var along = (i + 0.5f) / count;
      var place = start + (direction * (room + (free * along)));
      if (Lie(state, place) is not { } lying) continue;
      stitches.Add((new Transform3D(turned, lying), fromCity ? (1f - along) * free / longest : along * ARRIVAL));
    }
  }

  /// <summary>The thread goes around the city in both directions from where it gets there.</summary>
  private void SewPatch(ClientGameState state, Vector2I city, Vector2I from, List<(Transform3D Place, float Turn)> stitches) {
    var towards = Flat(StandingPlace(state, from)) - TileOrigin(city);
    var arrival = Mathf.Atan2(towards.X, towards.Z);
    for (var side = 0; side < 4; side++) {
      for (var i = 0; i < PATCH_STITCHES; i++) {
        var turned = new Basis(Vector3.Up, (side + 1) * Mathf.Pi * 0.5f);
        var place = turned * new Vector3(-PATCH, 0f, (((i + 0.5f) / PATCH_STITCHES) - 0.5f) * PATCH * 2f);
        if (Lie(state, TileOrigin(city) + place) is not { } lying) continue;
        var far = Mathf.Abs(Mathf.AngleDifference(arrival, Mathf.Atan2(place.X, place.Z))) / Mathf.Pi;
        stitches.Add((new Transform3D(turned, lying), Mathf.Lerp(ARRIVAL, 1f, far)));
      }
    }
  }

  private static Vector3 Flat(Vector3 place) => place with { Y = 0f };

  /// <summary>Lays a stitch on whatever there is below it; there is nothing to sew on below the clouds.</summary>
  private Vector3? Lie(ClientGameState state, Vector3 place) {
    var tile = new Vector2I(Mathf.RoundToInt(place.X / TILE_SIZE), Mathf.RoundToInt(place.Z / TILE_SIZE));
    if (!state.IsInside(tile) || !IsShown(state, tile)) return null;
    return place with { Y = TopY(state, tile) + OverlayRise(state.GetOverlay(tile)) + MARKER_OFFSET };
  }
}
