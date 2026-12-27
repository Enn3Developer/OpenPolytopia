namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>The chapters of the buildings and of the land they stand on.</summary>
internal sealed partial class Almanac {
  /// <summary>Tribes with this many times as much of something as the others are known for it.</summary>
  private const float PLENTY = 1.5f, SCARCE = 0.6f;
  private const int MOST_TRIBES = 4;

  // Buildings --------------------------------------------------------------------------------------------------------

  private static bool IsWay(BuildingType type) => type is BuildingType.Road or BuildingType.Bridge;
  public bool IsMonument(BuildingType type) => Buildings[type] is { Wonder: not Wonder.None };
  /// <summary>What a market sells the work of.</summary>
  private bool IsWorkshop(BuildingType type) => Buildings[type]!.AdjacentTo != null;

  /// <summary>First what a city does with its land, then temples and monuments, then what only some tribes build.</summary>
  public IEnumerable<BuildingType> Works => _buildingTypes.Where(type => Buildings[type] is { Tribe: null, IsTemple: false, Wonder: Wonder.None });
  public IEnumerable<BuildingType> Temples => _buildingTypes.Where(type => Buildings[type] is { IsTemple: true, Tribe: null });
  public IEnumerable<BuildingType> Wonders => _buildingTypes.Where(IsMonument);
  public IEnumerable<BuildingType> OwnWorks => _buildingTypes.Where(type => Buildings[type] is { Tribe: not null, Wonder: Wonder.None }).OrderBy(type => Buildings[type]!.Tribe);
  /// <summary>Everybody has the same number of monuments to earn: a few tribes have one that takes the place of another.</summary>
  private static BuildingType? TwinOf(BuildingType monument) => monument switch { BuildingType.AltarOfPeace => BuildingType.CultOfCiru, BuildingType.CultOfCiru => BuildingType.AltarOfPeace, _ => null };

  private IEnumerable<RuleEntry> WriteBuildings() => Works.Concat(Temples).Concat(Wonders).Concat(OwnWorks).Select(Write);

