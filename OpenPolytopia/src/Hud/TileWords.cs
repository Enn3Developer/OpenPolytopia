namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What a tile is called, and everything that there is to say about it and about whoever stands on it.</summary>
internal static class TileWords {
  public const string GONE_SOON = "Gone when the turn ends";

  /// <summary>Name of what is on the ground, cities included.</summary>
  public static string PlaceAt(ClientGameState state, Vector2I pos) => state.GetCityAt(pos) is { Owner: > 0 } ? state.CityNameAt(pos) : NameOf(state, pos);

  public static string NameOf(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return "Village";
    if (Construction.TypeAt(state, pos) is { } building) return BuildingWords.NameOf(building);
    if (tile.Ruin) return Construction.IsParcel(state, pos) ? "Parcel" : "Ancient Ruin";
    if (TroopMovement.IsBridge(tile)) return "Bridge";
    if (TroopMovement.IsWater(tile) && state.GetOverlay(pos) == TileOverlay.Algae) return "Algae";
    return SeesSpores(state, pos) ? "Spores" : ResourceOf(tile) ?? tile.Kind.ToString();
  }

  /// <summary>What the name of the tile leaves out: how a building is doing, its ground, whatever covers it, the road.</summary>
  public static string NoteOf(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return "Move a unit here to found a city";
    var (kind, name, overlay) = (tile.Kind.ToString(), NameOf(state, pos), state.GetOverlay(pos));
    var parts = new List<string>(4);
    if (Construction.IsDecaying(tile)) parts.Add(GONE_SOON);
    if (Construction.IsTemple(state, pos)) parts.Add($"Level {Construction.TempleLevel(state, pos)}");
    else if (Construction.LevelOf(state, pos) is > 0 and var level) parts.Add($"Level {level}");
    if (Construction.StarsAt(state, pos) is > 0 and var stars) parts.Add($"+{stars} coin{(stars == 1 ? "" : "s")} per turn");
    if (Construction.HasNectar(state, pos)) parts.Add("Fruit");
    if (name != kind) parts.Add(kind);
    if (overlay != TileOverlay.None && overlay.ToString() != name) parts.Add(overlay.ToString());
    if (tile.Roads && !TroopMovement.IsBridge(tile)) parts.Add("Road");
    if (Monuments.LighthouseAt(state, pos) != 0 && !Construction.IsLighthouse(tile)) parts.Add("Lighthouse");
    return string.Join(", ", parts);
  }

  /// <summary>What can be said about a tile that nobody has turned over yet.</summary>
  public static string NoteOfTheUnknown(ClientGameState state, Vector2I pos) =>
    state.SmokesAt(pos) ? "Smoke: someone is taking a city here" : state.SensesRuinAt(pos) ? "Something below it hums. A ruin, by the sound of it" : "Bring a unit closer to clear the fog";

  /// <summary>Where the others see crops, Cymanti see something to plant fungi on.</summary>
  private static bool SeesSpores(ClientGameState state, Vector2I pos) =>
    state.MyPlayerId != 0 && state.TribeOf(state.MyPlayerId) == TribeType.Cymanti && Construction.HasSpores(state, pos);

  private static string? ResourceOf(Tile tile) => (tile.Kind, tile.Modifier) switch {
    (TileKind.Field, (int)FieldTileModifier.Crop) => "Crop",
    (TileKind.Field, (int)FieldTileModifier.Fruit) => "Fruit",
    (TileKind.Mountain, (int)MountainTileModifier.Ore) => "Ore",
    (TileKind.Forest, (int)ForestTileModifier.Animal) => "Animal",
    (TileKind.Water or TileKind.Ocean, (int)WaterTileModifier.Fish) => "Fish",
    (TileKind.Water or TileKind.Ocean, (int)WaterTileModifier.Star) => "Starfish",
    (TileKind.Ocean, (int)OceanTileModifier.Kelp) => "Kelp",
    _ => null,
  };

  /// <summary>The entry of the rulebook about a tile: the unit on it, or what is on the ground, with the same name that the panel shows.</summary>
  public static string SubjectAt(ClientGameState state, Vector2I pos, bool ground) {
    if (!state.IsTileExplored(pos)) return Almanac.IdOf(Land.Fog);
    if (!ground && state.Troops[pos] is var troop && troop.IsValid()) return Almanac.IdOf(troop.Type);
    if (state.GetCityAt(pos) is { Owner: > 0 }) return Almanac.IdOf(Land.City);
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return Almanac.IdOf(Land.Village);
    if (Monuments.LighthouseAt(state, pos) != 0) return Almanac.IdOf(Land.Lighthouse);
    if (Construction.TypeAt(state, pos) is { } building) return Almanac.IdOf(building);
    if (TroopMovement.IsBridge(tile)) return Almanac.IdOf(BuildingType.Bridge);
    if (tile.Ruin) return Almanac.IdOf(Land.Ruin);
    if (SeesSpores(state, pos)) return Almanac.IdOf(Land.Spores);
    return state.GetOverlay(pos) switch {
      TileOverlay.Ice => Almanac.IdOf(Land.Ice),
      TileOverlay.Flooded => Almanac.IdOf(Land.Flooded),
      TileOverlay.Algae => Almanac.IdOf(BuildingType.Algae),
      // Names of what grows on the ground, and of the ground itself, are the ones of the entries.
      _ => Almanac.IdOf(Enum.Parse<Land>(ResourceOf(tile) ?? tile.Kind.ToString())),
    };
  }

  // Details, only for those who ask --------------------------------------------------------------------------------

