namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>
/// The pictures of the rulebook: the ones that the rest of the game uses for the small ones, and little scenes for the big
/// ones. The pieces belong to whoever is reading.
/// </summary>
internal sealed partial class PlateMaker(Almanac book, TribeType tribe, Color color) {
  /// <summary>Twice as large as they are on the page: screens can be very sharp.</summary>
  private static readonly Vector2I _film = new(880, 520);
  private const float PITCH = -34f;

  /// <summary>Somebody to fight against.</summary>
  private Color Rival => Mathf.Abs(color.H - TechCatalog.SeatColor(2).H) is < 0.09f or > 0.91f && color.S > 0.4f ? TechCatalog.SeatColor(1) : TechCatalog.SeatColor(2);
  /// <summary>Lessons are for everybody: where the reader has units of their own, they show the common ones.</summary>
  private TribeType Common => book.UnitsOf(tribe).Any() ? TribeType.Imperius : tribe;

  /// <summary>Who has a unit: its tribe, the reader, or anybody else if the reader has something else in its place, or no port to sail from.</summary>
  private TribeType OwnerOf(TroopType type) => book.Troops[type].Tribe ??
    (book.Troops.BelongsTo(tribe, type) && (!book.Troops[type].Skills.HasSkill(Skill.Carry) || book.Buildings[BuildingType.Port]!.IsFor(tribe)) ? tribe : TribeType.Imperius);
  private TribeType OwnerOf(BuildingType type) => book.Buildings[type]!.Tribe ?? (book.Buildings[type]!.IsFor(tribe) ? tribe : TribeType.Imperius);

  // Small ----------------------------------------------------------------------------------------------------------------

  /// <param name="id">What it is a picture of.</param>
  /// <param name="of">Whose version of it, if it isn't the one of the reader.</param>
  public Texture2D Small(string id, TribeType? of) => of is { } other ? new PlateMaker(book, other, color).Small(id) : Small(id);

  public Texture2D Small(string id) {
    var (shelf, name) = id.Split('/') is [var one, var two] ? (one, two) : ("", id);
    return shelf switch {
      "unit" => Enum.Parse<TroopType>(name) is var unit ? PortraitStudio.Unit(unit, OwnerOf(unit), color) : null!,
      "building" => Enum.Parse<BuildingType>(name) is var building ? Portraits.Building(building, OwnerOf(building), color) : null!,
      "tribe" => PortraitStudio.Head(Enum.Parse<TribeType>(name), color),
      "land" => Small(Enum.Parse<Land>(name)),
      "tech" => SmallTech(id, name),
      _ => PortraitStudio.Token(TokenOf(id)),
    };
  }

  private Texture2D Small(Land land) => land switch {
    Land.Field => Portraits.Terrain(TileKind.Field, tribe),
    Land.Forest => Portraits.Terrain(TileKind.Forest, tribe),
    Land.Mountain => Portraits.Terrain(TileKind.Mountain, tribe),
    Land.Water => Portraits.Terrain(TileKind.Water, tribe),
    Land.Ocean => PortraitStudio.Scene("sea/deep", models => new Diorama(models, tribe, color, "o").Finish()),
    Land.Fruit => Portraits.Building(BuildingType.Fruit, tribe, color),
    Land.Crop => PortraitStudio.Model("crops/" + ModelLibrary.TribeFile(tribe), color),
    Land.Animal => Portraits.Building(BuildingType.Hunting, tribe, color),
    Land.Ore => PortraitStudio.Model("ore/" + ModelLibrary.TribeFile(tribe), color, 45f),
    Land.Fish => PortraitStudio.Model("resources/fish", color),
    Land.Starfish => PortraitStudio.Model("resources/starfish", color),
    Land.Kelp => PortraitStudio.Model("resources/kelp", color),
    Land.Village => PortraitStudio.Model("buildings/village", color),
    Land.City => Portraits.City(tribe, color, 3, wall: false),
    Land.Ruin => PortraitStudio.Model("buildings/ruin", color),
    Land.Lighthouse => Portraits.Building(BuildingType.Lighthouse, tribe, color),
    Land.Fog => Portraits.Unexplored(),
    Land.Ice => PortraitStudio.Model("terrain/ice", color),
    Land.Flooded => PortraitStudio.Scene($"flooded/{tribe}", models => new Diorama(models, TribeType.Aquarion, color, "w").Put("ground/*", 0, 0, size: 1.4f).Finish()),
    Land.Spores => PortraitStudio.Scene($"spores/{tribe}", models => new Diorama(models, TribeType.Cymanti, color, ".").Put("terrain/spores", 0, 0, size: 1f).Finish()),
    _ => throw new ArgumentOutOfRangeException(nameof(land), land, null),
  };

