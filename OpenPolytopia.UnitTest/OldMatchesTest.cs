namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Matches that people began before every tribe got its own rules, and want to go on with.</summary>
public class OldMatchesTest {
  private const int BEFORE = 2;

  /// <summary>What a server has written down about a match.</summary>
  private static JsonNode Save(Game game) => JsonSerializer.SerializeToNode(game.ToSnapshot())!;

  private static Game Reopen(JsonNode saved) {
    var copy = saved.Deserialize<GameSnapshot>()!;
    var pieces = BuildPieces();
    var troops = new TroopManager((uint)copy.GridSize);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    return Game.Restore(copy, troops, pieces.Tribes, pieces.Buildings, pieces.TechTree);
  }

  /// <summary>A match as an older version would have written it down: with its technologies, and with its own numbers on the tiles.</summary>
  private static JsonNode Before(Game game, IEnumerable<string>? techs = null, params (Vector2I At, int Building, int Modifier)[] tiles) {
    foreach (var (at, building, modifier) in tiles)
      game.Grid.ModifyTile(at, (ref Tile t) => (t.Building, t.Modifier) = (building, modifier));
    var saved = Save(game);
    if (techs != null) Know(saved, techs);
    saved[nameof(GameSnapshot.Version)] = BEFORE;
    return saved;
  }

  private static void Know(JsonNode saved, IEnumerable<string> techs) =>
    saved[nameof(GameSnapshot.Players)]![0]![nameof(PlayerSnapshot.ResearchedTechs)] = JsonSerializer.SerializeToNode(techs);

  [Theory]
  [InlineData(TribeType.Elyrion, "forest_magic sanctuary dragon_taming", "forest_magic forestry chivalry")]
  [InlineData(TribeType.Polaris, "frostwork sledding polarism ice_fortress aquatism ice_bank", "frostwork sledding ice_fishing polar_warfare polarism trade")]
  [InlineData(TribeType.Polaris, "frostwork sledding ice_fishing polar_warfare", "frostwork sledding ice_fishing polar_warfare")]
  [InlineData(TribeType.Aquarion, "waterways tridentions fishing sailing aquaculture ramming", "riding spearing fishing marine_life aquaculture")]
  [InlineData(TribeType.Cymanti, "mycelium fungi hexapods raychi doomux roads meditation", "organization farming riding pescetism shock_tactics network rituals")]
  [InlineData(TribeType.Imperius, "organization roads chivalry", "organization roads chivalry")]
  public void TestWhatSomebodyLearnedIsNeverForgotten(TribeType tribe, string before, string after) {
    var restored = Reopen(Before(NewDuel(tribe), before.Split(' ')));
    restored[1]!.TechTree.ResearchedIds().Order().ShouldBe(after.Split(' ').Order());
  }

  [Fact]
  public void TestTheSameNameMeansSomethingElseToday() {
    // Polarism was in the place of ramming, and now it's what other people call aquatism.
    var game = NewDuel(TribeType.Polaris);
    Reopen(Before(game, ["polarism"]))[1]!.TechTree.ResearchedIds().ShouldBe(["ice_fishing"]);
    var today = Save(game);
    Know(today, ["polarism"]);
    Reopen(today)[1]!.TechTree.ResearchedIds().ShouldBe(["polarism"]);
  }

  [Fact]
  public void TestCitiesDryUp() {
    var game = NewDuel(TribeType.Kickoo, TribeType.Aquarion);
    var (capital, sea) = (CapitalPos(game, 2), P(5, 1));
    game.Grid.ModifyTile(sea, (ref Tile t) => t.Kind = TileKind.Water);
    game.Troops.DeleteTroop(capital);
    game.SetOverlay(capital, TileOverlay.Flooded);
    game.Troops.SpawnTroop(sea, 1, 0, TroopType.Raft);
    var restored = Reopen(Before(game));
    restored.GetOverlay(capital).ShouldBe(TileOverlay.None);
    // Whoever sails there gets off the ship, as everywhere else.
    restored.MoveTroop(1, sea, capital).ShouldBe(GameActionResult.Ok);
    restored.Troops[capital].Type.ShouldBe(TroopType.Warrior);
  }

