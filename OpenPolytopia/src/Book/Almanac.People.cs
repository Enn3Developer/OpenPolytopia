namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>The chapters of what tribes know and of who they are.</summary>
internal sealed partial class Almanac {
  private static readonly uint[] _towns = [1, 2, 4, 8];

  // Technologies --------------------------------------------------------------------------------------------------------

  /// <summary>The five technologies of a branch, from the first one down, as a tribe knows them.</summary>
  public IReadOnlyList<string> Branch(BranchType branch, TribeType? tribe = null) => TreeOf(tribe)[branch];

  /// <summary>The ones that only a tribe learns, each with the one that it takes the place of.</summary>
  public IEnumerable<(string Id, string Replaces)> OwnTechs(TribeType tribe) => (_tribes[tribe]?.TechOverrides ?? []).Select(own => (own.Id, own.Replaces));

  private IEnumerable<RuleEntry> WriteTechs() =>
    _branchTypes.SelectMany(branch => Branch(branch).Select(tech => Write(tech, null))).Concat(_tribeTypes.SelectMany(tribe => OwnTechs(tribe).Select(own => Write(own.Id, tribe, own.Replaces))));

  private RuleEntry Write(string tech, TribeType? tribe, string? replaces = null) {
    var tree = TreeOf(tribe);
    var branch = _branchTypes.First(type => tree[type].Contains(tech));
    var slot = tree[branch].ToList().IndexOf(tech);
    var step = SubTreeTech.TierOf(slot) switch { 0 => "first", 1 => "second", _ => "third" };
    var gifts = TechCatalog.GiftsOf(tech, tribe ?? TribeType.Imperius, tree, Buildings, Troops);

    var given = new List<Passage>();
    List<Link> pieces = [.. gifts.Units.Select(unit => new Link(IdOf(unit.Type), $"{unit.Cost}★")), .. gifts.Works.Select(work => new Link(IdOf(work.Type), $"{work.Building.Cost}★"))];
    if (pieces.Count > 0) given.Add(new Cards(pieces));
    foreach (var gift in gifts.Words) given.Add(new Words(gift + "."));
    if (given.Count == 0) given.Add(new Words("Nothing by itself: it opens the way to what comes next."));

    var way = new List<Link>();
    if (SubTreeTech.ParentOf(slot) is >= 0 and var parent) way.Add(new Link(IdOfTech(tree[branch][parent]), "Comes first"));
    for (var next = 1; next < SubTreeTech.MAX_NODES; next++) {
      if (SubTreeTech.ParentOf(next) == slot) way.Add(new Link(IdOfTech(tree[branch][next]), "Comes after"));
    }

    var wonders = Wonders.Where(work => NeedOf(Buildings[work]!.Wonder) == (replaces ?? tech)).Select(work => new Link(IdOf(work), "Has to be earned")).ToList();
    var starters = _tribeTypes.Where(type => _tribes[type] is not null && FirstTechOf(type) == tech).ToList();
    var twins = _tribeTypes.SelectMany(type => OwnTechs(type).Where(own => own.Replaces == tech).Select(own => new Link(IdOfTech(own.Id), TechCatalog.TribeName(type)))).ToList();
    return new RuleEntry(IdOfTech(tech), Chapter.Tech, TechCatalog.TechDisplayName(tech), tribe is { } student ? $"Technology of {TechCatalog.TribeName(student)}" : $"Technology, {step} step", TechCatalog.TechStory(tech)) {
      Measures = [.. _towns.Select(cities => new Measure("coin", cities == 1 ? "1 city" : $"{cities} cities", $"{PriceOf(tech, tribe, cities)}"))],
      Keywords = "tech research learn",
      Sections = [.. new List<Section?> {
        new("What it gives", [.. given]),
        wonders.Count == 0 ? null : new Section("Which monument it opens", new Cards(wonders)),
        new("Where it is", new Cards(way)),
        starters.Count == 0 ? null : new Section("Who knows it already", new Cards([.. starters.Select(type => new Link(IdOf(type), "From the start"))])),
        twins.Count == 0 ? null : new Section("What others learn instead", new Cards(twins)) { Aside = true },
        tribe is not { } own ? null : new Section("Who learns it", new Cards([new Link(IdOf(own), "The only ones"), new Link(IdOfTech(replaces!), "For the others")])) { Aside = true },
      }.OfType<Section>()],
    };
  }

