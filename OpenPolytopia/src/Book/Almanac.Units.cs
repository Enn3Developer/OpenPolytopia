namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>The chapter of the units: what they do, where they come from, who they should keep away from.</summary>
internal sealed partial class Almanac {
  private readonly Duels _duels = new();

  /// <summary>Units that everybody can have, on land and at sea, then the ones of a single tribe.</summary>
  public IEnumerable<TroopType> UnitsOf(TribeType? tribe) => _troopTypes.Where(type => Troops.IsRegistered(type) && Troops[type].Tribe == tribe);

  private bool IsShip(TroopType type) => Troops[type].Skills.HasSkill(Skill.Carry);

  private IEnumerable<RuleEntry> WriteUnits() =>
    UnitsOf(null).OrderBy(IsShip).Concat(_tribeTypes.SelectMany(tribe => UnitsOf(tribe))).Select(Write);

  private RuleEntry Write(TroopType type) {
    var unit = Troops[type];
    var what = unit.Super ? "Super unit" : IsShip(type) ? "Ship" : "Unit";
    var price = unit.Cost > 0 ? unit.Cost : unit.UpgradeCost;
    List<Measure> measures = [
      new("heart", "Health", $"{unit.MaxHp}"), new("sword", "Attack", TechCatalog.Number(unit.Attack)), new("shield", "Defense", TechCatalog.Number(unit.Defense)),
      new("boot", "Moves", $"{unit.Movement}"), new("bow", "Range", $"{unit.Range}"),
    ];
    if (price > 0) measures.Insert(0, new Measure("coin", "Price", $"{price}"));
    var (origin, relatives) = OriginOf(type);
    relatives.AddRange(FutureOf(type));
    return new RuleEntry(IdOf(type), Chapter.Units, TechCatalog.TroopDisplayName(type), unit.Tribe is { } own ? $"{what} of {TechCatalog.TribeName(own)}" : what, TechCatalog.TroopStory(type)) {
      Measures = measures,
      Keywords = $"{(ModelLibrary.IsNavalUnit(type) ? "boat ship sea water " : "")}{(unit.Super ? "giant super biggest " : "")}{(unit.Skills.HasSkill(Skill.Fly) ? "flying " : "")}troop soldier",
      Sections = [.. new List<Section?> {
        new("What it can do", [.. TechCatalog.SkillsOf(unit).Select(skill => new Fact(skill.Name, skill.Meaning))]),
        new("How to get one", relatives.Count > 0 ? [new Words(origin), new Cards(relatives)] : [new Words(origin)]),
        Fights(type),
        Owners(type),
      }.OfType<Section>()],
    };
  }

  /// <summary>How a unit comes to the board, in words, and what to read to know more about it.</summary>
  private (string Words, List<Link> Links) OriginOf(TroopType type) {
    var unit = Troops[type];
    var needs = unit.RequiredTech is { } tech ? ToTech(tech, unit.Tribe) : (Link?)null;
    var lesson = needs is { } first ? $", once you know {TechCatalog.TechDisplayName(first.Id.Split('/')[1])}" : ", and there is nothing to learn first";
    List<Link> links = needs is { } known ? [known] : [];
    TroopType? Which(Func<Troop, bool> does) => _troopTypes.Where(other => Troops.IsRegistered(other) && does(Troops[other])).Cast<TroopType?>().FirstOrDefault();
    string One(TroopType other) => Capital(A(TechCatalog.TroopDisplayName(other)));

    if (unit.Cost > 0) return ($"{(unit.Skills.HasSkill(Skill.Water) ? "Cities by the water train it" : "Cities train it")} for {unit.Cost}✪{lesson}.", links);
    if (unit.UpgradeCost > 0) return ($"A Raft in your own waters becomes one for {unit.UpgradeCost}✪{lesson}.", [.. links, new Link(IdOf(TroopType.Raft), "What it was before")]);
    if (_tribeTypes.Any(tribe => Troops.VariantFor(tribe, TroopType.Giant) == type)) return ("A city that reaches level 5 can give you one, and so can every level after that.", [new Link(Lessons.GIFTS)]);
    if (Which(other => other.GrowsInto == type) is { } young) {
      return ($"{One(young)} becomes one after {Count(Troops[young].GrowthTurns, "turn")}.", [new Link(IdOf(young), "What it was before")]);
    }
    var agents = AgentsOf(type).Select(agent => new Link(IdOf(agent), "Starts a revolt")).Take(1).ToList();
    if (Which(other => other.BoardsAs == type) is { } passenger)
      return ($"{One(passenger)} becomes one when it goes aboard in a port.", [new Link(IdOf(passenger), "On land"), .. agents]);
    if (agents.Count > 0) return ("They come out of a revolt, as many as the level of the city, up to five.", agents);
    return type switch {
      TroopType.Raft => ("Units that walk into a port of yours, or of a friend, go aboard one. It takes the rest of their turn.", [new Link(IdOf(BuildingType.Port))]),
      TroopType.Polytaur => ($"An animal in a forest of yours becomes one for {TileActions.CostOf(_table, TileActionKind.EnchantAnimal)}✪, once you know Forest Magic.", [ToTech(TechIds.HUNTING, TribeType.Elyrion), new Link(IdOf(Land.Animal))]),
      TroopType.Segment => ("One more every time that a Centipede takes an enemy down.", [new Link(IdOf(TroopType.Centipede), "The head")]),
      _ => throw new InvalidOperationException($"nobody knows where a {type} comes from"),
    };
  }