  /// <summary>Until 0.4.1 the quiet turns were counted from the first one on, and not since somebody knew what they were good for.</summary>
  [Fact]
  public void TestTheQuietTurnsBeforeMeditationAreForgotten() {
    var saved = Before(NewDuel(TribeType.Kickoo));
    saved[nameof(GameSnapshot.Players)]![0]![nameof(PlayerSnapshot.PeacefulTurns)] = 12;
    var game = Reopen(saved);
    game[1]!.Stars = 100;
    foreach (var tech in new[] { TechIds.CLIMBING, TechIds.MEDITATION }) game.ResearchTech(1, tech).ShouldBe(GameActionResult.Ok);
    (game[1]!.PeacefulTurns, game[1]!.MonumentsReady & Monuments.Bit(Wonder.AltarOfPeace)).ShouldBe((0u, 0u));
  }

  [Theory]
  [InlineData(TribeType.Cymanti, false, Wonder.CultOfCiru)]
  [InlineData(TribeType.Cymanti, true, Wonder.AltarOfPeace)]
  [InlineData(TribeType.Imperius, false, Wonder.AltarOfPeace)]
  public void TestWhoeverHasEarnedAnAltarGetsWhatTheirPeopleBuildNow(TribeType tribe, bool isBuilt, Wonder expected) {
    var saved = Before(NewDuel(tribe));
    var player = saved[nameof(GameSnapshot.Players)]![0]!;
    player[nameof(PlayerSnapshot.MonumentsReady)] = Monuments.Bit(Wonder.AltarOfPeace);
    if (isBuilt) player[nameof(PlayerSnapshot.MonumentsBuilt)] = Monuments.Bit(Wonder.AltarOfPeace);
    var restored = Reopen(saved);
    restored[1]!.MonumentsReady.ShouldBe(Monuments.Bit(expected));
    if (!isBuilt) restored.Build(1, P(2, 2), Monuments.BuildingOf(expected)).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestTheLandOfCymantiIsWrittenDownAgain() {
    var game = NewDuel(TribeType.Cymanti);
    var (algae, clathrus, mycelium, fungi) = (P(2, 1), P(2, 0), P(1, 2), P(2, 2));
    foreach (var water in new[] { algae, clathrus }) game.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    game.SetOverlay(algae, TileOverlay.Algae);
    game[1]!.Stars = 7;
    for (var round = 0; round < 2; round++) {
      game.EndTurn(1);
      game.EndTurn(2);
    }
    var stars = game[1]!.Stars;
    var saved = Before(game, null, (algae, 4, 0), (clathrus, 5, 0), (mycelium, 6, 3), (fungi, 7, (int)FieldTileModifier.Crop));
    // Fungi were as tall as they were old.
    saved[nameof(GameSnapshot.BuiltTurns)] = JsonSerializer.SerializeToNode(new Dictionary<uint, uint> { [game.Grid.GridPositionToIndex(fungi)] = 2 });
    var restored = Reopen(saved);

    (restored.Grid[algae].Building, restored.GetOverlay(algae), Construction.HasNectar(restored, algae)).ShouldBe((0, TileOverlay.Algae, false));
    (restored.Grid[clathrus].Building, restored[1]!.Stars).ShouldBe((0, stars + (int)restored.Buildings[BuildingType.Clathrus]!.Cost));
    (Construction.TypeAt(restored, mycelium), restored.Grid[mycelium].Modifier).ShouldBe((BuildingType.Mycelium, 0));
    (Construction.TypeAt(restored, fungi), Construction.FungiLevel(restored, fungi)).ShouldBe((BuildingType.Fungi, 2u));

    // It only happens once, and it stays that way.
    var again = Reopen(Save(restored));
    again[1]!.Stars.ShouldBe(restored[1]!.Stars);
    Enumerable.Range(0, 64).ShouldAllBe(i => again.Grid[(uint)i].Raw == restored.Grid[(uint)i].Raw);
    Construction.FungiLevel(again, fungi).ShouldBe(2u);
  }

  [Fact]
  public void TestAnIceBankKeepsItsPlace() {
    var game = NewDuel(TribeType.Polaris);
    var restored = Reopen(Before(game, null, (P(2, 2), 6, 0)));
    Construction.TypeAt(restored, P(2, 2)).ShouldBe(BuildingType.IceBank);
    Construction.HasIceBank(restored, 1).ShouldBeTrue();
  }

  /// <summary>Until 0.4.0 only what a city had in the beginning went with it, and Polaris froze nothing but their first home.</summary>
  [Fact]
  public void TestEveryCityGetsItsLandAndPolarisGetTheirFrost() {
    var game = NewDuel(TribeType.Polaris, TribeType.Bardur);
    var (home, lost, pond, field) = (CapitalPos(game, 1), P(3, 3), P(2, 1), P(1, 2));
    game.Grid.ModifyTile(pond, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(lost, (ref Tile t) => (t.Owner, t.City) = (2, game.Grid[home].City));
    foreach (var at in game.NeighborsOf(home)) game.Grid.ModifyTile(at, (ref Tile t) => t.Biome = TribeType.Kickoo);
    game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(lost));
    var saved = Save(game);
    saved[nameof(GameSnapshot.Version)] = 3;
    var restored = Reopen(saved);
    (restored.Grid[lost].Owner, restored.Grid[lost].Biome, restored.ExploredBy(1)(restored.Grid.GridPositionToIndex(lost))).ShouldBe((1, TribeType.Polaris, true));
    (restored.GetOverlay(pond), restored.Grid[field].Biome).ShouldBe((TileOverlay.Ice, TribeType.Polaris));
    // The others don't get any colder, and nobody gets what never belonged to a city.
    restored.NeighborsOf(CapitalPos(restored, 2)).ShouldAllBe(at => restored.Grid[at].Owner == 2 && !Construction.IsFrozen(restored, at));
    restored.Grid[P(4, 4)].Owner.ShouldBe(0);

    // It only happens once: ice that somebody breaks later stays broken, however often the server starts again.
    restored.SetOverlay(pond, TileOverlay.None);
    Reopen(Save(restored)).GetOverlay(pond).ShouldBe(TileOverlay.None);
  }

  /// <summary>Whoever a farm has already fed doesn't come a second time, just because it belongs to Cymanti now.</summary>
  [Fact]
  public void TestFarmsThatComeAlongHaveFedTheirPeople() {
    var game = NewDuel(TribeType.Cymanti, TribeType.Bardur);
    var (home, farm) = (CapitalPos(game, 1), P(3, 3));
    game.Grid.ModifyTile(farm, (ref Tile t) => (t.Owner, t.City) = (2, game.Grid[home].City));
    var restored = Reopen(Before(game, null, (farm, (int)FieldTileBuilding.Farm, (int)FieldTileModifier.Crop)));
    (restored.Grid[farm].Owner, Construction.TypeAt(restored, farm)).ShouldBe((1, BuildingType.Fungi));
    Construction.FungiLevel(restored, farm).ShouldBe(restored.Buildings[BuildingType.Farm]!.Population);
  }

  [Fact]
  public void TestTheWaterRunsOffTheMountains() {
    var game = NewDuel(TribeType.Aquarion);
    game.Grid.ModifyTile(P(0, 0), (ref Tile t) => t.Kind = TileKind.Mountain);
    foreach (var at in new[] { P(0, 0), P(0, 1) }) game.SetOverlay(at, TileOverlay.Flooded);
    var restored = Reopen(Before(game));
    (restored.GetOverlay(P(0, 0)), restored.GetOverlay(P(0, 1))).ShouldBe((TileOverlay.None, TileOverlay.Flooded));
    // The land that was dry in the old match doesn't go under just because somebody opens it.
    restored.GetOverlay(P(4, 4)).ShouldBe(TileOverlay.None);
  }

  [Fact]
  public void TestConvertsAndFruitAreSaved() {
    var game = NewDuel(TribeType.Cymanti);
    game.Grid.ModifyTile(P(2, 1), (ref Tile t) => t.Kind = TileKind.Water);
    Teach(game, 1, TechIds.FISHING, TechIds.ROADS);
    game.Build(1, P(2, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(1, 2), BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Shaman);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
    game.Attack(1, P(4, 4), P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    var restored = Reopen(Save(game));
    (restored[1]!.Converts, Construction.HasNectar(restored, P(2, 1)), Construction.TypeAt(restored, P(1, 2))).ShouldBe((1u, true, BuildingType.Mycelium));
  }
}
