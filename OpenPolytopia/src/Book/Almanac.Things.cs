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
  private bool IsMonument(BuildingType type) => Buildings[type]!.Wonder != Wonder.None;
  /// <summary>What a market sells the work of.</summary>
  private bool IsWorkshop(BuildingType type) => Buildings[type]!.AdjacentTo != null;

  /// <summary>First what a city does with its land, then temples and monuments, then what only some tribes build.</summary>
  public IEnumerable<BuildingType> Works => _buildingTypes.Where(type => Buildings[type] is { Tribe: null, IsTemple: false, Wonder: Wonder.None });
  public IEnumerable<BuildingType> Temples => _buildingTypes.Where(type => Buildings[type] is { IsTemple: true, Tribe: null });
  public IEnumerable<BuildingType> Wonders => _buildingTypes.Where(type => Buildings[type] is not null && IsMonument(type));
  public IEnumerable<BuildingType> OwnWorks => _buildingTypes.Where(type => Buildings[type] is { Tribe: not null, Wonder: Wonder.None }).OrderBy(type => Buildings[type]!.Tribe);
  /// <summary>Everybody has the same number of monuments to earn: a few tribes have one that takes the place of another.</summary>
  private static BuildingType? TwinOf(BuildingType monument) => monument switch { BuildingType.AltarOfPeace => BuildingType.CultOfCiru, BuildingType.CultOfCiru => BuildingType.AltarOfPeace, _ => null };

  private IEnumerable<RuleEntry> WriteBuildings() => Works.Concat(Temples).Concat(Wonders).Concat(OwnWorks).Select(Write);

  private RuleEntry Write(BuildingType type) {
    var building = Buildings[type]!;
    var kind = IsMonument(type) ? "Monument" : building.IsTemple ? "Temple" : building.ConsumesResource ? "Harvest" : IsWay(type) ? "Way" : "Building";
    var measures = new List<Measure> { new("coin", "Price", IsMonument(type) ? "Free" : $"{building.Cost}") };
    if (building.Population > 0) measures.Add(new Measure("meeple", "People", type == BuildingType.Fungi ? $"+{building.Population}–{building.Population * (Construction.FUNGI_LEVELS + 1)}" : $"+{building.Population}"));
    if (building.AdjacentPopulation > 0) measures.Add(new Measure("meeple", $"For each {TechCatalog.BuildingDisplayName(building.AdjacentTo!.Value).ToLowerInvariant()}", $"+{building.AdjacentPopulation}"));
    if (building.IsTemple) measures.Add(new Measure("trophy", "Points", $"{Points.TEMPLE_LEVEL}+"));
    if (IsMonument(type)) measures.Add(new Measure("trophy", "Points", $"{Points.MONUMENT}"));

    return new RuleEntry(IdOf(type), Chapter.Buildings, TechCatalog.BuildingDisplayName(type), building.Tribe is { } own ? $"{kind} of {TechCatalog.TribeName(own)}" : kind, TechCatalog.BuildingStory(type)) {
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
          : new Section("What it takes", new Words($"{PlaceOf(type)}{(building.UniquePerCity ? type == BuildingType.IceBank ? " One is enough for a whole tribe." : " One for each city." : "")}"), new Cards([ToTech(building.RequiredTech!, building.Tribe), .. (building.TechOf ?? []).Select(other => ToTech(other.Tech, other.Tribe) with { Note = $"For {TechCatalog.TribeName(other.Tribe)}" }), .. GroundsOf(type)])),
        Partners(type),
        Builders(type),
      }.OfType<Section>()],
    };
  }

  private IEnumerable<Passage> DeedsOf(BuildingType type) {
    var building = Buildings[type]!;
    var people = $"Brings {Count(building.Population, "person", "people")} to its city";
    if (building.IsTemple) {
      var ages = Enumerable.Range(1, 99).Where(age => Construction.GrowsNow((uint)age)).ToList();
      yield return new Words($"{people}, and {Points.TEMPLE_LEVEL} points to you. Every {ages[0]} turns it's worth {Points.TEMPLE_LEVEL} more, up to {(ages.Count + 1) * Points.TEMPLE_LEVEL}.");
    }
    else if (IsMonument(type)) yield return new Words($"{people}, and {Points.MONUMENT} points to you. It costs nothing, and you can build it once.");
    else if (building.ConsumesResource) yield return new Words($"{people}. The {NameOf(ResourceOf(type)!.Value).ToLowerInvariant()} is gone after that.");
    else if (type != BuildingType.Fungi && building.Population > 0) yield return new Words($"{people}.");
    var hint = type switch {
      BuildingType.IceBank => $"2✪ every turn for every {Economy.TILES_PER_ICE_LEVEL} frozen tiles on the map, land and water, no matter whose they are",
      BuildingType.Market => "A coin every turn for every level of the workshops around it, up to 8✪. A workshop has a level for everything it works for",
      BuildingType.Sanctuary => $"A coin every turn for every animal around it. Every {Construction.SANCTUARY_PERIOD} turns another one comes out of the woods",
      _ when building.IsTemple || IsMonument(type) => "",
      _ => HintOf(type),
    };
    if (hint.Length > 0) yield return new Words(hint + ".");
  }

  /// <summary>What a building is good for. A card has room for a few words about it, a page for all of them.</summary>
  private static string HintOf(BuildingType type) => type switch {
    BuildingType.Windmill => "One more person for every farm next to it",
    BuildingType.Sawmill => "One more person for every lumber hut next to it",
    BuildingType.Forge => "Two more people for every mine next to it",
    BuildingType.Port => $"Units go aboard here. Two ports with up to {TradeNetwork.SEA_REACH} tiles of water between them connect their cities",
    BuildingType.Outpost => $"Two outposts with up to {TradeNetwork.SEA_REACH} tiles of ice or water between them connect their cities",
    BuildingType.Road => "Moving from road to road takes half the movement, and roads connect cities. Where goods travel to the capital they get paved",
    BuildingType.Bridge => "It crosses the water between two shores",
    BuildingType.Algae => "Everybody can walk on them, and Cymanti without stopping. A fruit comes with them, and there is room for something else on top",
    BuildingType.Fungi => $"They grow a level every turn, up to {Construction.FUNGI_LEVELS}, or {Construction.FUNGI_LEVELS + 1} with Recycling: one more person each time. They poison the enemies who walk on them",
    BuildingType.Mycelium => "Its roots join the cities within 3 tiles; units next to it get 4 health back every turn, and no poison lasts",
    BuildingType.Clathrus => "A coin every turn for every level of the fungi around it",
    BuildingType.AquaFarm => "Windmills next to it grind kelp as if it were a crop",
    BuildingType.Atoll => "Its currents join the cities, and the other atolls, that are no more than 3 tiles of water away",
    _ => "",
  };

  /// <summary>What one has to know before a deed counts, if anything.</summary>
  private static string? NeedOf(Wonder wonder) => wonder switch { Wonder.AltarOfPeace or Wonder.CultOfCiru => TechIds.MEDITATION, Wonder.EmperorsTomb => TechIds.TRADE, Wonder.TowerOfWisdom => TechIds.PHILOSOPHY, _ => null };

  private IEnumerable<Passage> TaskOf(Wonder wonder) {
    yield return new Words($"{TechCatalog.WonderTask(wonder)}. {(wonder == Wonder.AltarOfPeace ? "They count from when you learn Meditation. " : "")}{PlaceOf(Monuments.BuildingOf(wonder))}");
    if (NeedOf(wonder) is { } needs) yield return new Cards([ToTech(needs, Buildings[Monuments.BuildingOf(wonder)]!.Tribe)]);
    var where = wonder switch { Wonder.EyeOfGod => IdOf(Land.Lighthouse), Wonder.GrandBazaar => Lessons.TRADE, Wonder.ParkOfFortune => Lessons.GROWING, Wonder.GateOfPower => Lessons.FIGHTING, _ => null };
    if (where != null) yield return new Cards([new Link(where)]);
  }

  private static string PlaceOf(BuildingType type) => type switch {
    BuildingType.Fruit => "It goes on a field with fruit, inside your borders.",
    BuildingType.Hunting => "It takes a forest with an animal, inside your borders.",
    BuildingType.Fishing => "It takes water with fish, inside your borders.",
    BuildingType.Farm => "It goes on a field with crops, inside your borders.",
    BuildingType.Mine => "It goes on a mountain with ore, inside your borders.",
    BuildingType.LumberHut or BuildingType.ForestTemple => "It goes in any forest inside your borders.",
    BuildingType.Sanctuary => "It goes on any land inside your borders, up on a mountain too.",
    BuildingType.Forge => "It goes next to a mine, on a field or in a forest inside your borders. Aquarion build it on water as well.",
    BuildingType.Windmill => "It goes next to a farm, on a field inside your borders. Aquarion build it on water as well.",
    BuildingType.Sawmill => "It goes next to a lumber hut, on a field inside your borders. Aquarion build it on water as well.",
    BuildingType.Market => "It goes next to a workshop, on a field inside your borders. Aquarion build it on water as well.",
    BuildingType.Temple => "It goes on any field inside your borders. Aquarion build it on water as well.",
    BuildingType.MountainTemple => "It goes on any mountain inside your borders.",
    BuildingType.Port => "It goes on the water next to land, or on a flooded field, inside your borders.",
    BuildingType.WaterTemple => "It goes on any water inside your borders, deep or not.",
    BuildingType.Clathrus => "It goes on any field inside your borders, with fungi next to it.",
    BuildingType.AquaFarm => "It goes in the open sea where there is kelp, inside your borders.",
    BuildingType.Atoll => "It goes on any water inside your borders, deep or not. If there was kelp, it's gone after that.",
    BuildingType.Algae => "They grow on any water inside your borders that isn't frozen.",
    BuildingType.Outpost or BuildingType.IceTemple => "It goes on frozen water inside your borders.",
    BuildingType.IceBank => "It goes on a field or on frozen water, inside your borders.",
    BuildingType.Road => "Fields and forests can have one, inside your borders or where nobody rules.",
    BuildingType.Bridge => "It goes over a tile of water between two shores, inside your borders or where nobody rules.",
    BuildingType.Fungi => "They grow where others see crops, and where something poisoned has died, inside your borders.",
    BuildingType.Mycelium => "It goes on an empty field, in an empty forest or on algae, inside your borders.",
    _ when Portraits.MonumentFile(type) != null => "Then choose an empty field of yours, or shallow water.",
    _ => "It goes on any field inside your borders.",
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
    if (type == BuildingType.Port) next.Add(new Link(IdOf(TroopType.Raft), "What sails from it"));
    if (type is BuildingType.Port or BuildingType.Road or BuildingType.Bridge or BuildingType.Outpost or BuildingType.Mycelium or BuildingType.Atoll) next.Add(new Link(Lessons.TRADE));
    return next.Count == 0 ? null : new Section("What goes with it", new Cards(next));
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
    return new Section("What others have instead", new Cards([.. strangers.Select(tribe =>
      (TwinOf(type) ?? Same(tribe, own: true)) is { } other ? new Link(IdOf(other), TechCatalog.TribeName(tribe))
      : type switch {
        // Elyrion have better plans for the animals, and Aquarion have never needed a boat.
        BuildingType.Hunting => new Link(IdOf(TroopType.Polytaur), TechCatalog.TribeName(tribe)),
        BuildingType.Port => new Link(IdOf(BuildingType.Atoll), TechCatalog.TribeName(tribe)),
        BuildingType.Road or BuildingType.Bridge => new Link(IdOf(Land.Flooded), TechCatalog.TribeName(tribe)),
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
    string Cover(string tech) => $"units there defend ×{TechCatalog.Number(1.5f)}, once you know {TechCatalog.TechDisplayName(tech)}";
    yield return Write(Land.Field, "Ground", "Flat and open. Nothing hides here, nobody has to stop, and almost everything can be built.", "grass plain",
      new Section("What grows there", new Cards([new Link(IdOf(Land.Fruit)), new Link(IdOf(Land.Crop))])),
      new Section("What fits there", new Cards(BuiltOn(TileKind.Field), Small: true), new Words("Monuments too, if the field is empty.")));
    yield return Write(Land.Forest, "Ground", "Good for hunting, and good for hiding. Bad for anybody in a hurry.", "tree trees wood",
      new Section("What it does", new Fact("Stop", "whoever walks in stays there until the next turn, unless a road goes through it"), new Fact("Cover", Cover(TechIds.ARCHERY))),
      new Section("What fits there", new Cards([new Link(IdOf(Land.Animal)), .. BuiltOn(TileKind.Forest)], Small: true)),
      new Section("What can be done", new Words("Cut it down for a coin, turn it into crops, or plant a new one. Not everybody would do it: Elyrion only plant."), new Cards([ToTech(TechIds.FORESTRY, null) with { Note = "Cut it" }, ToTech(TechIds.CONSTRUCTION, null) with { Note = "Burn it" }, ToTech(TechIds.SPIRITUALISM, null) with { Note = "Plant it" }])));
    yield return Write(Land.Mountain, "Ground", "It takes some learning to get up there. The view is worth it.", "hill rock",
      new Section("What it does", new Fact("Stop", "whoever climbs up stays there until the next turn"), new Fact("View", "from there a unit sees two tiles away"), new Fact("Cover", Cover(TechIds.CLIMBING))),
      new Section("What it takes", new Cards([ToTech(TechIds.CLIMBING, null)])),
      new Section("What fits there", new Cards([new Link(IdOf(Land.Ore)), .. BuiltOn(TileKind.Mountain)], Small: true)));
    yield return Write(Land.Water, "Sea", "The sea next to the land, where one still sees the bottom. Ships, fish and ports live here.", "sea shallow coast",
      new Section("What it does", new Fact("Cover", Cover(TechIds.AQUATISM))),
      new Section("How to get there", new Words("Units go aboard in a port. A bridge takes them to the other side with dry feet."), new Cards([ToTech(TechIds.FISHING, null)])),
      new Section("What fits there", new Cards([new Link(IdOf(Land.Fish)), .. BuiltOn(TileKind.Water)], Small: true)));
    yield return Write(Land.Ocean, "Sea", "Deep, dark and far from everything. Ships have to learn how to cross it.", "sea deep",
      new Section("What it takes", new Cards([ToTech(TechIds.SAILING, null)])),
      new Section("What is there", new Cards([new Link(IdOf(Land.Starfish)), new Link(IdOf(Land.Kelp)), new Link(IdOf(Land.Ruin))])),
      new Section("What fits there", new Cards([new Link(IdOf(BuildingType.WaterTemple))])));

    yield return Resource(Land.Fruit, "It grows on fields, and asks for nothing but somebody who knows when it's ripe.", rates => rates.SpawnRate.FruitRate, [new Link(IdOf(BuildingType.Fruit), PriceOf(BuildingType.Fruit))]);
    yield return Resource(Land.Crop, "It grows on fields. The insects of Cymanti look at it and see something else.", rates => rates.SpawnRate.CropRate, [new Link(IdOf(BuildingType.Farm), PriceOf(BuildingType.Farm)), new Link(IdOf(BuildingType.Fungi), PriceOf(BuildingType.Fungi))]);
    yield return Resource(Land.Animal, "It lives in forests, and nobody has asked it what it thinks about hunting.", rates => rates.SpawnRate.AnimalRate,
      [new Link(IdOf(BuildingType.Hunting), PriceOf(BuildingType.Hunting)), new Link(IdOf(TroopType.Polytaur), "Elyrion only"), new Link(IdOf(BuildingType.Sanctuary), "Elyrion only")]);
    yield return Resource(Land.Ore, "It shines between the rocks of some mountains.", rates => rates.SpawnRate.MineralRate, [new Link(IdOf(BuildingType.Mine), PriceOf(BuildingType.Mine))]);
    yield return Resource(Land.Fish, "Two of them, always together, in the water next to land.", rates => rates.SpawnRate.FishRate, [new Link(IdOf(BuildingType.Fishing), PriceOf(BuildingType.Fishing))]);
    yield return Write(Land.Starfish, "Resource", "A star that has fallen into the sea and has decided to stay.", "coins stars money sea",
      new Section("What to do with it", new Words($"A unit that starts its turn there picks it up: {TileActions.STARFISH_STARS}✪, for the rest of its turn. It can sail there, swim, fly, or walk if the sea is frozen."), new Cards([ToTech(TechIds.NAVIGATION, null)])),
      new Section("Where it is", new Cards([new Link(IdOf(Land.Ocean)), new Link(IdOf(Land.Water))])));
    yield return Write(Land.Kelp, "Resource", "A forest that has moved to the open sea. Most people sail around it. Aquarion saw a field.", "crop sea aquarion harvest people",
      new Section("What to do with it", new Cards([new Link(IdOf(BuildingType.AquaFarm), PriceOf(BuildingType.AquaFarm))])),
      new Section("Where it is", new Words("In the open sea, not far from cities and villages, and only in matches with somebody who can use it."), new Cards([new Link(IdOf(Land.Ocean)), new Link(IdOf(TribeType.Aquarion))])));

    yield return Write(Land.Village, "Place", "A few houses, and nobody who rules them. Yet.", "town capture take",
      new Section("What to do with it", new Words("Bring a unit here, wait for your next turn, and take it: it becomes a city of yours, with the land around it."), new Cards([new Link(Lessons.VILLAGES), new Link(IdOf(Land.City))])),
      new Section("Where it is", new Words("There are a couple not far from every capital, and never two next to each other.")));
    yield return Write(Land.City, "Place", "It pays you, feeds your units and defends them. The match is about these.", "town capital level population people",
      new Section("What it gives", new Fact("Coins", "every turn, as many as its level, and one more if it's your capital"), new Fact("Units", "it has room for one more than its level"), new Fact("Land", "everything next to it, and more later")),
      new Section("What makes it grow", new Words("People. For the next level it needs one more than its level is now."), new Cards([new Link(Lessons.GROWING), new Link(Lessons.GIFTS)])),
      new Section("When an enemy walks in", new Words("As long as they stand there you get no coins from it. On their next turn it can be theirs.")));
    yield return Write(Land.Ruin, "Place", "Something was here before all of you. Some of it is still inside.", "temple treasure explore examine",
      new Section("What to do with it", new Words("A unit that starts its turn there can look inside. It finds one of these:"),
        new Fact("Coins", $"{TileActions.RUIN_STARS} of them"), new Fact("Knowledge", "a technology that you could learn next, for free"), new Fact("People", "three more in your capital"), new Fact("An explorer", "who goes and turns over the land around"), new Fact("A veteran", "who has waited there for you"), new Fact("A sunken city", "always, if Aquarion look into a ruin at sea that is far from other cities: it comes up again, and it's theirs")),
      new Section("Who feels them", new Words("They see bellflowers grow around it, even while the tile is face down:"), new Cards([new Link(IdOf(TribeType.Elyrion))])));
    yield return Write(Land.Lighthouse, "Place", "One in each corner of the map. The light is always on, and nobody has ever met the keeper.", "corner explore",
      new Section("What it does", new Words("Finding one brings a new person to your capital, no matter who has been there before. Everybody who has found it adds a floor, in their own color."), new Cards([new Link(IdOf(BuildingType.EyeOfGod), "For all four")])),
      new Section("When there are none", new Words("A match without fog has nothing to discover, and no lighthouses.")));
    yield return Write(Land.Fog, "Place", "Tiles that lie face down. Anything could be there.", "clouds hidden unexplored map explore",
      new Section("What it does", new Words("Nobody walks through what they can't see.")),
      new Section("What gets through", new Fact("Smoke", "an enemy sits in a city there. Whose city, and which enemy, is hard to say from here"), new Fact("Bellflowers", "a ruin, if you have the ears of an Elyrion")),
      new Section("How to turn it over", new Fact("Any unit", "sees the tiles next to it, wherever it goes"), new Fact("Mountains", "let it see two tiles away"), new Fact("Scouts", "see two tiles away from everywhere"), new Fact("Explorers", "come out of cities and ruins, and walk where nobody has been")),
      new Section("Where to go next", new Cards([new Link(Lessons.FOG), new Link(IdOf(Land.Ruin)), new Link(IdOf(Land.Lighthouse))])));

    yield return Write(Land.Ice, "Cover", "Water that stands still. Wherever Polaris settle it's everywhere, and the land freezes with it.", "frozen freeze polaris",
      new Section("What it does", new Fact("On foot", "anybody can cross it"), new Fact("By ship", "nobody gets through, but the crew can get off on it"), new Fact("On skates", "one goes a tile farther"), new Fact("With Polarism", "so does everybody else in the tribe")),
      new Section("How to break it", new Words("A unit with its turn ahead breaks all of it at once, on every tile around. It only holds below somebody who would fall in. Polaris don't do that to it.")),
      new Section("Who brings it", new Cards([new Link(IdOf(TroopType.Mooni)), new Link(IdOf(TroopType.Gaami))])),
      new Section("What fits there", new Cards([new Link(IdOf(BuildingType.Outpost)), new Link(IdOf(BuildingType.IceBank)), new Link(IdOf(BuildingType.IceTemple))], Small: true)));
    yield return Write(Land.Flooded, "Cover", "It was dry until somebody with fins walked by. Now it's land and sea at the same time.", "water aquarion bubble drain flood ship",
      new Section("Who goes there",
        new Fact("On foot", "it's a field like any other, or a forest"),
        new Fact("With fins", "nothing stops them, not even trees"),
        new Fact("In a bubble", "with Waterways they leave it a tile faster, until somebody hits them or they touch dry land"),
        new Fact("By ship", "one tile a turn. The crew gets off when you say so")),
      new Section("Who brings it", new Cards([new Link(IdOf(TribeType.Aquarion)), new Link(IdOfTech("waterways")), new Link(IdOf(TroopType.Crab)), new Link(IdOf(TroopType.Puffer))], Small: true)),
      new Section("How to get rid of it", new Words("Anybody else can drain the tile below a unit that has its turn ahead. No roads until then.")));
    yield return Write(Land.Spores, "Cover", "Where something poisoned has died, the ground doesn't look the same.", "poison cymanti mushrooms",
      new Section("What it does", new Words("Nothing, unless there are Cymanti around: they can grow fungi there, even in a forest."), new Cards([new Link(IdOf(BuildingType.Fungi)), new Link(IdOf(TribeType.Cymanti))])));
  }

  private static RuleEntry Write(Land land, string kind, string story, string keywords, params Section[] sections) =>
    new(IdOf(land), Chapter.Land, NameOf(land), kind, story) { Keywords = keywords, Sections = sections };

  private RuleEntry Resource(Land land, string story, Func<Tribe, float> rate, Link[] uses) {
    var lovers = _tribeTypes.Where(tribe => _tribes[tribe] is not null).OrderByDescending(tribe => rate(_tribes[tribe]!)).TakeWhile(tribe => rate(_tribes[tribe]!) >= PLENTY).Take(MOST_TRIBES);
    return Write(land, "Resource", story, "resource harvest people", new Section("What to do with it", new Cards(uses)), new Section("Who has more of it", new Cards([.. lovers.Select(tribe => new Link(IdOf(tribe)))], Small: true)));
  }

  private string PriceOf(BuildingType type) => $"{Buildings[type]!.Cost}✪";

  /// <summary>What everybody can build on a kind of land, without looking for anything in it.</summary>
  private List<Link> BuiltOn(TileKind kind) => [.. _buildingTypes.Where(type => Buildings[type]?.Kind == kind &&
    Buildings[type] is { Tribe: null, Wonder: Wonder.None, RequiresResource: ResourceType.None }).Select(type => new Link(IdOf(type)))];
}
