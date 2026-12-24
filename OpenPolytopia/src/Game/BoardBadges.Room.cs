namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// How the signs of the cities hang. A city never loses its name: when there is a crowd around it the sign goes up or down, or a bit to
/// the side, and gets a little smaller, so that it covers as little as possible of the faces and of the dials of the pieces. Only from
/// far away, where names would cover each other, the ones of the smaller cities wait until somebody gets closer.
/// </summary>
internal sealed partial class BoardBadges {
  /// <summary>The part of a piece that tells what it is.</summary>
  private const float FACE_SHARE = 0.42f, FACE_WIDTH = 0.36f;
  /// <summary>The dial of a warrior: how far it goes from the middle, in tiles; and up and down on the screen, compared with that.</summary>
  private const float DIAL_WIDTH = 0.25f, DIAL_DEPTH = 0.66f, DIAL_ENDS = 0.24f;
  /// <summary>Farther than this, in tiles, nothing gets in the way of a sign.</summary>
  private const int NEAR = 3;
  /// <summary>Room left between a sign and what it gives way to.</summary>
  private const float BREATH = 1.5f;

  /// <summary>How bad it is to cover something completely.</summary>
  private const float OVER_SIGN = 4f, OVER_FORECAST = 1.2f, OVER_FACE = 1f, OVER_DIAL = 1.1f, OVER_BODY = 0.14f;
  /// <summary>How bad it is to be smaller, and to move by a whole tile: below its city a sign would look like the name of whoever stands there.</summary>
  private const float SHRUNK = 0.12f, UPWARDS = 0.26f, DOWNWARDS = 0.50f, SIDEWAYS = 0.55f;
  /// <summary>What is still fine. Beyond that it's worth looking on both sides, too.</summary>
  private const float ENOUGH = 0.30f;
  /// <summary>How much better another place has to be to go there.</summary>
  private const float HABIT = 0.05f;
  /// <summary>The size of a sign in a crowd.</summary>
  private const float SMALL = 0.84f;
  /// <summary>How far a sign goes, in tiles: from a bit below the corner of its city to the roofs.</summary>
  private const float LOWEST = -0.18f, HIGHEST = 0.92f, STEP = 0.055f, ASIDE = 0.28f, FAR_ASIDE = 0.50f;
  private const float SLIDE_SPEED = 11f;

  /// <summary>How a sign hangs.</summary>
  /// <param name="Lift">How far above the corner of its city, in tiles.</param>
  /// <param name="Shift">How far to the right of it.</param>
  /// <param name="Size">How large, compared with the others.</param>
  /// <param name="Name">How much of the name there is, from 0 to 1.</param>
  private readonly record struct Spot(float Lift, float Shift, float Size, float Name) {
    public Spot Towards(Spot goal, float share) {
      static float Go(float from, float to, float share, float enough) => Mathf.Abs(to - from) < enough ? to : Mathf.Lerp(from, to, share);
      return new Spot(Go(Lift, goal.Lift, share, 0.004f), Go(Shift, goal.Shift, share, 0.004f), Go(Size, goal.Size, share, 0.004f), Go(Name, goal.Name, share, 0.01f));
    }
  }

  private readonly List<CityEntry> _order = [];
  private readonly List<Rect2> _hung = [];
  private readonly List<(Rect2 Area, float Weight)> _around = [];

  /// <summary>Decides how every sign should hang: first the cities that matter most, and the others where there is still room.</summary>
  private void FindRoom(in Hooks hooks, bool far) {
    _order.Clear();
    _order.AddRange(_cities.Values);
    _order.Sort((a, b) => Importance(b).CompareTo(Importance(a)) is not 0 and var first ? first : (a.Tile.Y, a.Tile.X).CompareTo((b.Tile.Y, b.Tile.X)));
    _hung.Clear();
    foreach (var entry in _order) {
      _around.Clear();
      if (!far) LookAround(entry, hooks);
      var spot = FindSpot(entry, hooks, name: 1f);
      if (Crosses(AreaOf(entry, spot, hooks))) {
        // Two names on top of each other can't be read at all: this one says the level, as far from the others as it can.
        foreach (var other in _hung) _around.Add((other.Grow(BREATH), OVER_SIGN));
        spot = FindSpot(entry, hooks, name: 0f);
      }
      entry.Goal = spot;
      _hung.Add(AreaOf(entry, spot, hooks));
    }
  }

