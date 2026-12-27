namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>What there is on a board, for tests that look closely.</summary>
internal static class BoardKit {
  /// <summary>Everything that some batches draw: the model, the paint, whether it has a shadow, and where it is. In no special order.</summary>
  public static List<string> Drawn(params ModelBatcher[] batches) => [.. batches.SelectMany(batcher => batcher.Copies)
    .Select(copy => $"{copy.Mesh.ResourcePath} {copy.Material.ResourcePath} {copy.HasShadow} {string.Join(' ', copy.Data.Select(number => number.ToString("0.000", CultureInfo.InvariantCulture)))}")
    .Order(StringComparer.Ordinal)];

  /// <summary>Everything that stays where it is, everything that moves, and all of it.</summary>
  public static List<string> Still(this BoardRenderer board) => Drawn(board.Placer.Scenery);
  public static List<string> Moving(this BoardRenderer board) => Drawn(board.Placer.Moving);
  public static List<string> All(this BoardRenderer board) => Drawn(board.Placer.Scenery, board.Placer.Moving);

  public static int Count(this IEnumerable<string> drawn, string model) => drawn.Count(line => line.Contains(model, StringComparison.Ordinal));

  /// <summary>Counts how often something is heard from a board.</summary>
  public static List<float> Listen(this BoardRenderer board, Noise noise) {
    List<float> heard = [];
    board.Heard += (what, value) => { if (what == noise) heard.Add(value); };
    return heard;
  }
}
