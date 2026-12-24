using ModelForge.Kit;

namespace ModelForge.Models;

/// <summary>Everything the forge can carve.</summary>
public static class Catalog {
  public static IEnumerable<Model> All() => [
    .. Heads.All(),
    .. Units.All(),
    .. Trees.All(),
    .. Mountains.All(),
    .. Nature.All(),
    .. Buildings.All(),
    .. Monuments.All(),
    .. Cities.All(),
    .. Terrain.All(),
    .. Table.All(),
    .. TableParts.All(),
    .. Delivery.All(),
    .. Occasions.All(),
    .. Markers.All(),
    .. Tokens.All(),
    .. Faces.All(),
    .. Book.All(),
    .. Medals.All(),
    .. Wordmark.All(),
  ];
}