  /// <summary>Who starts the revolts that a unit comes out of: the agents that fly leave eggs, the ones that swim call their own people, the others wake up whoever lives there.</summary>
  private List<TroopType> AgentsOf(TroopType rebel) {
    Skill? way = rebel switch { TroopType.InsectEgg => Skill.Fly, TroopType.MermaidDagger => Skill.Amphibious, _ => null };
    if (way == null && rebel is not (TroopType.Dagger or TroopType.Pirate)) return [];
    return [.. _troopTypes.Where(type => Troops.IsRegistered(type) && !IsShip(type) && Troops[type].Skills is var skills && skills.HasSkill(Skill.Infiltrate) &&
      (way is { } own ? skills.HasSkill(own) : !skills.HasSkill(Skill.Fly) && !skills.HasSkill(Skill.Amphibious)))];
  }

  private Section? Fights(TroopType type) {
    var unit = Troops[type];
    if (unit.Range == 0 || (unit.Attack <= 0f && !unit.Skills.HasSkill(Skill.Convert))) return null;
    var (good, bad) = _duels.Of(type);
    static List<Link> Meet(List<TroopType> others) => [.. others.Take(Versus.MOST).Select(other => new Link(IdOf(other)))];
    return good.Count + bad.Count == 0 ? null : new Section("One against one", new Versus(Meet(good), Meet(bad)));
  }

  /// <summary>What a unit can turn into.</summary>
  private IEnumerable<Link> FutureOf(TroopType type) {
    var unit = Troops[type];
    if (unit.GrowsInto is { } grown) yield return new Link(IdOf(grown), $"After {Count(unit.GrowthTurns, "turn")}");
    if (unit.BoardsAs is { } ship) yield return new Link(IdOf(ship), "On board");
    if (unit.Skills.HasSkill(Skill.Eat)) yield return new Link(IdOf(TroopType.Segment), "After a meal");
    foreach (var other in _troopTypes) {
      if (!Troops.IsRegistered(other)) continue;
      if (type == TroopType.Raft && Troops[other].UpgradeCost > 0) yield return new Link(IdOf(other), $"For {Troops[other].UpgradeCost}✪");
      if (unit.Skills.HasSkill(Skill.Infiltrate) && AgentsOf(other).Exists(agent => agent == type || Troops[agent].BoardsAs == type)) yield return new Link(IdOf(other), "After a revolt");
    }
  }

  /// <summary>Who has it, or what the others have instead of it.</summary>
  private Section? Owners(TroopType type) {
    var unit = Troops[type];
    if (unit.Tribe is { } own) {
      List<Link> cards = [new(IdOf(own), "The only ones")];
      if (unit.Replaces is { } common) cards.Add(new Link(IdOf(common), "For the others"));
      return new Section("Who has it", new Cards(cards)) { Aside = true };
    }
    var others = _tribeTypes.Select(tribe => (Tribe: tribe, Own: Troops.VariantFor(tribe, type))).Where(variant => variant.Own != type).ToList();
    if (others.Count > 0) return new Section("What others have instead", new Cards([.. others.Select(variant => new Link(IdOf(variant.Own), TechCatalog.TribeName(variant.Tribe)))])) { Aside = true };
    return IsShip(type) && Buildings[BuildingType.Port]?.NotFor is { Length: > 0 } landlubbers
      ? new Section("Who has it", new Words($"Whoever builds ports: not {string.Join(", not ", landlubbers.Select(TechCatalog.TribeName))}.")) { Aside = true }
      : null;
  }

  private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