  private int Importance(CityEntry entry) => (entry.Tile == _lit ? 1000 : 0) + (entry.Badge.RewardWaiting ? 400 : 0) + (entry.Badge.Capital ? 200 : 0) + entry.Badge.Level;

  /// <summary>What there is around a city that a sign should leave alone.</summary>
  private void LookAround(CityEntry entry, in Hooks hooks) {
    for (var y = -1; y <= 2; y++) {
      for (var x = -1; x <= 2; x++) {
        if (!_pieces.TryGetValue(entry.Tile + new Vector2I(x, y), out var piece)) continue;
        var (face, body, dial) = hooks.Outline(piece);
        _around.Add((face.Grow(BREATH), OVER_FACE));
        _around.Add((body, OVER_BODY));
        if (piece.HasDial) _around.Add((dial.Grow(BREATH), OVER_DIAL));
      }
    }
    foreach (var (tag, tile, anchor) in _forecasts) {
      if ((tile - entry.Tile).LengthSquared() <= NEAR * NEAR) _around.Add((hooks.AreaOf(anchor, tag.Size).Grow(BREATH), OVER_FORECAST));
    }
  }

  /// <summary>Where a sign covers the least, without going too far from its city.</summary>
  private Spot FindSpot(CityEntry entry, in Hooks hooks, float name) {
    var (best, least) = (new Spot(0f, 0f, 1f, name), float.PositiveInfinity);
    // Without anybody around there is no reason to go anywhere.
    if (_around.Count == 0) return best;
    foreach (var shift in (ReadOnlySpan<float>)[0f, -ASIDE, ASIDE, -FAR_ASIDE, FAR_ASIDE]) {
      if (shift != 0f && least < ENOUGH) break;
      foreach (var size in (ReadOnlySpan<float>)[1f, SMALL]) {
        for (var i = 0; ; i++) {
          var lift = i == 0 ? 0f : LOWEST + ((i - 1) * STEP);
          if (lift > HIGHEST) break;
          var spot = new Spot(lift, shift, size, name);
          var trouble = (size < 1f ? SHRUNK : 0f) + (lift < 0f ? lift * -DOWNWARDS : lift * UPWARDS) + (Mathf.Abs(shift) * SIDEWAYS) - (entry.Goal == spot ? HABIT : 0f);
          if (trouble >= least) continue;
          var area = AreaOf(entry, spot, hooks);
          foreach (var (taken, weight) in _around) trouble += weight * taken.Intersection(area).Area / taken.Area;
          if (trouble < least) (best, least) = (spot, trouble);
        }
      }
    }
    return best;
  }

  private bool Crosses(Rect2 area) {
    foreach (var other in _hung) {
      if (other.Intersects(area)) return true;
    }
    return false;
  }

  private static Rect2 AreaOf(CityEntry entry, Spot spot, in Hooks hooks) => hooks.AreaOf(entry.Anchor, entry.Sign.SizeWith(spot.Name) * hooks.Scale * spot.Size, spot.Lift * hooks.Tile, spot.Shift * hooks.Tile);

  /// <summary>Hangs the signs where they should be. They slide there, unless they have just appeared.</summary>
  private void HangCities(in Hooks hooks, float delta) {
    _sliding = false;
    var share = 1f - Mathf.Exp(-SLIDE_SPEED * delta);
    foreach (var entry in _cities.Values) {
      var now = entry.Now is { } before ? before.Towards(entry.Goal, share) : entry.Goal;
      entry.Now = now;
      _sliding |= now != entry.Goal;
      entry.Sign.Open(now.Name);
      hooks.Hang(entry.Sign, entry.Anchor, hooks.Scale * now.Size, now.Lift * hooks.Tile, now.Shift * hooks.Tile);
    }
  }
}