  /// <summary>What a tribe knows before the first turn, by the name it has there. Null for who knows nothing.</summary>
  private string? FirstTechOf(TribeType type) =>
    _tribes[type]!.StartingBranch is { } branch ? TreeOf(type).Resolve(_tribes[type]!.StartingTech ?? _table.TechTreeDefinition[branch][0]) : null;

  // Tribes ----------------------------------------------------------------------------------------------------------------

  private IEnumerable<RuleEntry> WriteTribes() => _tribeTypes.Where(tribe => _tribes[tribe] is not null).Select(Write);

  private RuleEntry Write(TribeType type) {
    var tribe = _tribes[type]!;
    var units = UnitsOf(type).Select(unit => new Link(IdOf(unit))).ToList();
    List<Link> works = [.. OwnWorks.Concat(Wonders).Where(work => Buildings[work]!.Tribe == type).Select(work => new Link(IdOf(work)))];
    var missing = _buildingTypes.Where(work => Buildings[work] is { Wonder: Wonder.None } building && building.NotFor?.Contains(type) == true).Select(work => TechCatalog.BuildingDisplayName(work).ToLowerInvariant()).ToList();
    // Some know something already, some have a head start, and some have only somebody to begin with.
    var start = new List<Link> { new(IdOf(tribe.StartingUnit), "In the capital", type) };
    if (FirstTechOf(type) is { } first) start.Insert(0, new Link(IdOfTech(first), "Learned already"));
    else if (tribe.StartingLevel > 1) start.Insert(0, new Link(IdOf(Land.City), $"Level {tribe.StartingLevel}", type));
    var absence = missing.Count == 0 ? null : new Words($"They have no use for {(missing.Count > 1 ? $"{string.Join(", ", missing.Take(missing.Count - 1).Select(Plural))} or {Plural(missing[^1])}" : Plural(missing[0]))}.");
    return new RuleEntry(IdOf(type), Chapter.Tribes, TechCatalog.TribeName(type), units.Count > 0 ? "Special tribe" : "Tribe", TechCatalog.TribeStory(type) + ".") {
      Keywords = "people nation",
      Sections = [.. new List<Section?> {
        new($"They start with {tribe.StartingStars}★ and", new Cards(start)) { Aside = true },
        new("Their land", [.. LandOf(tribe)]) { Aside = units.Count > 0 },
        units.Count > 0 ? new Section("Their own units", new Cards(units, Small: true))
          : new Section("How to recognize it", new Cards([.. ((Land[])[Land.Field, Land.Forest, Land.Mountain, Land.Fruit, Land.Crop, Land.Animal, Land.Ore, Land.City]).Select(land => new Link(IdOf(land), Of: type))], Small: true)),
        units.Count > 0 ? null : new Section("Their units", new Words("The same that everybody has. It's the land, and where they begin, that make the difference.")),
        works.Count > 0 ? new Section("Their own buildings", [.. new Passage?[] { new Cards(works, Small: true), absence }.OfType<Passage>()]) : null,
      }.OfType<Section>()],
    };
  }

  private static string Plural(string name) => name switch { "hunt animal" => "hunting", _ when name.EndsWith('s') => name, _ => name + "s" };

  private static IEnumerable<Passage> LandOf(Tribe tribe) {
    (string Name, float Rate)[] rates = [
      ("forests", tribe.TerrainRate.ForestRate), ("mountains", tribe.TerrainRate.MountainRate), ("water", tribe.TerrainRate.WaterRate),
      ("fruit", tribe.SpawnRate.FruitRate), ("crops", tribe.SpawnRate.CropRate), ("animals", tribe.SpawnRate.AnimalRate), ("ore", tribe.SpawnRate.MineralRate), ("fish", tribe.SpawnRate.FishRate),
    ];
    var (more, less) = (rates.Where(rate => rate.Rate >= PLENTY).Select(rate => rate.Name).ToList(), rates.Where(rate => rate.Rate <= SCARCE).Select(rate => rate.Name).ToList());
    if (more.Count > 0) yield return new Fact("A lot of", List(more));
    if (less.Count > 0) yield return new Fact("Little", less.Count == 1 ? less[0] : $"{string.Join(", ", less.Take(less.Count - 1))} or {less[^1]}");
    if (more.Count + less.Count == 0) yield return new Words("A bit of everything, and not too much of anything.");
  }
}
