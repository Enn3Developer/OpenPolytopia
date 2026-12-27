namespace ModelForge.Check;

/// <summary>What can be wrong with a model.</summary>
public enum Flaw {
  /// <summary>It can't be read, or there are numbers in it that aren't any.</summary>
  Broken,
  /// <summary>One sees the inside of it: a face is missing, or turned around.</summary>
  Hole,
  /// <summary>Two paints are in the same plane, and which one is in front changes with every move of the camera.</summary>
  Flicker,
  /// <summary>Parts of it touch nothing.</summary>
  Loose,
  /// <summary>It doesn't reach the ground.</summary>
  Hovers,
  /// <summary>Something goes all the way through the stand.</summary>
  Through,
  /// <summary>The road below it comes out of its floor.</summary>
  Road,
  /// <summary>The light on a face comes from behind it.</summary>
  Shade,
  /// <summary>A color that isn't on the palette, or lies between two of them.</summary>
  Paint,
  /// <summary>The wind moves one side of a seam, and not the other.</summary>
  Seam,
  /// <summary>The line of ink around it has gaps.</summary>
  Ink,
}

/// <summary>Something that is wrong with a model.</summary>
/// <param name="What">Which kind of thing.</param>
/// <param name="Much">How much of it, in whatever is counted for that kind: how large a hole is across, how many parts hang in the air.</param>
/// <param name="Text">All of it, for whoever has to find the place.</param>
public readonly record struct Finding(Flaw What, double Much, string Text);
