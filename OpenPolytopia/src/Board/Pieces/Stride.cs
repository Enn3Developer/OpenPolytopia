namespace OpenPolytopia;

using System;
using Common;
using Godot;
using static BoardSpace;

/// <summary>
/// A piece on its way: where it is after some time, and how it stands there. The ones that swim or fly glide around the corners, centipedes crawl, and all
/// the others go the way the people of their edition do, see <see cref="Gait"/>.
/// </summary>
internal sealed class Stride {
  /// <summary>Further than to any of the tiles around.</summary>
  private const float OVER_A_FRIEND = 1.5f;

  private readonly Piece _piece;
  private readonly Journey _journey;
  private readonly Effects _effects;
  private readonly bool _glides, _crawls;
  /// <summary>Which foot was the last one on the ground.</summary>
  private int _foot;

  public Gait Gait { get; }
  /// <summary>Whether it puts its feet down, one after the other.</summary>
  public bool Walks => !_glides && !_crawls;
  private int Steps => _journey.Ways.Count;

  public Stride(Piece piece, Journey journey, Effects effects) {
    (_piece, _journey, _effects, _glides, _crawls) = (piece, journey, effects, Glides(piece), Crawls(piece));
    Gait = Gait.Of(piece.Look.Type, piece.Look.Edition);
    _foot = Gait.Foot(WayAfter(journey.Now.Time), Steps);
  }

  public static bool Glides(Piece piece) => piece.Look.Type.Floats() || piece.Look.Type.Flies();
  public static bool Crawls(Piece piece) => piece.Look.Type is TroopType.Centipede or TroopType.Segment;

  /// <summary>How much longer a way is than a single hop. The longer the leap, the more it counts.</summary>
  public static float LeapsFrom(Vector3 a, Vector3 b) => Mathf.Max(1f, a.DistanceTo(b) * 0.75f);

  /// <summary>How many steps it has made after some time: whoever walks goes on evenly, the others set out and arrive slowly.</summary>
  private float WayAfter(float passed) =>
    Steps * (Walks && !Gait.Floats ? passed / _journey.Time : 0.5f - (0.5f * Mathf.Cos(Mathf.Pi * passed / _journey.Time)));

  /// <summary>Puts it where it is after some time.</summary>
  public void Pass(float passed) {
    var (stops, ways, way) = (_journey.Stops, _journey.Ways, WayAfter(passed));
    var i = Math.Min((int)way, Steps - 1);
    var step = way - i;
    var pose = Gait.At(way, Steps);
    var place = _glides || (Walks && Gait.Floats)
      ? stops[i].CubicInterpolate(stops[i + 1], stops[Math.Max(0, i - 1)], stops[Math.Min(Steps, i + 2)], step)
      : stops[i].Lerp(stops[i + 1], _crawls ? step : pose.Along);
    if (_crawls) _piece.Figure.Rotation = new Vector3(0f, Mathf.Sin(step * Mathf.Tau) * 0.12f, 0f);
    else if (Walks) {
      // Over a friend everybody has to jump. Whoever floats stays as high as they are.
      var leap = LeapsFrom(stops[i], stops[i + 1]);
      var over = stops[i].DistanceTo(stops[i + 1]) > OVER_A_FRIEND ? 4f * step * (1f - step) * leap : 0f;
      place.Y += Mathf.Max(pose.Height * (Gait.Floats ? 1f : leap), over) * Moves.HOP_HEIGHT;
      _piece.Figure.Rotation = pose.Turn;
      if (Gait.Spring > 0f) _piece.Figure.Scale = pose.Shape * PIECE_SIZE;
      if (Gait.IsHeavy) Stamp(way, stops[i].Lerp(stops[i + 1], pose.Along));
    }
    _piece.Root.Position = place;
    _piece.Pivot.Rotation = new Vector3(0f, Mathf.LerpAngle(i == 0 ? _journey.Yaw : ways[i - 1], ways[i], Mathf.Min(1f, step * 2.5f)), 0f);
    _journey.Now = (passed, place);
  }

  /// <summary>The ground notices every foot that comes down.</summary>
  private void Stamp(float way, Vector3 place) {
    if (Gait.Foot(way, Steps) is var foot && foot == _foot) return;
    _foot = foot;
    _effects.Puff(place, 3, 0.45f);
  }

  /// <summary>It stands as straight as before.</summary>
  public void Stand() {
    _piece.Figure.Rotation = Vector3.Zero;
    if (Walks && Gait.Spring > 0f) _piece.Figure.Scale = Vector3.One * PIECE_SIZE;
  }
}