  public static List<(string Name, string Meaning)> FactsAboutUnit(ClientGameState state, Vector2I pos) {
    var facts = new List<(string, string)>();
    var troop = state.Troops[pos];
    var status = state.GetTroopStatus(pos);
    if (status.HasFlag(TroopStatusFlags.Frozen)) facts.Add(("❄ Frozen", "can't act this turn"));
    if (status.HasFlag(TroopStatusFlags.Poisoned)) facts.Add(("☣ Poisoned", "slower, with half the defense, until it heals"));
    if (status.HasFlag(TroopStatusFlags.Boosted)) facts.Add(("⚡ Boosted", "+1 movement until attacked"));
    if (status.HasFlag(TroopStatusFlags.Bubbled)) facts.Add(("In a bubble", "+1 movement until it's attacked or touches dry land"));
    if (troop.Veteran) facts.Add(("Veteran", $"+{TroopManager.VETERAN_HP} health"));
    if (state.GetTroopNote(pos).Tail is > 0 and var tail) facts.Add(("Tail", $"{tail} segment{(tail == 1 ? "" : "s")} behind it, 1 tile per turn at most"));
    if (CoverAt(state, pos) is { } cover) facts.Add(cover);
    facts.AddRange(UnitWords.SkillsOf(state.Troops[troop.Type]));
    return facts;
  }

  /// <summary>What protects a unit where it stands.</summary>
  private static (string, string)? CoverAt(ClientGameState state, Vector2I pos) {
    var bonus = Combat.DefenseBonus(state, pos);
    if (state.GetTroopStatus(pos).HasFlag(TroopStatusFlags.Poisoned)) bonus *= 2f;
    if (bonus <= 1f) return null;
    var place = state.GetCityAt(pos) is { } city
      ? city.Wall ? "Behind a city wall" : "Inside a city"
      : state.Grid[pos].Kind switch {
        TileKind.Forest => "In a forest",
        TileKind.Mountain => "On a mountain",
        TileKind.Water or TileKind.Ocean => "At sea",
        _ => "On flooded land",
      };
    return (place, $"defense ×{Phrases.Number(bonus)}");
  }

  public static List<(string Name, string Meaning)> FactsAboutGround(ClientGameState state, Vector2I pos) {
    var facts = new List<(string, string)>();
    var tile = state.Grid[pos];
    var isAquarion = state.TribeOf(state.MyPlayerId) == TribeType.Aquarion;
    if (state.GetCityAt(pos) is { Owner: > 0 } city) facts.AddRange(FactsAboutCity(state, tile, city));
    if (Construction.TypeAt(state, pos) is { } building && BuildingWords.HintOf(building) is { Length: > 0 } hint) facts.Add((BuildingWords.NameOf(building), hint));
    if (Construction.IsDecaying(tile)) facts.Add(("Decomposing", "fades away at turn's end and refunds every coin"));
    if (tile.Ruin) facts.Add(("Ancient Ruin", "a unit that starts its turn here can examine it"));
    if (ResourceOf(tile) == "Starfish") {
      var needed = TechWords.NameOf(state.TechTreeOf(state.MyPlayerId).Definition.Resolve(TechIds.NAVIGATION));
      facts.Add(("Starfish", $"pays {TileActions.STARFISH_STARS} coins to a unit that starts its turn here; needs {needed}"));
    }
    if (Construction.HasKelp(tile) && !Construction.IsAquaFarm(tile)) facts.Add(("Kelp", isAquarion ? "ready for an Aqua Farm" : "pretty, but only Aquarion can farm it"));
    if (tile.Roads) facts.Add(("Road", "units move twice as far from road to road"));
    if (Monuments.LighthouseAt(state, pos) != 0) facts.Add(("Lighthouse", "one per map corner; find it to bring one person to your capital"));
    if (SeesSpores(state, pos)) facts.Add(("Spores", "fungi grow here and get taller on their own"));
    if (Construction.HasNectar(state, pos)) facts.Add(("Fruit", "grows on algae; harvest it like any other fruit"));
    switch (state.GetOverlay(pos)) {
      case TileOverlay.Ice: facts.Add(("Ice", "walk across on foot; ships can't pass")); break;
      case TileOverlay.Algae: facts.Add(("Algae", "any unit can walk here, but only Cymanti cross without stopping")); break;
      case TileOverlay.Flooded:
        facts.Add(("Flooded", isAquarion ? "both land and sea; Aquarion swim through, but ships get stuck" : "counts as land and sea; units walk through, ships can enter, and your units can drain it"));
        break;
      case TileOverlay.Spores when !SeesSpores(state, pos): facts.Add(("Spores", "only Cymanti can grow fungi here")); break;
    }
    return facts;
  }

  private static IEnumerable<(string, string)> FactsAboutCity(ClientGameState state, Tile tile, CityData city) {
    var stars = Economy.YieldOf(state, (uint)tile.City);
    yield return ("Coins", stars > city.Stars ? $"+{stars} per turn ({stars - city.Stars} from buildings)" : $"+{stars} per turn");
    if (city.Capital) yield return ("Capital", "the city to protect");
    else if (city.Connected) yield return ("Connected", "trades with the capital; +1 person in both cities");
    if (city.Wall) yield return ("City wall", "units with Fortify get 4× defense here");
    if (city.Forge) yield return GiftWords.Of(2, 0, TroopType.Giant);
    if (city.Parks > 0) yield return ("Parks", $"+{city.Parks} coin{(city.Parks == 1 ? "" : "s")} per turn");
  }
}
