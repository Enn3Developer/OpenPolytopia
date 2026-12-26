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
    .. Workshops.All(),
    .. Temples.All(),
    .. Rarities.All(),
    .. Monuments.All(),
    .. Lighthouse.All(),
    .. Bellflowers.All(),
    .. Smoke.All(),
    .. Site.All(),
    .. Cities.All(),
    .. Special.Editions.All(),
    .. Terrain.All(),
    .. Ways.All(),
    .. Table.All(),
    .. TableParts.All(),
    .. Delivery.All(),
    .. Occasions.All(),
    .. Markers.All(),
    .. Cover.All(),
    .. Tokens.All(),
    .. Faces.All(),
    .. Book.All(),
    .. Medals.All(),
    .. Crests.All(),
    .. PaintShop.All(),
    .. Boxes.All(),
    .. Gramophone.All(),
    .. Cat.All(),
    .. Drinks.All(),
    .. Plants.All(),
    .. Wordmark.All(),
  ];
}
