namespace ModelForge.Kit;

/// <summary>A piece of a special edition.</summary>
/// <param name="Unit">Which unit it is, as in the names of the files.</param>
/// <param name="Body">Carved like everybody else, with the front towards +Z.</param>
/// <param name="Neck">Where the head of the tribe goes; nothing when the piece has one of its own, or none at all.</param>
/// <param name="Size">How large that head is.</param>
public sealed record Figure(string Unit, Mesh Body, V3? Neck = null, double Size = 1) {
  /// <summary>Which way the head looks, in degrees: down, to its left, and with the ear to the shoulder.</summary>
  public V3 Look { get; init; } = V3.Zero;
}

/// <summary>
/// A special edition: the same tribe, out of the oldest story that it tells about itself. Carved out of the same wood and painted with the same
/// paint, with a body of its own for every unit that the tribe can have.
/// </summary>
public abstract class Edition(string tribe) {
  /// <summary>As in the names of the files.</summary>
  public string Tribe => tribe;

  public abstract Mesh Head();
  /// <summary>As large as the hall of the usual set, and a city has only one of them.</summary>
  public abstract Mesh Hall();
  public abstract Mesh House();
  /// <summary>Everybody who marches, rides, sails or flies for them, and whoever explores.</summary>
  public abstract IEnumerable<Figure> Cast();
}
