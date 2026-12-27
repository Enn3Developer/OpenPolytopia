using System.Text.RegularExpressions;

namespace ModelForge.Check;

/// <summary>Something that looks wrong and is meant to be like that.</summary>
/// <param name="Models">Which models: names, with a star for whatever differs between them.</param>
/// <param name="What">What is forgiven.</param>
/// <param name="Most">How much of it. If there is more, something else has gone wrong as well.</param>
/// <param name="Why">Whoever can't think of anything to write here has found a mistake.</param>
public sealed record Pardon(string Models, Flaw What, double Most, string Why) {
  /// <summary>The whole list. What isn't on it has to be right.</summary>
  public static readonly Pardon[] All = [
    // Things that hang in the air: how many.
    new("terrain/spores fx/pollen buildings/fungi_* buildings/mycelium buildings/clathrus_*", Flaw.Loose, 12, "spores and pollen fly"),
    new("buildings/algae", Flaw.Loose, 5, "leaves float on the water, each on its own"),
    new("buildings/*_temple_* buildings/sanctuary_*", Flaw.Loose, 10, "stones and rings that hover are what people come for"),
    new("fx/boosted fx/poisoned fx/spell fx/stealth fx/venom fx/wake fx/water_ball fx/lighthouse_beam", Flaw.Loose, 8, "air, water, light and magic"),
    new("resources/fish tokens/bucket tokens/sponge tokens/watering_can units/kickoo_special/rider", Flaw.Loose, 4, "drops"),
    new("units/puffer units/scuba", Flaw.Loose, 3, "bubbles"),
    new("units/boomchi units/exida units/fire_dragon units/mind_bender units/polytaur units/shaman units/siren", Flaw.Loose, 5, "sparks, poison, spells and music"),
    new("units/hoodrick_special/explorer", Flaw.Loose, 2, "coins that have fallen out of the sack"),
    new("markers/infiltrate", Flaw.Loose, 1, "the dagger waits above the city"),
    new("markers/pin_alert", Flaw.Loose, 1, "that's how one writes an exclamation mark"),
    new("occasions/gift", Flaw.Loose, 1, "straw: what's under it is a surprise"),
    new("occasions/fir_lights occasions/pumpkin_light", Flaw.Loose, 50, "the game puts them on the tree, and into the pumpkin"),
    new("occasions/fir_lights occasions/pumpkin_light", Flaw.Hovers, .8, "the same"),
    new("units/raychi units/cymanti_special/raychi", Flaw.Hovers, .08, "it glides"),
    new("units/tail units/cymanti_special/tail", Flaw.Hovers, .06, "the last ring is carried by the one before"),
    // Things that one can look into: how large the hole is across.
    new("terrain/shore terrain/shore_corner", Flaw.Hole, .25, "they lean on the land, which hides their back"),
    new("terrain/way_arm* terrain/way_end*", Flaw.Hole, .010, "they end under the middle of the road"),
    new("table/tray_edge medals/shelf", Flaw.Hole, .4, "cut from the bolt: a corner or an end goes on both sides"),
    new("markers/dial", Flaw.Hole, .25, "its shader shows both sides"),
    new("fx/bell_light fx/lighthouse_beam", Flaw.Hole, 1, "light has no other side"),
    new("fx/boosted", Flaw.Hole, .2, "the ring lies on the ground, and nobody sees it from below"),
    // The rest.
    new("fx/cotton", Flaw.Seam, 1, "the wind is supposed to pull it apart"),
    new("occasions/candy_cane", Flaw.Shade, .012, "more stripes than room where it bends"),
  ];

  private readonly Regex _models = new($"^({string.Join('|', Models.Split(' ').Select(name => Regex.Escape(name).Replace(@"\*", ".*")))})$");

  public bool IsFor(string path) => _models.IsMatch(path);
  public bool Covers(string path, Finding finding) => finding.What == What && finding.Much <= Most && IsFor(path);
}
