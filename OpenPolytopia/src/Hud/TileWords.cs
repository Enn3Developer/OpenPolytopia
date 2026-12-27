namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What a tile is called, and everything that there is to say about it and about whoever stands on it.</summary>
internal static class TileWords {
  public const string GONE_SOON = "Gone at the end of the turn";

  /// <summary>Name of what is on the ground, cities included.</summary>
  public static string PlaceAt(ClientGameState state, Vector2I pos) => state.GetCityAt(pos) is { Owner: > 0 } ? state.CityNameAt(pos) : NameOf(state, pos);

  public static string NameOf(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return "Village";
    if (Construction.TypeAt(state, pos) is { } building) return TechCatalog.BuildingDisplayName(building);
    if (tile.Ruin) return Construction.IsParcel(state, pos) ? "Parcel" : "Ancient Ruin";
    if (TroopMovement.IsBridge(tile)) return "Bridge";
    if (TroopMovement.IsWater(tile) && state.GetOverlay(pos) == TileOverlay.Algae) return "Algae";
    return SeesSpores(state, pos) ? "Spores" : ResourceOf(tile) ?? tile.Kind.ToString();
  }

  /// <summary>What the name of the tile leaves out: how a building is doing, its ground, whatever covers it, the road.</summary>
  public static string NoteOf(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return "Bring a unit here to found a city";
    var (kind, name, overlay) = (tile.Kind.ToString(), NameOf(state, pos), state.GetOverlay(pos));
    var parts = new List<string>(4);
    if (Construction.IsDecaying(tile)) parts.Add(GONE_SOON);
    if (Construction.IsTemple(state, pos)) parts.Add($"Level {Construction.TempleLevel(state, pos)}");
    else if (Construction.LevelOf(state, pos) is > 0 and var level) parts.Add($"Level {level}");
    if (Construction.StarsAt(state, pos) is > 0 and var stars) parts.Add($"+{stars} coin{(stars == 1 ? "" : "s")} every turn");
    if (Construction.HasNectar(state, pos)) parts.Add("Fruit");
    if (name != kind) parts.Add(kind);
    if (overlay != TileOverlay.None && overlay.ToString() != name) parts.Add(overlay.ToString());
    if (tile.Roads && !TroopMovement.IsBridge(tile)) parts.Add("Road");
    if (Monuments.LighthouseAt(state, pos) != 0 && !Construction.IsLighthouse(tile)) parts.Add("Lighthouse");
    return string.Join(", ", parts);
  }

