namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;

/// <summary>Entries that stand together on the first pages of a chapter.</summary>
/// <param name="Title">What they have in common.</param>
/// <param name="Ids">Their names, in order.</param>
/// <param name="Root">The entry that opens the way to the others, which then come in pairs: a step and the next one.</param>
internal sealed record Shelf(string Title, IReadOnlyList<string> Ids, string? Root = null) {
  public IEnumerable<string> Leads => Root is { } root ? Ids.Prepend(root) : Ids;
}

/// <summary>Two pages that are open at the same time: either about one entry, or with many of them to choose from.</summary>
/// <param name="Id">The entry, or the chapter as <c>chapter/Units</c>.</param>
/// <param name="Chapter">Its chapter; none for the very first pages.</param>
internal sealed record Spread(string Id, Chapter? Chapter) {
  public RuleEntry? Entry { get; init; }
  public IReadOnlyList<Shelf> Left { get; init; } = [];
  public IReadOnlyList<Shelf> Right { get; init; } = [];

  public IEnumerable<string> Leads => Entry?.Leads ?? Left.Concat(Right).SelectMany(shelf => shelf.Leads);
}

/// <summary>The rulebook as it is bound: which pages come after which.</summary>
internal sealed class Spreads {
  public const string CONTENTS = "contents";

  private readonly List<Spread> _all = [new(CONTENTS, null)];
  private readonly Dictionary<string, int> _places = [];
  private readonly Dictionary<Chapter, int> _begins = [];

  private static Spreads? _shared;
  public static Spreads Shared => _shared ??= new Spreads(Almanac.Shared);

  public int Count => _all.Count;
  public Spread this[int place] => _all[place];

  public Spreads(Almanac book) {
    var lessons = book.In(Chapter.Rules).Select(entry => entry.Id).ToList();
    // The title of the chapter takes the room of one of them.
    var turn = (lessons.Count - 1) / 2;
    Begin(book, Chapter.Rules, ([new Shelf("", lessons[..turn])], [new Shelf("", lessons[turn..])]));

    Shelf Units(string title, IEnumerable<TroopType> types) => new(title, [.. types.Select(Almanac.IdOf)]);
    Shelf Works(string title, IEnumerable<BuildingType> types) => new(title, [.. types.Select(Almanac.IdOf)]);
    Shelf Lands(string title, params Land[] types) => new(title, [.. types.Select(Almanac.IdOf)]);
    Shelf Techs(string title, IEnumerable<string> ids) => new(title, [.. ids.Select(Almanac.IdOfTech)]);
    Shelf Tribes(string title, IEnumerable<TribeType> types) => new(title, [.. types.Select(Almanac.IdOf)]);
    Shelf Own(TribeType tribe) => Units($"Only {TechCatalog.TribeName(tribe)}", book.UnitsOf(tribe));

    bool IsShip(TroopType type) => book.Troops[type].Skills.HasSkill(Skill.Carry);
    Begin(book, Chapter.Units,
      ([Units("On land", book.UnitsOf(null).Where(type => !IsShip(type)))], [Units("At sea", book.UnitsOf(null).Where(IsShip)), Own(TribeType.Elyrion)]),
      ([Own(TribeType.Polaris), Own(TribeType.Aquarion)], [Own(TribeType.Cymanti)]));
    Begin(book, Chapter.Buildings,
      ([Works("For the city", book.Works), Works("Temples", book.Temples)], [Works("Monuments", book.Wonders), Works("Only for some tribes", book.OwnWorks)]));
    Begin(book, Chapter.Land,
      ([Lands("Land and sea", Land.Field, Land.Forest, Land.Mountain, Land.Water, Land.Ocean), Lands("What it gives", Land.Fruit, Land.Crop, Land.Animal, Land.Ore, Land.Fish, Land.Starfish, Land.Kelp)],
        [Lands("Places", Land.Village, Land.City, Land.Ruin, Land.Lighthouse, Land.Fog),
         new Shelf("What covers it", [Almanac.IdOf(Land.Ice), Almanac.IdOf(Land.Flooded), Almanac.IdOf(Land.Spores), Almanac.IdOf(BuildingType.Algae), Almanac.IdOf(BuildingType.Fungi)])]));

    Shelf Branch(BranchType branch) {
      var techs = book.Branch(branch);
      IEnumerable<string> After(int slot) => Enumerable.Range(0, techs.Count).Where(next => SubTreeTech.ParentOf(next) == slot).SelectMany(next => After(next).Prepend(techs[next]));
      return Techs(TechCatalog.TechDisplayName(techs[0]), After(0)) with { Root = Almanac.IdOfTech(techs[0]) };
    }
    Shelf OwnTechs(TribeType tribe) => Techs($"Only {TechCatalog.TribeName(tribe)}", book.OwnTechs(tribe).Select(own => own.Id));
    Begin(book, Chapter.Tech,
      ([Branch(BranchType.Climbing), Branch(BranchType.Fishing), Branch(BranchType.Hunting)], [Branch(BranchType.Riding), Branch(BranchType.Organization)]),
      ([OwnTechs(TribeType.Elyrion), OwnTechs(TribeType.Polaris)], [OwnTechs(TribeType.Aquarion), OwnTechs(TribeType.Cymanti)]));

    var tribes = book.In(Chapter.Tribes).Select(entry => System.Enum.Parse<TribeType>(entry.Id.Split('/')[1])).ToLookup(tribe => book.UnitsOf(tribe).Any());
    Begin(book, Chapter.Tribes, ([Tribes("With the units that everybody has", tribes[false])], [Tribes("With units of their own", tribes[true])]));
    for (var i = 0; i < _all.Count; i++) _places.TryAdd(_all[i].Id, i);
  }

  private void Begin(Almanac book, Chapter chapter, params (IReadOnlyList<Shelf> Left, IReadOnlyList<Shelf> Right)[] shelves) {
    _begins[chapter] = _all.Count;
    foreach (var (left, right) in shelves) _all.Add(new Spread(IdOf(chapter), chapter) { Left = left, Right = right });
    foreach (var entry in book.In(chapter)) _all.Add(new Spread(entry.Id, chapter) { Entry = entry });
  }

  public static string IdOf(Chapter chapter) => $"chapter/{chapter}";

  /// <summary>Where an entry or a chapter is, or the very first pages when nobody has written about it.</summary>
  public int PlaceOf(string id) => _places.GetValueOrDefault(id);
  public bool Has(string id) => _places.ContainsKey(id);
  /// <summary>The first pages of a chapter.</summary>
  public int BeginningOf(Chapter chapter) => _begins[chapter];
}
