namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>How a sign hangs.</summary>
/// <param name="Lift">How far above the corner of its city, in tiles.</param>
/// <param name="Shift">How far to the right of it.</param>
/// <param name="Size">How large, compared with the others.</param>
/// <param name="Name">How much of the name there is, from 0 to 1.</param>
internal readonly record struct SignSpot(float Lift, float Shift, float Size, float Name) {
  public SignSpot Towards(SignSpot goal, float share) {
    static float Go(float from, float to, float share, float enough) => Mathf.Abs(to - from) < enough ? to : Mathf.Lerp(from, to, share);
    return new SignSpot(Go(Lift, goal.Lift, share, 0.004f), Go(Shift, goal.Shift, share, 0.004f), Go(Size, goal.Size, share, 0.004f), Go(Name, goal.Name, share, 0.01f));
  }
}

/// <summary>
/// Finds a place for the signs of the cities. A city never loses its name: when there is a crowd around it the sign goes up or down, or a bit to
/// the side, and gets a little smaller, so that it covers as little as possible of the faces and of the dials of the pieces. Only from
/// far away, where names would cover each other, the ones of the smaller cities wait until somebody gets closer.
/// </summary>
internal sealed class Elbowroom {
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

  /// <summary>Where the signs hang that have found their place already.</summary>
  private readonly List<Rect2> _hung = [];
  /// <summary>What there is around the next one, and how bad it would be to cover it.</summary>
  private readonly List<(Rect2 Area, float Weight)> _around = [];

  /// <summary>Everybody takes their sign down.</summary>
  public void Clear() => _hung.Clear();

  /// <summary>The next one has other neighbors.</summary>
  public void Turn() => _around.Clear();

  public void Avoid(Bystander piece, in Hooks hooks) {
    var (face, body, dial) = hooks.Outline(piece);
    _around.Add((face.Grow(BREATH), OVER_FACE));
    _around.Add((body, OVER_BODY));
    if (piece.HasDial) _around.Add((dial.Grow(BREATH), OVER_DIAL));
  }

  public void AvoidForecast(Rect2 area) => _around.Add((area.Grow(BREATH), OVER_FORECAST));

  /// <summary>Hangs a sign where it covers the least, and remembers where that is.</summary>
  /// <param name="before">Where it was.</param>
  /// <param name="areaOf">What it covers in a place.</param>
  public SignSpot Hang(SignSpot before, Func<SignSpot, Rect2> areaOf) {
    var spot = Find(before, areaOf, name: 1f);
    if (Crosses(areaOf(spot))) {
      // Two names on top of each other can't be read at all: this one says the level, as far from the others as it can.
      foreach (var other in _hung) _around.Add((other.Grow(BREATH), OVER_SIGN));
      spot = Find(before, areaOf, name: 0f);
    }
    _hung.Add(areaOf(spot));
    return spot;
  }

  private bool Crosses(Rect2 area) {
    foreach (var other in _hung) if (other.Intersects(area)) return true;
    return false;
  }

  private SignSpot Find(SignSpot before, Func<SignSpot, Rect2> areaOf, float name) {
    var (best, least) = (new SignSpot(0f, 0f, 1f, name), float.PositiveInfinity);
    // Without anybody around there is no reason to go anywhere.
    if (_around.Count == 0) return best;
    foreach (var shift in (ReadOnlySpan<float>)[0f, -ASIDE, ASIDE, -FAR_ASIDE, FAR_ASIDE]) {
      if (shift != 0f && least < ENOUGH) break;
      foreach (var size in (ReadOnlySpan<float>)[1f, SMALL]) {
        for (var i = 0; ; i++) {
          var lift = i == 0 ? 0f : LOWEST + ((i - 1) * STEP);
          if (lift > HIGHEST) break;
          var spot = new SignSpot(lift, shift, size, name);
          var trouble = (size < 1f ? SHRUNK : 0f) + (lift < 0f ? lift * -DOWNWARDS : lift * UPWARDS) + (Mathf.Abs(shift) * SIDEWAYS) - (before == spot ? HABIT : 0f);
          if (trouble >= least) continue;
          var area = areaOf(spot);
          foreach (var (taken, weight) in _around) trouble += weight * taken.Intersection(area).Area / taken.Area;
          if (trouble < least) (best, least) = (spot, trouble);
        }
      }
    }
    return best;
  }
}