  private RuleEntry Write(BuildingType type) {
    var building = Buildings[type]!;
    var kind = IsMonument(type) ? "Monument" : building.IsTemple ? "Temple" : building.ConsumesResource ? "Harvest" : IsWay(type) ? "Way" : "Building";
    var measures = new List<Measure> { new("coin", "Price", IsMonument(type) ? "Free" : $"{building.Cost}") };
    if (building.Population > 0) measures.Add(new Measure("meeple", "People", type == BuildingType.Fungi ? $"+{building.Population}–{building.Population * (Construction.FUNGI_LEVELS + 1)}" : $"+{building.Population}"));
    if (building.AdjacentPopulation > 0) measures.Add(new Measure("meeple", $"For each {BuildingWords.NameOf(building.AdjacentTo!.Value).ToLowerInvariant()}", $"+{building.AdjacentPopulation}"));
    if (building.IsTemple) measures.Add(new Measure("trophy", "Points", $"{Points.TEMPLE_LEVEL}+"));
    if (IsMonument(type)) measures.Add(new Measure("trophy", "Points", $"{Points.MONUMENT}"));

    return new RuleEntry(IdOf(type), Chapter.Buildings, BuildingWords.NameOf(type), building.Tribe is { } own ? $"{kind} of {TribeWords.NameOf(own)}" : kind, BuildingWords.StoryOf(type)) {
      Measures = measures,
      Keywords = $"{(IsMonument(type) ? "wonder points " : "")}{(building.IsTemple ? "points " : "")}{type switch {
        BuildingType.Port => "ship boat harbor sea",
        BuildingType.Market or BuildingType.IceBank or BuildingType.Clathrus or BuildingType.Sanctuary => "coins stars money income",
        BuildingType.Fishing => "fish harvest",
        _ => "build",
      }}",
      Sections = [.. new List<Section?> {
        new("What it does", [.. DeedsOf(type)]),
        IsMonument(type)
          ? new Section("How to earn it", [.. TaskOf(building.Wonder)])
          : new Section("What it takes", new Words($"{PlaceOf(type)}{(building.UniquePerCity ? type == BuildingType.IceBank ? " Only one per tribe." : " Only one per city." : "")}"), new Cards([ToTech(building.RequiredTech!, building.Tribe), .. (building.TechOf ?? []).Select(other => ToTech(other.Tech, other.Tribe) with { Note = $"For {TribeWords.NameOf(other.Tribe)}" }), .. GroundsOf(type)])),
        Partners(type),
        Builders(type),
      }.OfType<Section>()],
    };
  }

  private IEnumerable<Passage> DeedsOf(BuildingType type) {
    var building = Buildings[type]!;
    var people = $"Adds {Count(building.Population, "person", "people")} to its city";
    if (building.IsTemple) {
      var ages = Enumerable.Range(1, 99).Where(age => Construction.GrowsNow((uint)age)).ToList();
      yield return new Words($"{people}, and {Points.TEMPLE_LEVEL} points to you. Every {ages[0]} turns it's worth {Points.TEMPLE_LEVEL} more, up to {(ages.Count + 1) * Points.TEMPLE_LEVEL}.");
    }
    else if (IsMonument(type)) yield return new Words($"{people}, and {Points.MONUMENT} points to you. It costs nothing, and you can build it once.");
    else if (building.ConsumesResource) yield return new Words($"{people}. The {NameOf(ResourceOf(type)!.Value).ToLowerInvariant()} is gone after that.");
    else if (type != BuildingType.Fungi && building.Population > 0) yield return new Words($"{people}.");
    var hint = type switch {
      BuildingType.IceBank => $"+2✪ per turn for every {Economy.TILES_PER_ICE_LEVEL} frozen tiles on the map, land or water, no matter whose",
      BuildingType.Market => "+1✪ per turn for each level of the mills and forges next to it, up to 8✪. They gain a level for everything they work for",
      BuildingType.Sanctuary => $"+1✪ per turn for each animal next to it. Every {Construction.SANCTUARY_PERIOD} turns, another one comes out of the woods",
      _ when building.IsTemple || IsMonument(type) => "",
      _ => HintOf(type),
    };
    if (hint.Length > 0) yield return new Words(hint + ".");
  }

  /// <summary>What a building is good for. A card has room for a few words about it, a page for all of them.</summary>
  private static string HintOf(BuildingType type) => type switch {
    BuildingType.Windmill => "+1 person for each farm next to it",
    BuildingType.Sawmill => "+1 person for each lumber hut next to it",
    BuildingType.Forge => "+2 people for each mine next to it",
    BuildingType.Port => $"Units go aboard here. Two ports link their cities if there are no more than {TradeNetwork.SEA_REACH} tiles of water between them",
    BuildingType.Outpost => $"Two outposts link their cities if there are no more than {TradeNetwork.SEA_REACH} tiles of ice or water between them",
    BuildingType.Road => "Moving from road to road uses half the movement, and roads link cities. The ones that carry trade to the capital get paved",
    BuildingType.Bridge => "Lets units cross water between two shores",
    BuildingType.Algae => "Any unit can walk on it, and Cymanti cross without stopping. It comes with a fruit, and you can build something on top",
    BuildingType.Fungi => $"Grows 1 level a turn, up to {Construction.FUNGI_LEVELS}, or {Construction.FUNGI_LEVELS + 1} with Recycling: +1 person each time. It poisons enemies who step on it",
    BuildingType.Mycelium => "Its roots link cities within 3 tiles. Units next to it heal 4 health a turn, and no poison lasts",
    BuildingType.Clathrus => "+1✪ a turn for each level of fungi next to it",
    BuildingType.AquaFarm => "Windmills next to it treat kelp like crops",
    BuildingType.Atoll => "Links cities and other atolls within 3 water tiles",
    _ => "",
  };

  /// <summary>What one has to know before a deed counts, if anything.</summary>
  private static string? NeedOf(Wonder wonder) => wonder switch { Wonder.AltarOfPeace or Wonder.CultOfCiru => TechIds.MEDITATION, Wonder.EmperorsTomb => TechIds.TRADE, Wonder.TowerOfWisdom => TechIds.PHILOSOPHY, _ => null };

  private IEnumerable<Passage> TaskOf(Wonder wonder) {
    yield return new Words($"{BuildingWords.TaskOf(wonder)}. {(wonder == Wonder.AltarOfPeace ? "Turns only count once you've learned Meditation. " : "")}{PlaceOf(Monuments.BuildingOf(wonder))}");
    if (NeedOf(wonder) is { } needs) yield return new Cards([ToTech(needs, Buildings[Monuments.BuildingOf(wonder)]!.Tribe)]);
    var where = wonder switch { Wonder.EyeOfGod => IdOf(Land.Lighthouse), Wonder.GrandBazaar => Lessons.TRADE, Wonder.ParkOfFortune => Lessons.GROWING, Wonder.GateOfPower => Lessons.FIGHTING, _ => null };
    if (where != null) yield return new Cards([new Link(where)]);
  }

  private string PlaceOf(BuildingType type) => type switch {
    BuildingType.Fruit => "Any field with fruit inside your borders.",
    BuildingType.Hunting => "A forest with an animal inside your borders.",
    BuildingType.Fishing => "Water with fish inside your borders.",
    BuildingType.Farm => "A field with crops inside your borders.",
    BuildingType.Mine => "Any mountain with ore inside your borders.",
    BuildingType.LumberHut or BuildingType.ForestTemple => "Any forest inside your borders.",
    BuildingType.Sanctuary => "Any land inside your borders, mountains included.",
    BuildingType.Forge => "A field or forest next to a mine, inside your borders. Aquarion can also build it on water.",
    BuildingType.Windmill => "A field next to a farm, inside your borders. Aquarion can also build it on water.",
    BuildingType.Sawmill => "A field next to a lumber hut, inside your borders. Aquarion can also build it on water.",
    BuildingType.Market => "A field next to a mill or forge, inside your borders. Aquarion can also build it on water.",
    BuildingType.Temple => "Any field inside your borders. Aquarion can also build it on water.",
    BuildingType.MountainTemple => "Any mountain inside your borders.",
    BuildingType.Port => "Water next to land, or a flooded field, inside your borders.",
    BuildingType.WaterTemple => "Any water inside your borders, shallow or deep.",
    BuildingType.Clathrus => "Any field next to fungi, inside your borders.",
    BuildingType.AquaFarm => "Open sea with kelp, inside your borders.",
    BuildingType.Atoll => "Any water inside your borders, shallow or deep. Destroys any kelp on the tile.",
    BuildingType.Algae => "Any unfrozen water inside your borders.",
    BuildingType.Outpost or BuildingType.IceTemple => "Frozen water inside your borders.",
    BuildingType.IceBank => "A field or frozen water inside your borders.",
    BuildingType.Road => "A field or forest inside your borders, or on land nobody owns.",
    BuildingType.Bridge => "A water tile between two shores, inside your borders or in water nobody owns.",
    BuildingType.Fungi => "Inside your borders, where other tribes see crops or where a poisoned unit died.",
    BuildingType.Mycelium => "An empty field, an empty forest, or algae, inside your borders.",
    _ when IsMonument(type) => "Pick an empty field or shallow water inside your borders.",
    _ => "Any field inside your borders.",
  };

  private static Land? ResourceOf(BuildingType type) => type switch {
    BuildingType.Fruit => Land.Fruit,
    BuildingType.Hunting => Land.Animal,
    BuildingType.Fishing => Land.Fish,
    BuildingType.Farm or BuildingType.Fungi => Land.Crop,
    BuildingType.AquaFarm => Land.Kelp,
    BuildingType.Mine => Land.Ore,
    _ => null,
  };

  /// <summary>The land and the resource that a building asks for.</summary>
  private IEnumerable<Link> GroundsOf(BuildingType type) {
    if (ResourceOf(type) is { } resource) {
      yield return new Link(IdOf(resource));
      if (type == BuildingType.Fungi) yield return new Link(IdOf(Land.Spores));
      yield break;
    }
    if (type is BuildingType.Outpost or BuildingType.IceBank or BuildingType.IceTemple) yield return new Link(IdOf(Land.Ice));
    else yield return new Link(IdOf(Enum.Parse<Land>(Buildings[type]!.Kind.ToString())));
    if (type is BuildingType.Road or BuildingType.Mycelium or BuildingType.Forge) yield return new Link(IdOf(Land.Forest));
    if (type == BuildingType.Sanctuary) {
      yield return new Link(IdOf(Land.Field));
      yield return new Link(IdOf(Land.Mountain));
    }
    if (type == BuildingType.Mycelium) yield return new Link(IdOf(BuildingType.Algae));
    if (type == BuildingType.Port) yield return new Link(IdOf(Land.Flooded));
  }

  private Section? Partners(BuildingType type) {
    var next = new List<Link>();
    // Fungi and kelp go to the mill like any other crop.
    var crop = type is BuildingType.Fungi or BuildingType.AquaFarm ? BuildingType.Farm : type;
    if (Buildings[type]!.AdjacentTo is { } feeder) {
      next.Add(new Link(IdOf(feeder), "Around it"));
      if (feeder == BuildingType.Farm) next.AddRange([new Link(IdOf(BuildingType.Fungi), "For Cymanti"), new Link(IdOf(BuildingType.AquaFarm), "For Aquarion")]);
      next.Add(new Link(IdOf(BuildingType.Market), "Sells the work"));
    }
    next.AddRange(_buildingTypes.Where(other => Buildings[other]?.AdjacentTo == crop).Select(other => new Link(IdOf(other), "Next to it")));
    if (type == BuildingType.Market) next.AddRange(_buildingTypes.Where(other => Buildings[other] is not null && IsWorkshop(other)).Select(other => new Link(IdOf(other), "Around it")));
    if (type == BuildingType.Clathrus) next.Add(new Link(IdOf(BuildingType.Fungi), "Around it"));
    if (type == BuildingType.Fungi) next.Add(new Link(IdOf(BuildingType.Clathrus), "Next to them"));
    if (type == BuildingType.Algae) next.AddRange([new Link(IdOf(BuildingType.Fruit), "On top, once"), new Link(IdOf(BuildingType.Mycelium), "On top")]);
    if (type == BuildingType.Sanctuary) next.Add(new Link(IdOf(Land.Animal), "Around it"));
    if (type == BuildingType.Port) next.Add(new Link(IdOf(TroopType.Raft), "Ships launched here"));
    if (type is BuildingType.Port or BuildingType.Road or BuildingType.Bridge or BuildingType.Outpost or BuildingType.Mycelium or BuildingType.Atoll) next.Add(new Link(Lessons.TRADE));
    return next.Count == 0 ? null : new Section("What pairs with it", new Cards(next));
  }

  /// <summary>Who doesn't build it, and what they have instead.</summary>
  private Section? Builders(BuildingType type) {
    var building = Buildings[type]!;
    BuildingType? Same(TribeType tribe, bool own) => _buildingTypes.Where(other => other != type && Buildings[other] is { } one && one.RequiredTech == building.RequiredTech && one.Wonder == Wonder.None &&
      (own ? one.Tribe == tribe : one.NotFor?.Contains(tribe) == true)).Cast<BuildingType?>().FirstOrDefault();
    if (building.Tribe is { } only) {
      List<Link> cards = [new(IdOf(only), "The only ones")];
      if ((TwinOf(type) ?? Same(only, own: false)) is { } common) cards.Add(new Link(IdOf(common), "For the others"));
      return new Section("Who builds it", new Cards(cards)) { Aside = true };
    }
    if (building.NotFor is not { Length: > 0 } strangers) return null;
    return new Section("Other tribes build instead", new Cards([.. strangers.Select(tribe =>
      (TwinOf(type) ?? Same(tribe, own: true)) is { } other ? new Link(IdOf(other), TribeWords.NameOf(tribe))
      : type switch {
        // Elyrion have better plans for the animals, and Aquarion have never needed a boat.
        BuildingType.Hunting => new Link(IdOf(TroopType.Polytaur), TribeWords.NameOf(tribe)),
        BuildingType.Port => new Link(IdOf(BuildingType.Atoll), TribeWords.NameOf(tribe)),
        BuildingType.Road or BuildingType.Bridge => new Link(IdOf(Land.Flooded), TribeWords.NameOf(tribe)),
        _ => new Link(IdOf(tribe), "Nothing"),
      })])) { Aside = true };
  }

  // Land ----------------------------------------------------------------------------------------------------------------

  public static string NameOf(Land land) => land switch {
    Land.Ruin => "Ancient Ruin",
    Land.Flooded => "Flooded Land",
    _ => land.ToString(),
  };

  private IEnumerable<RuleEntry> WriteLand() {
    string Cover(string tech) => $"units get ×{Phrases.Number(1.5f)} defense once you learn {TechWords.NameOf(tech)}";
    yield return Write(Land.Field, "Ground", "Flat, open ground. Nowhere to hide, nothing to slow you down, and room for almost any building.", "grass plain",
      new Section("What grows there", new Cards([new Link(IdOf(Land.Fruit)), new Link(IdOf(Land.Crop))])),
      new Section("What fits there", new Cards(BuiltOn(TileKind.Field), Small: true), new Words("Monuments fit here too, if it's empty.")));
    yield return Write(Land.Forest, "Ground", "Good for hunting, better for cover, and slow to cross.", "tree trees wood",
      new Section("What it does", new Fact("Stop", "entering ends a unit's movement for the turn, unless there is a road"), new Fact("Cover", Cover(TechIds.ARCHERY))),
      new Section("What fits there", new Cards([new Link(IdOf(Land.Animal)), .. BuiltOn(TileKind.Forest)], Small: true)),
      new Section("What you can do", new Words("Chop it for 1 coin, turn it into crops, or plant a new forest. Elyrion can only plant."), new Cards([ToTech(TechIds.FORESTRY, null) with { Note = "Cut it" }, ToTech(TechIds.CONSTRUCTION, null) with { Note = "Burn it" }, ToTech(TechIds.SPIRITUALISM, null) with { Note = "Plant it" }])));
    yield return Write(Land.Mountain, "Ground", "Off limits until you learn the tech, but great for the view.", "hill rock",
      new Section("What it does", new Fact("Stop", "stepping on ends a unit's movement for the turn"), new Fact("View", "a unit up here sees 2 tiles away"), new Fact("Cover", Cover(TechIds.CLIMBING))),
      new Section("What it takes", new Cards([ToTech(TechIds.CLIMBING, null)])),
      new Section("What fits there", new Cards([new Link(IdOf(Land.Ore)), .. BuiltOn(TileKind.Mountain)], Small: true)));
    yield return Write(Land.Water, "Sea", "The shallow edge along the shore, where fish swim, ports go up, and ships set out.", "sea shallow coast",
      new Section("What it does", new Fact("Cover", Cover(TechIds.AQUATISM))),
      new Section("How to cross it", new Words("Units board ships at a port. A bridge lets them walk right across instead."), new Cards([ToTech(TechIds.FISHING, null)])),
      new Section("What fits there", new Cards([new Link(IdOf(Land.Fish)), .. BuiltOn(TileKind.Water)], Small: true)));
    yield return Write(Land.Ocean, "Sea", "Deep water far from shore. Ships can't cross until you learn the tech.", "sea deep",
      new Section("What it takes", new Cards([ToTech(TechIds.SAILING, null)])),
      new Section("What is there", new Cards([new Link(IdOf(Land.Starfish)), new Link(IdOf(Land.Kelp)), new Link(IdOf(Land.Ruin))])),
      new Section("What fits there", new Cards([new Link(IdOf(BuildingType.WaterTemple))])));

    yield return Resource(Land.Fruit, "Grows right on the fields. You just need to know when to pick it.", rates => rates.SpawnRate.FruitRate, [new Link(IdOf(BuildingType.Fruit), PriceOf(BuildingType.Fruit))]);
    yield return Resource(Land.Crop, "Field crops, ready to farm. Cymanti look at the same spot and see something else.", rates => rates.SpawnRate.CropRate, [new Link(IdOf(BuildingType.Farm), PriceOf(BuildingType.Farm)), new Link(IdOf(BuildingType.Fungi), PriceOf(BuildingType.Fungi))]);
    yield return Resource(Land.Animal, "Lives peacefully in the forest, right up until someone learns Hunting.", rates => rates.SpawnRate.AnimalRate,
      [new Link(IdOf(BuildingType.Hunting), PriceOf(BuildingType.Hunting)), new Link(IdOf(TroopType.Polytaur), "Elyrion only"), new Link(IdOf(BuildingType.Sanctuary), "Elyrion only")]);
    yield return Resource(Land.Ore, "Metal gleaming in the rocks on some mountains.", rates => rates.SpawnRate.MineralRate, [new Link(IdOf(BuildingType.Mine), PriceOf(BuildingType.Mine))]);
    yield return Resource(Land.Fish, "In the water by the shore, always swimming in pairs.", rates => rates.SpawnRate.FishRate, [new Link(IdOf(BuildingType.Fishing), PriceOf(BuildingType.Fishing))]);
    yield return Write(Land.Starfish, "Resource", "A small star resting out in the sea, bright against the blue.", "coins stars money sea",
      new Section("How to collect it", new Words($"A unit starting its turn here can collect {TileActions.STARFISH_STARS}✪, using the rest of its turn. Get there by ship, swimming, flying, or walking on frozen sea."), new Cards([ToTech(TechIds.NAVIGATION, null)])),
      new Section("Where it is", new Cards([new Link(IdOf(Land.Ocean)), new Link(IdOf(Land.Water))])));
    yield return Write(Land.Kelp, "Resource", "Green growth in the open sea. Most tribes sail right past; Aquarion see farmland.", "crop sea aquarion harvest people",
      new Section("How to use it", new Cards([new Link(IdOf(BuildingType.AquaFarm), PriceOf(BuildingType.AquaFarm))])),
      new Section("Where it is", new Words("Found in open sea near cities and villages, and only in matches with a tribe that can use it."), new Cards([new Link(IdOf(Land.Ocean)), new Link(IdOf(TribeType.Aquarion))])));

    yield return Write(Land.Village, "Place", "A few houses, and nobody who rules them. Yet.", "town capture take",
      new Section("How to claim it", new Words("Move a unit onto it, then claim it on your next turn. It becomes your city, along with the land around it."), new Cards([new Link(Lessons.VILLAGES), new Link(IdOf(Land.City))])),
      new Section("Where it is", new Words("A couple sit near every capital, and no two ever touch.")));
    yield return Write(Land.City, "Place", "The heart of a match. Cities make coins, support units, and defend them.", "town capital level population people",
      new Section("What it gives", new Fact("Coins", "one per level each turn, plus 1 for a capital"), new Fact("Units", "supports its level plus 1"), new Fact("Land", "takes the adjacent tiles, expands later")),
      new Section("How it grows", new Words("Add people to grow. The next level takes the current level plus 1."), new Cards([new Link(Lessons.GROWING), new Link(Lessons.GIFTS)])),
      new Section("When an enemy steps in", new Words("An enemy on a city stops its coins and can capture it on their next turn.")));
    yield return Write(Land.Ruin, "Place", "Somebody was here long before you and left in a hurry. The good things are still inside.", "temple treasure explore examine",
      new Section("Exploring a ruin", new Words("A unit starting its turn here can examine it for one of these:"),
        new Fact("Coins", $"{TileActions.RUIN_STARS} of them"), new Fact("Knowledge", "a technology you could learn next, for free"), new Fact("People", "3 more in your capital"), new Fact("An explorer", "heads out and reveals surrounding tiles"), new Fact("A veteran", "joins you on the spot"), new Fact("A sunken city", "guaranteed when Aquarion examines a sea ruin far from other cities, raising it as their own")),
      new Section("Who feels them", new Words("Sees bellflowers around ruins, even while the tile is still face down"), new Cards([new Link(IdOf(TribeType.Elyrion))])));
    yield return Write(Land.Lighthouse, "Place", "One in every corner of the map. The lamp is always lit, though nobody has ever met the keeper.", "corner explore",
      new Section("What it does", new Words("Finding one adds one person to your capital, even if others beat you there. Each player who discovers it adds a floor in their own color."), new Cards([new Link(IdOf(BuildingType.EyeOfGod), "For all four")])),
      new Section("When there are none", new Words("Without fog, a match has nothing to explore and no lighthouses.")));
    yield return Write(Land.Fog, "Place", "Face-down tiles. Nobody knows what waits underneath.", "clouds hidden unexplored map explore",
      new Section("What it does", new Words("Units cannot move through unseen tiles.")),
      new Section("What gets through", new Fact("Smoke", "means an enemy is on a city, though you cannot tell whose city or which enemy"), new Fact("Bellflowers", "show a ruin, and only Elyrion can see them")),
      new Section("Lifting the fog", new Fact("Any unit", "reveals the tiles around it as it moves"), new Fact("Mountains", "let you see 2 tiles away"), new Fact("Scouts", "see 2 tiles away from any terrain"), new Fact("Explorers", "come from cities and ruins, moving into the fog on their own")),
      new Section("See also", new Cards([new Link(Lessons.FOG), new Link(IdOf(Land.Ruin)), new Link(IdOf(Land.Lighthouse))])));

    yield return Write(Land.Ice, "Cover", "Frozen water. Wherever Polaris settle, there is plenty of it, with frozen land right beside it.", "frozen freeze polaris",
      new Section("What it does", new Fact("On foot", "any unit walks across"), new Fact("By ship", "no way through, though the crew can land on it"), new Fact("On skates", "+1 tile of movement"), new Fact("With Polarism", "the whole tribe gets that extra tile")),
      new Section("Breaking the ice", new Words("A unit that hasn't acted yet can break all the ice around it at once. Ice stays under any unit that would fall in. Polaris cannot break ice.")),
      new Section("Who brings it", new Cards([new Link(IdOf(TroopType.Mooni)), new Link(IdOf(TroopType.Gaami))])),
      new Section("What fits there", new Cards([new Link(IdOf(BuildingType.Outpost)), new Link(IdOf(BuildingType.IceBank)), new Link(IdOf(BuildingType.IceTemple))], Small: true)));
    yield return Write(Land.Flooded, "Cover", "Dry ground that a finned unit passed over. Now it counts as both land and sea.", "water aquarion bubble drain flood ship",
      new Section("Who goes there",
        new Fact("On foot", "works like a normal field or forest"),
        new Fact("With fins", "full speed, even through forests"),
        new Fact("In a bubble", "with Waterways, +1 movement when leaving, until you take a hit or step on dry land"),
        new Fact("By ship", "1 tile per turn; the crew can land whenever you want")),
      new Section("Who brings it", new Cards([new Link(IdOf(TribeType.Aquarion)), new Link(IdOfTech("waterways")), new Link(IdOf(TroopType.Crab)), new Link(IdOf(TroopType.Puffer))], Small: true)),
      new Section("Draining the land", new Words("Any other tribe can drain the tile under a unit that hasn't acted yet. No roads until it's dry.")));
    yield return Write(Land.Spores, "Cover", "The mark left on the ground where a poisoned unit died.", "poison cymanti mushrooms",
      new Section("What it does", new Words("Does nothing for anyone else. Cymanti can grow fungi here, even in a forest."), new Cards([new Link(IdOf(BuildingType.Fungi)), new Link(IdOf(TribeType.Cymanti))])));
  }

  private static RuleEntry Write(Land land, string kind, string story, string keywords, params Section[] sections) =>
    new(IdOf(land), Chapter.Land, NameOf(land), kind, story) { Keywords = keywords, Sections = sections };

  private RuleEntry Resource(Land land, string story, Func<Tribe, float> rate, Link[] uses) {
    var lovers = _tribeTypes.Where(tribe => _data.Tribes[tribe] is not null).OrderByDescending(tribe => rate(_data.Tribes[tribe]!)).TakeWhile(tribe => rate(_data.Tribes[tribe]!) >= PLENTY).Take(MOST_TRIBES);
    return Write(land, "Resource", story, "resource harvest people", new Section("How to use it", new Cards(uses)), new Section("Who has more of it", new Cards([.. lovers.Select(tribe => new Link(IdOf(tribe)))], Small: true)));
  }

  private string PriceOf(BuildingType type) => $"{Buildings[type]!.Cost}✪";

  /// <summary>What everybody can build on a kind of land, without looking for anything in it.</summary>
  private List<Link> BuiltOn(TileKind kind) => [.. _buildingTypes.Where(type => Buildings[type]?.Kind == kind &&
    Buildings[type] is { Tribe: null, Wonder: Wonder.None, RequiresResource: ResourceType.None }).Select(type => new Link(IdOf(type)))];
}
