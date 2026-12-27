namespace OpenPolytopia.Common;

/// <summary>
/// What some tribes are like, besides having units, buildings and technologies of their own. The rules ask these questions and never who
/// somebody is, so this is all there is to read, or to write, about a tribe that isn't like the others.
/// </summary>
public static class TribeCustoms {
  /// <summary>
  /// Whatever they own freezes. They have no land of their own: around their capital it looks like that of whoever lives closest, below the
  /// ice, and when somebody takes it from them there is nobody left to keep it frozen.
  /// </summary>
  public static bool BringsFrost(this TribeType tribe) => tribe == TribeType.Polaris;

  /// <summary>Ice takes them further than any road, once they know how.</summary>
  public static bool Glides(this TribeType tribe) => tribe == TribeType.Polaris;

  /// <summary>
  /// They are half fish. Their land is under water and they know their way around there, they build on the sea, and what is sunken was
  /// theirs before.
  /// </summary>
  public static bool LivesInWater(this TribeType tribe) => tribe == TribeType.Aquarion;

  /// <summary>Fungi grow where the others have farms, and neither those nor algae do them any harm.</summary>
  public static bool GrowsFungi(this TribeType tribe) => tribe == TribeType.Cymanti;

  /// <summary>Magic calls to them from the ruins, and nobody hurts an animal or a tree.</summary>
  public static bool FeelsMagic(this TribeType tribe) => tribe == TribeType.Elyrion;
}