  /// <summary>What can be said about a tile that nobody has turned over yet.</summary>
  public static string NoteOfTheUnknown(ClientGameState state, Vector2I pos) =>
    state.SmokesAt(pos) ? "Smoke. Somebody is taking a city here" : state.SensesRuinAt(pos) ? "Something below it hums. A ruin, by the sound of it" : "Bring a unit closer to turn it over";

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
    if (status.HasFlag(TroopStatusFlags.Frozen)) facts.Add(("❄ Frozen", "cannot do anything this turn"));
    if (status.HasFlag(TroopStatusFlags.Poisoned)) facts.Add(("☣ Poisoned", "slower and half as good at defending, until it rests"));
    if (status.HasFlag(TroopStatusFlags.Boosted)) facts.Add(("⚡ Boosted", "+1 movement until it is attacked"));
    if (status.HasFlag(TroopStatusFlags.Bubbled)) facts.Add(("In a bubble", "+1 movement until it is attacked, or touches dry land"));
    if (troop.Veteran) facts.Add(("Veteran", $"+{TroopManager.VETERAN_HP} health"));
    if (state.GetTroopNote(pos).Tail is > 0 and var tail) facts.Add(("Tail", $"{tail} segment{(tail == 1 ? "" : "s")} behind it, and no more than one tile per turn"));
    if (CoverAt(state, pos) is { } cover) facts.Add(cover);
    facts.AddRange(TechCatalog.SkillsOf(state.Troops[troop.Type]));
    return facts;
  }

  /// <summary>What protects a unit where it stands.</summary>
  private static (string, string)? CoverAt(ClientGameState state, Vector2I pos) {
    var bonus = Combat.DefenseBonus(state, pos);
    if (state.GetTroopStatus(pos).HasFlag(TroopStatusFlags.Poisoned)) bonus *= 2f;
    if (bonus <= 1f) return null;
    var place = state.GetCityAt(pos) is { } city
      ? city.Wall ? "Behind city walls" : "In its city"
      : state.Grid[pos].Kind switch {
        TileKind.Forest => "In the forest",
        TileKind.Mountain => "On a mountain",
        TileKind.Water or TileKind.Ocean => "At sea",
        _ => "On flooded land",
      };
    return (place, $"defense ×{TechCatalog.Number(bonus)}");
  }

  public static List<(string Name, string Meaning)> FactsAboutGround(ClientGameState state, Vector2I pos) {
    var facts = new List<(string, string)>();
    var tile = state.Grid[pos];
    var isAquarion = state.TribeOf(state.MyPlayerId) == TribeType.Aquarion;
    if (state.GetCityAt(pos) is { Owner: > 0 } city) facts.AddRange(FactsAboutCity(state, tile, city));
    if (Construction.TypeAt(state, pos) is { } building && TechCatalog.BuildingHint(building) is { Length: > 0 } hint) facts.Add((TechCatalog.BuildingDisplayName(building), hint));
    if (Construction.IsDecaying(tile)) facts.Add(("Decomposing", "gone at the end of the turn, and everything it has cost comes back"));
    if (tile.Ruin) facts.Add(("Ancient Ruin", "a unit that starts its turn here can examine it"));
    if (ResourceOf(tile) == "Starfish") {
      var needed = TechCatalog.TechDisplayName(state.TechTreeOf(state.MyPlayerId).Definition.Resolve(TechIds.NAVIGATION));
      facts.Add(("Starfish", $"{TileActions.STARFISH_STARS} coins for a unit that starts its turn here, with {needed}"));
    }
    if (Construction.HasKelp(tile) && !Construction.IsAquaFarm(tile)) facts.Add(("Kelp", isAquarion ? "room for an Aqua Farm" : "only Aquarion know how to farm it"));
    if (tile.Roads) facts.Add(("Road", "from road to road units move twice as far"));
    if (Monuments.LighthouseAt(state, pos) != 0) facts.Add(("Lighthouse", "one in every corner: finding it brings people to your capital"));
    if (SeesSpores(state, pos)) facts.Add(("Spores", "fungi grow here, and get taller on their own"));
    if (Construction.HasNectar(state, pos)) facts.Add(("Fruit", "grows on the algae, and can be picked like any other"));
    switch (state.GetOverlay(pos)) {
      case TileOverlay.Ice: facts.Add(("Ice", "can be crossed on foot, not by ship")); break;
      case TileOverlay.Algae: facts.Add(("Algae", "anybody can walk on them, but only Cymanti get across without stopping")); break;
      case TileOverlay.Flooded:
        facts.Add(("Flooded", isAquarion ? "land and sea at once: your people swim through it, and ships get stuck" : "land and sea at once: units walk through it, ships get in, and one of your units can drain it"));
        break;
      case TileOverlay.Spores when !SeesSpores(state, pos): facts.Add(("Spores", "Cymanti can grow fungi here")); break;
    }
    return facts;
  }

  private static IEnumerable<(string, string)> FactsAboutCity(ClientGameState state, Tile tile, CityData city) {
    var stars = Economy.YieldOf(state, (uint)tile.City);
    yield return ("Coins", stars > city.Stars ? $"+{stars} every turn, {stars - city.Stars} from its buildings" : $"+{stars} every turn");
    if (city.Capital) yield return ("Capital", "the city to protect");
    else if (city.Connected) yield return ("Connected", "it trades with the capital: +1 population in both");
    if (city.Wall) yield return ("City wall", "units inside defend much better");
    if (city.Forge) yield return ("Workshop", "+1 coin every turn");
    if (city.Parks > 0) yield return ("Parks", $"+{city.Parks} coin{(city.Parks == 1 ? "" : "s")} every turn");
  }
}
