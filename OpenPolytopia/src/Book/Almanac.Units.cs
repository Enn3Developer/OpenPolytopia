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
    return new RuleEntry(IdOf(type), Chapter.Units, TechCatalog.TroopDisplayName(type), unit.Tribe is { } own ? $"{what} of {TechCatalog.TribeName(own)}" : what, TechCatalog.TroopStory(type)) {
      Measures = measures,
      Keywords = $"{(ModelLibrary.IsNavalUnit(type) ? "boat ship sea water " : "")}{(unit.Super ? "giant super biggest " : "")}{(unit.Skills.HasSkill(Skill.Fly) ? "flying " : "")}troop soldier",
      Sections = [.. new List<Section?> {
        new("What it can do", [.. TechCatalog.SkillsOf(unit).Select(skill => new Fact(skill.Name, skill.Meaning))]),
        new("How to get one", [.. OriginsOf(type)]),
        Fights(type),
        Becomes(type),
        Owners(type),
      }.OfType<Section>()],
    };
  }

  /// <summary>All the ways a unit comes to the board.</summary>
  private IEnumerable<Passage> OriginsOf(TroopType type) {
    var unit = Troops[type];
    var needs = unit.RequiredTech is { } tech ? ToTech(tech, unit.Tribe) : (Link?)null;
    if (unit.Cost > 0) {
      var who = unit.Skills.HasSkill(Skill.Water) ? "Cities by the water train it" : "Cities train it";
      yield return new Words($"{who} for {unit.Cost}★{(needs == null ? ", and there is nothing to learn first." : ", after learning this:")}");
      if (needs is { } first) yield return new Cards([first]);
    }
    if (unit.UpgradeCost > 0) {
      yield return new Words($"A Raft in your own waters becomes one for {unit.UpgradeCost}★, after learning this:");
      yield return new Cards([.. new Link?[] { needs, new Link(IdOf(TroopType.Raft), "What it was before") }.OfType<Link>()]);
    }
    if (_tribeTypes.Any(tribe => Troops.VariantFor(tribe, TroopType.Giant) == type)) {
      yield return new Words("A city that reaches level 5 can give you one, and so can every level after that.");
      yield return new Cards([new Link(Lessons.GIFTS)]);
    }
    foreach (var young in _troopTypes.Where(other => Troops.IsRegistered(other) && Troops[other].GrowsInto == type)) {
      var tamed = Troops[young].Tribe == TribeType.Elyrion ? ", one less with Dragon Taming" : "";
      yield return new Words($"{Capital(A(TechCatalog.TroopDisplayName(young)))} becomes one after {Count(Troops[young].GrowthTurns, "turn")}{tamed}.");
      yield return new Cards([new Link(IdOf(young), "What it was before")]);
    }
    var passengers = _troopTypes.Where(other => Troops.IsRegistered(other) && Troops[other].BoardsAs == type).ToList();
    if (passengers.Count > 0) {
      yield return new Words($"{Capital(A(TechCatalog.TroopDisplayName(passengers[0])))} becomes one when it goes aboard in a port.");
      yield return new Cards([.. passengers.Select(passenger => new Link(IdOf(passenger), "On land"))]);
    }
    if (type == TroopType.Raft) {
      yield return new Words("Units that walk into a port of yours, or of a friend, go aboard one. It takes the rest of their turn.");
      yield return new Cards([new Link(IdOf(BuildingType.Port))]);
    }
    if (AgentsOf(type) is { Count: > 0 } agents) {
      yield return new Words("They come out of a revolt, as many as the level of the city, up to five.");
      yield return new Cards([.. agents.Select(agent => new Link(IdOf(agent), "Starts it"))]);
    }
    if (type == TroopType.Polytaur) {
      yield return new Words($"An animal in a forest of yours becomes one for {TileActions.CostOf(_table, TileActionKind.EnchantAnimal)}★, after learning this:");
      yield return new Cards([ToTech(TechIds.HUNTING, TribeType.Elyrion), new Link(IdOf(Land.Animal))]);
    }
    if (type == TroopType.Segment) {
      yield return new Words("One more every time that a Centipede takes an enemy down.");
      yield return new Cards([new Link(IdOf(TroopType.Centipede), "The head")]);
    }
  }

  /// <summary>Who starts the revolts that a unit comes out of. The agents that fly leave eggs, the others wake up the people.</summary>
  private List<TroopType> AgentsOf(TroopType rebel) => rebel is not (TroopType.Dagger or TroopType.Pirate or TroopType.InsectEgg) ? [] :
    [.. _troopTypes.Where(type => Troops.IsRegistered(type) && Troops[type].Skills.HasSkill(Skill.Infiltrate) && Troops[type].Skills.HasSkill(Skill.Fly) == (rebel == TroopType.InsectEgg))];

  private Section? Fights(TroopType type) {
    var unit = Troops[type];
    if (unit.Range == 0 || (unit.Attack <= 0f && !unit.Skills.HasSkill(Skill.Convert))) return null;
    var (good, bad) = _duels.Of(type);
    static List<Link> Meet(List<TroopType> others) => [.. others.Take(Versus.MOST).Select(other => new Link(IdOf(other)))];
    return good.Count + bad.Count == 0 ? null : new Section("One against one", new Versus(Meet(good), Meet(bad)));
  }

  /// <summary>What a unit can turn into.</summary>
  private Section? Becomes(TroopType type) {
    var unit = Troops[type];
    var next = new List<Link>();
    if (unit.GrowsInto is { } grown) next.Add(new Link(IdOf(grown), $"After {Count(unit.GrowthTurns, "turn")}"));
    if (unit.BoardsAs is { } ship) next.Add(new Link(IdOf(ship), "On board"));
    if (type == TroopType.Raft) next.AddRange(_troopTypes.Where(other => Troops.IsRegistered(other) && Troops[other].UpgradeCost > 0).Select(other => new Link(IdOf(other), $"For {Troops[other].UpgradeCost}★")));
    if (unit.Skills.HasSkill(Skill.Infiltrate)) next.AddRange(_troopTypes.Where(rebel => AgentsOf(rebel).Contains(type)).Select(rebel => new Link(IdOf(rebel), "After a revolt")));
    if (unit.Skills.HasSkill(Skill.Eat)) next.Add(new Link(IdOf(TroopType.Segment), "After a meal"));
    return next.Count == 0 ? null : new Section("What comes after", new Cards(next));
  }

  /// <summary>Who has it, or what the others have instead of it.</summary>
  private Section? Owners(TroopType type) {
    var unit = Troops[type];
    if (unit.Tribe is { } own) {
      List<Link> cards = [new(IdOf(own), "The only ones")];
      if (unit.Replaces is { } common) cards.Add(new Link(IdOf(common), "What the others have"));
      return new Section("Who has it", new Cards(cards));
    }
    var others = _tribeTypes.Select(tribe => (Tribe: tribe, Own: Troops.VariantFor(tribe, type))).Where(variant => variant.Own != type).ToList();
    if (others.Count > 0) return new Section("What others have instead", new Cards([.. others.Select(variant => new Link(IdOf(variant.Own), TechCatalog.TribeName(variant.Tribe)))]));
    return IsShip(type) && Buildings[BuildingType.Port]?.NotFor is { Length: > 0 } landlubbers
      ? new Section("Who has it", new Words($"Everybody who builds ports: not {List([.. landlubbers.Select(TechCatalog.TribeName)])}."))
      : null;
  }

  private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