  /// <summary>What it gives, as on its card; where there are more things, one that only its tribe has.</summary>
  private Texture2D SmallTech(string id, string tech) => tech switch {
    TechIds.CLIMBING => Portraits.Terrain(TileKind.Mountain, tribe),
    TechIds.FOREST_MAGIC => PortraitStudio.Unit(TroopType.Polytaur, TribeType.Elyrion, color),
    _ => GiftsOf(id).OrderByDescending(IsOfOneTribe).FirstOrDefault() is { } gift ? Small(gift) : Craft(tech),
  };

  private Texture2D Craft(string tech) =>
    StudentOf(tech) is { } student && book.TreeOf(student) is var tree ? Portraits.Craft(tree.OriginalOf(tech), student, color) : PortraitStudio.Token("book");

  /// <summary>The only tribe that learns a technology; null if everybody can.</summary>
  private TribeType? StudentOf(string tech) => Enum.GetValues<TribeType>().Cast<TribeType?>().FirstOrDefault(type => book.OwnTechs(type!.Value).Any(own => own.Id == tech));

  private bool IsOfOneTribe(string gift) => gift.Split('/') switch {
    ["unit", var name] => book.Troops[Enum.Parse<TroopType>(name)].Tribe != null,
    ["building", var name] => book.Buildings[Enum.Parse<BuildingType>(name)]!.Tribe != null,
    _ => false,
  };

  private IEnumerable<string> GiftsOf(string tech) => book[tech]?.Sections[0].Passages.OfType<Cards>().SelectMany(cards => cards.To).Select(link => link.Id) ?? [];

  /// <summary>The miniature of a lesson.</summary>
  public string TokenOf(string lesson) => lesson switch {
    Lessons.TURN => "hourglass",
    Lessons.MOVING => "boot",
    Lessons.FOG => "spyglass",
    Lessons.VILLAGES => "flag",
    Lessons.GROWING => "sapling",
    Lessons.GIFTS => "trophy",
    Lessons.LEARNING => "book",
    Lessons.TRAINING => "horn",
    Lessons.FIGHTING => "sword",
    Lessons.TRADE => "anchor",
    Lessons.PEACE => "bubble",
    Lessons.MONUMENTS => "medal",
    Lessons.WINNING => "crown",
    Lessons.TABLES => "stool",
    Lessons.HOME => "robot",
    Lessons.COMPANY => "face_laugh",
    Lessons.HOUSE => "door",
    Lessons.SET => "bucket",
    _ => "rulebook",
  };

  /// <summary>One of the gifts of a city, as <c>gift/2/0</c>.</summary>
  public Texture2D Figure(string picture) {
    var parts = picture.Split('/');
    var level = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
    return Portraits.Reward(level, parts[2] == "0" ? 0u : 1u, tribe, color, book.Troops.VariantFor(tribe, TroopType.Giant));
  }

  // Big ------------------------------------------------------------------------------------------------------------------------

  public Texture2D Big(RuleEntry entry) => PortraitStudio.Plate($"{entry.Id}/{tribe}/{color.ToHtml()}", models => Scene(models, entry), _film, PITCH);

  public Texture2D Cover() => PortraitStudio.Plate($"cover/{tribe}/{color.ToHtml()}", Everybody, _film, PITCH);
}
