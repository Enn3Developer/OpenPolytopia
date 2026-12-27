using System.Numerics;

namespace ModelForge.Check;

/// <summary>
/// The roads of a tile, coming from all sides. They go through below whatever stands there, so a floor that is too low has cobbles in it, and nobody
/// notices as long as one only looks at the building.
/// </summary>
public sealed class Roads {
  /// <summary>Where no road ever gets: buildings in the water or on a mountain, and parts of others.</summary>
  private static readonly string[] _remote = [
    "algae", "aqua_farm", "atoll", "ice_temple_", "ocean_temple_", "outpost", "port", "water_temple_", "mine", "mountain_temple_", "embassy", "lighthouse_", "windmill_sails",
  ];

  /// <summary>If a floor were that close above a road, the graphics card would take both for one, and it would flicker.</summary>
  private const float HAIR = .0003f;

  /// <summary>One way to put a building on top of roads.</summary>
  /// <param name="Text">What they are, and when they lie there like that.</param>
  /// <param name="Points">Three corners for every triangle, seen from the building: it stays where it is, and they are larger instead.</param>
  /// <param name="Top">How high they are.</param>
  public readonly record struct Bed(string Text, Vector3[] Points, float Top);

  private readonly Bed[] _land, _village, _city;

  private Roads(Func<string, Carving> read) {
    // As the game does it: a building makes room when somebody stands on its tile, and in front of houses there is no hub.
    _land = Lay(read, true, (0, .96f), (-.15f, .72f));
    _village = Lay(read, false, (0, .96f), (-.10f, .80f));
    _city = Lay(read, false, (0, 1));
  }

  /// <summary>The roads in a folder with models, or nothing if they aren't there, or nobody can read them.</summary>
  public static Roads? In(string folder) {
    try {
      return new Roads(path => Inspection.Read(folder, path));
    }
    catch (Exception e) when (e is IOException || Inspection.IsAboutTheFile(e)) {
      return null;
    }
  }

  /// <summary>All the ways in which roads can lie below a model. Below most models there are none.</summary>
  public IReadOnlyList<Bed> Below(string path) => path switch {
    "cities/plaza" => _city,
    "buildings/village" => _village,
    _ when path.StartsWith("buildings/", StringComparison.Ordinal) && !_remote.Any(path["buildings/".Length..].StartsWith) => _land,
    _ => [],
  };

  private static Bed[] Lay(Func<string, Carving> read, bool hub, params (float Aside, float Size)[] spots) => [..
    from paved in (string[])["", "_paved"]
    let pieces = Enumerable.Range(0, 8).Select(i => read($"terrain/way_arm{(i % 2 == 0 ? "" : "_diagonal")}{paved}").At(Matrix4x4.CreateRotationY(i * MathF.PI / 4))).ToList()
    let points = (hub ? pieces.Append(read($"terrain/way_hub{paved}")) : pieces).SelectMany(piece => piece.Points).ToList()
    from spot in spots
    let seen = points.Select(p => (p - new Vector3(spot.Aside, -HAIR, spot.Aside)) / spot.Size).ToArray()
    select new Bed($"a {(paved == "" ? "" : "paved ")}road{(spot.Aside < 0 ? ", when somebody stands next to it," : "")}", seen, seen.Max(p => p.Y)),
  ];
}
