namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A medal and its ribbon, as models on a stage: every piece follows what the <see cref="Dangle"/> does.</summary>
internal sealed class HangingMedal {
  /// <summary>From the ring at the end of a ribbon to the middle of a medal.</summary>
  private const float ARM = 0.25f;
  /// <summary>The end of the ribbon goes to a point: how far above the ring it begins, and how much of it is under what comes before.</summary>
  private const float POINT = 0.102f, HEM = 0.012f;
  /// <summary>The longer the ribbon, the longer it swings.</summary>
  private const float LAZY = 0.95f;
  /// <summary>With a bar on top: where the ribbon begins, and how much of it there is before the point.</summary>
  private const float BAR = 0.056f, SHORT = 0.034f;
  /// <summary>The pieces of a long ribbon go a little over each other, or one could see through where it bends.</summary>
  private const float SEAM = 0.022f;
  /// <summary>From the hook to the ring, for a medal with a bar.</summary>
  public const float SHORTEST = BAR + SHORT + POINT - HEM;

  private readonly List<Node3D> _straps = [];
  private readonly Node3D? _bar;
  private readonly Node3D _tip, _body;

  public MedalSheet Sheet { get; }
  public Dangle Dangle { get; }
  /// <summary>Everything it's made of.</summary>
  public IEnumerable<Node3D> Parts => [.. _straps, _tip, _body, .. _bar != null ? (Node3D[])[_bar] : []];

  /// <param name="sheet">Which medal.</param>
  /// <param name="bring">Puts a model on the stage.</param>
  /// <param name="ribbon">How long the ribbon is; 0 for a short one with a bar on top, to hang on a peg.</param>
  /// <param name="pieces">In how many pieces it bends.</param>
  public HangingMedal(MedalSheet sheet, Func<string, Color, Node3D> bring, float ribbon = 0f, int pieces = 1) {
    Sheet = sheet;
    Dangle = ribbon > 0f ? new Dangle(pieces, ribbon, ARM, LAZY) : new Dangle(pieces, SHORTEST, ARM);
    if (ribbon <= 0f) _bar = bring("medals/bar", Colors.White);
    for (var i = 0; i < pieces; i++) _straps.Add(bring($"medals/strap_{sheet.Ribbon}", sheet.Color));
    _tip = bring($"medals/tip_{sheet.Ribbon}", sheet.Color);
    _body = bring(sheet.Model, Colors.White);
  }

  /// <param name="wall">The plane it hangs in front of: X to the right, Y up, Z towards who is looking.</param>
  /// <param name="closer">How far it is from there.</param>
  public void Place(Transform3D wall, float closer = 0f) {
    Transform3D At(Vector2 point, float lean, float turn) =>
      wall * new Transform3D(new Basis(Vector3.Back, lean) * new Basis(Vector3.Up, Mathf.DegToRad(turn)), new Vector3(point.X, point.Y, closer));

    var pieces = Dangle.Pieces;
    if (_bar != null) _bar.Transform = At(Dangle.Hook, Dangle.Lean(0), 0f);
    for (var i = 0; i < pieces; i++) {
      // The ribbon turns with what hangs from it: a little more in every piece.
      var (lean, turn) = (Dangle.Lean(i), Dangle.Turn * (i + 1) / pieces);
      var (from, to) = (i == 0 && _bar != null ? BAR : 0f, Dangle.LengthOf(i) - (i == pieces - 1 ? POINT - HEM : 0f));
      if (pieces > 1) (from, to) = (from - SEAM, i == pieces - 1 ? to : to + SEAM);
      var start = Dangle.Knot(i) + ((Dangle.Knot(i + 1) - Dangle.Knot(i)) * (from / Dangle.LengthOf(i)));
      _straps[i].Transform = At(start, lean, turn) * new Transform3D(Basis.FromScale(new Vector3(1f, to - from, 1f)), Vector3.Zero);
    }
    _tip.Transform = At(Dangle.Ring, Dangle.Lean(pieces - 1), Dangle.Turn);
    _body.Transform = At(Dangle.Ring, Dangle.Lean(pieces), Dangle.Turn);
  }

  public void Remove() {
    foreach (var part in Parts) part.QueueFree();
  }
}
