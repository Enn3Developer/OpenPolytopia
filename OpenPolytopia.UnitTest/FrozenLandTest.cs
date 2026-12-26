namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>What Polaris do to a world that was warm before they came.</summary>
public class FrozenLandTest {
  private static readonly Vector2I _here = P(2, 4);

  private static void SetKind(Game game, TileKind kind, params Vector2I[] positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = kind);
  }

  private static void Freeze(Game game, params Vector2I[] positions) {
    SetKind(game, TileKind.Water, positions);
    foreach (var position in positions) game.SetOverlay(position, TileOverlay.Ice);
  }

  /// <summary>A place that nobody has claimed yet, with a unit of the first player on it that has the whole turn ahead.</summary>
  private static uint Village(Game game, Vector2I at) {
    var id = game.Cities.RegisterCity(at);
    game.Grid.ModifyTile(at, (ref Tile t) => t.Kind = TileKind.Village);
    game.Troops.SpawnTroop(at, 1, 0, TroopType.Warrior);
    return id;
  }

  /// <summary>All the tiles up to a distance from another one.</summary>
  private static List<Vector2I> Around(Vector2I middle, int distance) =>
    [.. Enumerable.Range(0, 64).Select(i => P(i % 8, i / 8)).Where(at => MatchExtensions.Distance(at, middle) <= distance)];

  private static bool IsFrozen(Game game, Vector2I at) => Construction.IsFrozen(game, at);

  /// <summary>The borders of a city move out by a tile, as a reward for level 4.</summary>
  private static void GrowBorders(Game game, int player) {
    game.Cities.ModifyCity(game.CityIdsOf(player).First(), (ref CityData city) => (city.Level, city.PendingRewardLevel) = (4, 4));
    game.ChooseCityReward(player, CapitalPos(game, player), 0).ShouldBe(GameActionResult.Ok);
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestTheWaterAroundTheirCapitalIsFrozen() {
    var pieces = BuildPieces();
    foreach (var water in new[] { P(2, 1), P(2, 2), P(3, 1), P(7, 1) }) pieces.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Polaris, 1), new Player(TribeType.Kickoo, 2)]);
    game.Start();
    new[] { P(2, 1), P(2, 2), P(3, 1), P(7, 1), P(1, 2) }.Select(game.GetOverlay)
      .ShouldBe([TileOverlay.Ice, TileOverlay.Ice, TileOverlay.None, TileOverlay.None, TileOverlay.None]);
  }

  [Fact]
  public void TestWhereverTheySettleItFreezes() {
    var game = NewDuel(TribeType.Polaris, TribeType.Bardur);
    var (home, village) = (CapitalPos(game, 1), P(1, 5));
    var city = Village(game, village);
    // A strait between the two cities: one tile for each of them, and one that belongs to nobody.
    SetKind(game, TileKind.Water, P(1, 2), P(1, 3), P(1, 4));
    SetKind(game, TileKind.Ocean, P(2, 6));
    game.Grid.ModifyTile(P(0, 4), (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Forest, (int)ForestTileModifier.Animal));
    game.SetOverlay(P(1, 2), TileOverlay.Ice);
    game.Capture(1, village).Result.ShouldBe(GameActionResult.Ok);

    Around(village, 1).ShouldAllBe(at => IsFrozen(game, at));
    new[] { P(1, 4), P(2, 6) }.Select(game.GetOverlay).ShouldAllBe(overlay => overlay == TileOverlay.Ice);
    // The cold stops at the border, and doesn't take away what is there.
    (IsFrozen(game, P(1, 3)), IsFrozen(game, P(3, 5))).ShouldBe((false, false));
    (game.Grid[P(0, 4)].Kind, game.Grid[P(0, 4)].Modifier, game.Grid[P(0, 4)].Biome).ShouldBe((TileKind.Forest, (int)ForestTileModifier.Animal, TribeType.Polaris));

    // An outpost for each of them, and both cities have grown on their first day.
    game.Build(1, P(1, 2), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[city].Connected.ShouldBeFalse();
    game.Build(1, P(1, 4), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[city].Connected.ShouldBeTrue();
    game.CityIdsOf(1).Select(id => (game.Cities[id].Level, game.Cities[id].Population)).ShouldBe([(2, 0), (2, 0)]);
    game.CityAt(home).ShouldNotBeNull();
  }

  [Fact]
  public void TestNobodyElseBringsTheCold() {
    var game = NewDuel(TribeType.Bardur, TribeType.Polaris);
    Village(game, P(1, 5));
    SetKind(game, TileKind.Water, P(1, 4));
    game.Capture(1, P(1, 5)).Result.ShouldBe(GameActionResult.Ok);
    GrowBorders(game, 1);
    Around(P(1, 5), 1).Concat(Around(P(1, 1), 2)).ShouldAllBe(at => !IsFrozen(game, at));
  }

  [Fact]
  public void TestTheirBordersTakeTheColdAlong() {
    var game = NewDuel(TribeType.Polaris);
    var home = CapitalPos(game, 1);
    // Somebody has broken the ice at the gates: it isn't theirs to mend when they only want more land.
    SetKind(game, TileKind.Water, P(2, 1), P(3, 1), P(1, 3));
    GrowBorders(game, 1);
    Around(home, 2).Except(Around(home, 1)).ShouldAllBe(at => IsFrozen(game, at) && game.Grid[at].Owner == 1);
    (game.GetOverlay(P(2, 1)), game.GetOverlay(P(3, 1)), game.GetOverlay(P(1, 3))).ShouldBe((TileOverlay.None, TileOverlay.Ice, TileOverlay.Ice));
    IsFrozen(game, P(1, 4)).ShouldBeFalse();
  }

  [Fact]
  public void TestACityThatTheyTakeFreezesToItsLastTile() {
    var game = NewDuel(TribeType.Polaris, TribeType.Kickoo);
    var enemy = CapitalPos(game, 2);
    SetKind(game, TileKind.Water, P(4, 1), P(5, 1));
    game.EndTurn(1);
    GrowBorders(game, 2);
    game.EndTurn(2);
    game.Troops.DeleteTroop(enemy);
    game.Troops.SpawnTroop(enemy, 1, 0, TroopType.Warrior);
    var houses = game.Grid[enemy].Biome;
    game.Capture(1, enemy).Result.ShouldBe(GameActionResult.Ok);
    Around(enemy, 2).ShouldAllBe(at => IsFrozen(game, at) && game.Grid[at].Owner == 1);
    // Nobody rebuilds the houses only because the weather has changed.
    (game.Grid[enemy].Biome, houses).ShouldBe((TribeType.Imperius, TribeType.Imperius));
  }

  [Fact]
  public void TestTheirTreeIsMadeOfIce() {
    var game = NewDuel(TribeType.Polaris);
    var tree = game[1]!.TechTree;
    tree.ResearchedIds().ShouldBe(["frostwork"]);
    foreach (var (original, own) in new[] {
      (TechIds.SAILING, "sledding"), (TechIds.RAMMING, "ice_fishing"), (TechIds.NAVIGATION, "polar_warfare"), (TechIds.AQUATISM, "polarism")
    }) {
      tree.Definition.Resolve(original).ShouldBe(own);
      tree.Definition.OriginalOf(own).ShouldBe(original);
    }

    // They learn to fish later than the others, through a hole in the ice.
    var hole = P(2, 1);
    game.Grid.ModifyTile(hole, (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Water, (int)WaterTileModifier.Fish));
    game.SetOverlay(hole, TileOverlay.Ice);
    game.Build(1, hole, BuildingType.Fishing).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.RAMMING);
    game.Build(1, hole, BuildingType.Fishing).Result.ShouldBe(GameActionResult.Ok);

    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    Teach(game, 1, TechIds.SAILING);
    game.TrainTroop(1, capital, TroopType.IceFortress).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.NAVIGATION);
    game.TrainTroop(1, capital, TroopType.IceFortress).ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestAMooniIsNoFighter() {
    var mooni = NewDuel(TribeType.Polaris).Troops[TroopType.Mooni];
    (mooni.MaxHp, mooni.Attack, mooni.Defense, mooni.Movement, mooni.Cost).ShouldBe((10u, 0f, 1f, 1u, 5u));
    mooni.Skills.NeverPromotes().ShouldBeTrue();
  }

  [Fact]
  public void TestPolarismLetsEverybodyGlide() {
    var game = NewDuel(TribeType.Polaris);
    Freeze(game, [.. Enumerable.Range(3, 5).Select(x => P(x, 4))]);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Warrior);
    game.ReachableTiles(1, _here).ShouldNotContain(P(4, 4));
    Teach(game, 1, TechIds.AQUATISM);
    // One step more, however long the lake is, and none on land.
    var reach = game.ReachableTiles(1, _here);
    reach.ShouldContain(P(4, 4));
    reach.ShouldNotContain(P(5, 4));
    reach.ShouldNotContain(P(0, 4));

    // It's no use to those who fly, nor to anybody else.
    game.Troops.SpawnTroop(P(2, 5), 2, 0, TroopType.Warrior);
    LearnEverything(game, 2);
    game.EndTurn(1);
    game.ReachableTiles(2, P(2, 5)).ShouldNotContain(P(4, 4));
  }

  [Fact]
  public void TestASledIsAtHomeOnIce() {
    var game = NewDuel(TribeType.Polaris);
    Freeze(game, [.. Enumerable.Range(1, 6).Select(x => P(x, 4))]);
    game.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.BattleSled);
    foreach (var knowsPolarism in new[] { false, true }) {
      if (knowsPolarism) Teach(game, 1, TechIds.AQUATISM);
      var reach = game.ReachableTiles(1, P(1, 4));
      (reach.Contains(P(4, 4)), reach.Contains(P(5, 4))).ShouldBe((true, false));
    }
  }

  [Fact]
  public void TestTheBankCountsEverythingThatIsFrozen() {
    var game = NewDuel(TribeType.Polaris);
    var vault = P(2, 2);
    game.Build(1, vault, BuildingType.IceBank).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.RIDING, TechIds.ROADS, TechIds.TRADE);
    // It can stand on the ice as well.
    Freeze(game, vault);
    game.Build(1, vault, BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, vault).ShouldBe(BuildingType.IceBank);
    int Frozen() => Enumerable.Range(0, 64).Count(i => Construction.IsFrozen(game, game.Grid.IndexToGridPosition((uint)i)));
    int Interest() => Economy.Breakdown(game, 1).IceBank;

    var before = Frozen();
    before.ShouldBeLessThan(20);
    Interest().ShouldBe(0);
    // Land counts as much as water, and it doesn't matter whose it is.
    foreach (var i in Enumerable.Range(24, 20 - before)) game.Grid.ModifyTile((uint)i, (ref Tile t) => t.Biome = TribeType.Polaris);
    (Frozen(), Interest()).ShouldBe((20, 2));
    foreach (var i in Enumerable.Range(0, 64)) game.Grid.ModifyTile((uint)i, (ref Tile t) => t.Biome = TribeType.Polaris);
    Interest().ShouldBe(6);
    Construction.Check(game, 1, P(1, 2), BuildingType.IceBank).ShouldBe(GameActionResult.BuildingAlreadyInCity);

    // If the ice goes, so does the bank.
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.Warrior);
    game.PerformTileAction(2, P(3, 3), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    (game.Grid[vault].Building, Interest()).ShouldBe((0, 0));
  }

  [Theory]
  [InlineData(0, 0, 0, 20)]
  [InlineData(19, 0, 0, 1)]
  [InlineData(20, 1, 2, 20)]
  [InlineData(33, 1, 2, 7)]
  [InlineData(599, 29, 58, 1)]
  [InlineData(600, 30, 60, null)]
  [InlineData(899, 30, 60, null)]
  public void TestLevelsOfABank(int frozen, int level, int stars, int? left) {
    var game = NewDuel(TribeType.Polaris);
    var vault = P(2, 2);
    game.Grid.ModifyTile(vault, (ref Tile t) => {
      Construction.Place(ref t, BuildingType.IceBank, game.Buildings[BuildingType.IceBank]!);
      // Its books say more than anybody can see from here.
      t.SetCustomData(new SiteData { Building = BuildingType.IceBank, Frozen = (uint)Math.Max(frozen, 1) });
    });
    foreach (var i in Enumerable.Range(0, 64)) game.Grid.ModifyTile((uint)i, (ref Tile t) => (t.Biome, t.Owner) = (TribeType.Imperius, i == 18 ? 1 : 0));
    (Economy.FrozenTiles(game) - Math.Max(frozen, 1), Economy.IceBankLevel(frozen), Economy.TilesToNextIceLevel(frozen)).ShouldBe((0, level, left));
    Economy.Breakdown(game, 1).IceBank.ShouldBe(stars);
  }

  [Fact]
  public void TestABankWritesDownWhatIsFrozen() {
    var game = NewDuel(TribeType.Polaris);
    var (vault, lake) = (P(2, 2), P(5, 5));
    Teach(game, 1, TechIds.RIDING, TechIds.ROADS, TechIds.TRADE);
    uint Books() => game.Grid[vault].GetCustomData<SiteData>().Frozen;
    game.Build(1, vault, BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);
    Books().ShouldBe((uint)Around(P(0, 0), 7).Count(at => IsFrozen(game, at)));

    // Whatever anybody does to the ice is in there by the time that it's over.
    var before = Books();
    SetKind(game, TileKind.Water, lake);
    game.Troops.SpawnTroop(P(3, 5), 1, 0, TroopType.Mooni);
    game.MoveTroop(1, P(3, 5), P(4, 5)).ShouldBe(GameActionResult.Ok);
    var after = Books();
    after.ShouldBeGreaterThan(before + 1, "The land around it has frozen, too");
    after.ShouldBe((uint)Around(P(0, 0), 7).Count(at => IsFrozen(game, at)));
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(6, 6), 2, 0, TroopType.Warrior);
    game.PerformTileAction(2, P(6, 6), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    Books().ShouldBe(after - 1);

    // Without the bank there are no books.
    game.EndTurn(2);
    Teach(game, 1, TechIds.FREE_SPIRIT, TechIds.CHIVALRY);
    game.PerformTileAction(1, vault, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    game.Grid[vault].GetCustomData<SiteData>().ToULong().ShouldBe(0ul);
  }

  /// <summary>A Mooni on its walk: whatever is around it freezes, water and land, but not what belongs to somebody else.</summary>
  [Fact]
  public void TestAWalkInTheCold() {
    var game = NewDuel(TribeType.Polaris);
    var (from, to) = (P(3, 4), P(4, 4));
    SetKind(game, TileKind.Water, P(5, 3), P(5, 4));
    SetKind(game, TileKind.Forest, P(4, 3));
    game.Grid.ModifyTile(P(5, 5), (ref Tile t) => (t.Owner, t.City) = (2, (int)game.CityIdsOf(2).First()));
    game.Troops.SpawnTroop(from, 1, 0, TroopType.Mooni);
    game.MoveTroop(1, from, to).ShouldBe(GameActionResult.Ok);
    Around(to, 1).Where(at => !IsFrozen(game, at)).ShouldBe([P(5, 5)], "All of it, up to the border of the others");
    game.Grid[P(4, 3)].Kind.ShouldBe(TileKind.Forest);
  }

  /// <summary>On the ice it gets two tiles far, and leaves no gap behind.</summary>
  [Fact]
  public void TestTheColdDoesNotWaitForTheEndOfTheWay() {
    var game = NewDuel(TribeType.Polaris);
    var (from, middle, to) = (P(2, 4), P(3, 4), P(4, 4));
    Freeze(game, middle, to);
    game.Troops.SpawnTroop(from, 1, 0, TroopType.Mooni);
    game.MoveTroop(1, from, to).ShouldBe(GameActionResult.Ok);
    Around(middle, 1).Concat(Around(to, 1)).ShouldAllBe(at => IsFrozen(game, at));
  }

  [Fact]
  public void TestFreezingSomebodyIsNoPeace() {
    var game = NewDuel(TribeType.Polaris);
    Teach(game, 1, TechIds.CLIMBING, TechIds.MEDITATION);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Mooni);
    game.MoveTroop(1, _here, P(3, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
    NextRound(game);
    game[1]!.PeacefulTurns.ShouldBe(1u, "Nobody was there to mind");
    game.MoveTroop(1, P(3, 4), P(4, 4)).ShouldBe(GameActionResult.Ok);
    (game.GetTroopStatus(P(5, 4)).HasFlag(TroopStatusFlags.Frozen), game[1]!.PeacefulTurns).ShouldBe((true, 0u));
  }

  [Fact]
  public void TestATempleOfIce() {
    var game = NewDuel(TribeType.Polaris);
    var lake = P(2, 1);
    SetKind(game, TileKind.Water, lake);
    game.Buildings[BuildingType.WaterTemple]!.IsFor(TribeType.Polaris).ShouldBeFalse();
    Teach(game, 1, TechIds.AQUATISM);
    game.Build(1, lake, BuildingType.IceTemple).Result.ShouldBe(GameActionResult.WrongTile);
    game.SetOverlay(lake, TileOverlay.Ice);
    var people = PeopleOf(game);
    game.Build(1, lake, BuildingType.IceTemple).Result.ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, lake), Construction.IsTemple(game, lake), PeopleOf(game), Construction.TempleLevel(game, lake))
      .ShouldBe((BuildingType.IceTemple, true, people + 1, 1u));
    foreach (var _ in Enumerable.Range(0, 2)) NextRound(game);
    Construction.TempleLevel(game, lake).ShouldBe(2u);
    // Another one on the next lake is fine.
    Freeze(game, P(2, 2));
    Construction.Check(game, 1, P(2, 2), BuildingType.IceTemple).ShouldBe(GameActionResult.Ok);

    var points = game[1]!.Score;
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(3, 1), 2, 0, TroopType.Warrior);
    game.PerformTileAction(2, P(3, 1), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, lake), PeopleOf(game), game[1]!.Score).ShouldBe((null, people, points - 200 - Points.PERSON));
  }

  /// <summary>Everything around the unit gives way at once, with whatever has been built on it, and nothing farther away.</summary>
  [Fact]
  public void TestTheIceBreaksAllAroundAUnit() {
    var game = NewDuel(TribeType.Polaris);
    var unit = P(4, 4);
    var ring = Around(unit, 1).Where(at => at != unit).ToList();
    Freeze(game, [.. Around(unit, 2)]);
    ring.Count.ShouldBe(8);
    // Two who would fall in, one of each side, and one who swims.
    var (mine, theirs, swimmer, outpost) = (P(3, 3), P(5, 3), P(3, 5), P(5, 5));
    game.Troops.SpawnTroop(theirs, 1, 0, TroopType.Warrior);
    game.Grid.ModifyTile(outpost, (ref Tile t) => (t.Owner, t.City, t.Building) = (1, (int)game.CityIdsOf(1).First(), (int)WaterTileBuilding.Outpost));
    game.EndTurn(1);
    game.Troops.SpawnTroop(unit, 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(mine, 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(swimmer, 2, 0, TroopType.Mermaid);

    game.PerformTileAction(2, outpost, TileActionKind.BreakIce).ShouldBe(GameActionResult.NoTroop, "It's an order for a unit, not for a tile");
    game.PerformTileAction(2, unit, TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    ring.Where(at => game.GetOverlay(at) == TileOverlay.Ice).ShouldBe([mine, theirs], ignoreOrder: true);
    game.GetOverlay(unit).ShouldBe(TileOverlay.Ice, "Nobody saws off the ice that they stand on");
    Around(unit, 2).Except(Around(unit, 1)).ShouldAllBe(at => game.GetOverlay(at) == TileOverlay.Ice);
    game.Grid[outpost].Building.ShouldBe(0, "It goes down with the ice");
    (game.IsFresh(unit), game.IsFresh(mine)).ShouldBe((false, true));
    game.PerformTileAction(2, unit, TileActionKind.BreakIce).ShouldBe(GameActionResult.NothingToDo, "What is left holds");

    // Whoever swims isn't afraid of it, not even below themselves.
    Freeze(game, swimmer, P(2, 5));
    game.PerformTileAction(2, swimmer, TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(swimmer), game.GetOverlay(P(2, 5))).ShouldBe((TileOverlay.None, TileOverlay.None));
  }

  [Fact]
  public void TestWhoeverIsQuickBreaksTheIceAfterAFewSteps() {
    var game = NewDuel(TribeType.Polaris);
    Freeze(game, P(3, 4), P(3, 5));
    // The people who live from the ice don't break it, and neither does a Mooni that has changed sides.
    game.Troops.SpawnTroop(P(2, 3), 1, 0, TroopType.Warrior);
    game.PerformTileAction(1, P(2, 3), TileActionKind.BreakIce).ShouldBe(GameActionResult.InvalidParameters);
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(2, 5), 2, 0, TroopType.Mooni);
    game.PerformTileAction(2, P(2, 5), TileActionKind.BreakIce).ShouldBe(GameActionResult.InvalidParameters);

    game.Troops.SpawnTroop(P(5, 6), 2, 0, TroopType.Giant);
    game.MoveTroop(2, P(5, 6), P(4, 6)).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(2, P(4, 6), TileActionKind.BreakIce).ShouldBe(GameActionResult.TroopAlreadyActed);
    game.Troops.SpawnTroop(P(4, 2), 2, 0, TroopType.Rider);
    game.MoveTroop(2, P(4, 2), P(4, 3)).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(2, P(4, 3), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(P(3, 4)), game.GetOverlay(P(3, 5))).ShouldBe((TileOverlay.None, TileOverlay.Ice));
  }

  [Fact]
  public void TestTheColdStopsAtTheBorderAndLeavesWithThem() {
    var game = NewDuel(TribeType.Polaris, TribeType.Bardur);
    game.Troops.SpawnTroop(P(4, 2), 1, 0, TroopType.Gaami);
    game.PerformTileAction(1, P(4, 2), TileActionKind.FreezeArea).ShouldBe(GameActionResult.Ok);
    (game.Grid[P(3, 2)].Biome, game.Grid[P(5, 2)].Biome).ShouldBe((TribeType.Polaris, TribeType.Imperius));

    // Whoever takes a city of theirs gets the land back, and only the land.
    var capital = CapitalPos(game, 1);
    foreach (var at in game.NeighborsOf(capital)) game.Grid.ModifyTile(at, (ref Tile t) => t.Biome = TribeType.Polaris);
    Freeze(game, P(2, 1));
    game.EndTurn(1);
    game.Troops.DeleteTroop(capital);
    game.Troops.SpawnTroop(capital, 2, 0, TroopType.Warrior);
    game.Capture(2, capital).Result.ShouldBe(GameActionResult.Ok);
    game.NeighborsOf(capital).Select(at => game.Grid[at].Biome).ShouldAllBe(biome => biome == TribeType.Bardur);
    (game.GetOverlay(P(2, 1)), game.Grid[P(3, 2)].Biome).ShouldBe((TileOverlay.Ice, TribeType.Polaris));
  }

  [Fact]
  public void TestSpringComesToAllOfTheLandThatTheyLose() {
    var game = NewDuel(TribeType.Polaris, TribeType.Bardur);
    var home = CapitalPos(game, 1);
    SetKind(game, TileKind.Water, P(3, 3));
    foreach (var at in Around(home, 1)) game.Grid.ModifyTile(at, (ref Tile t) => t.Biome = TribeType.Polaris);
    GrowBorders(game, 1);
    game.EndTurn(1);
    game.Troops.DeleteTroop(home);
    game.Troops.SpawnTroop(home, 2, 0, TroopType.Warrior);
    game.Capture(2, home).Result.ShouldBe(GameActionResult.Ok);
    // The ice is still there until somebody breaks it, and so are the houses, but they don't make a bank any richer.
    Around(home, 2).ShouldAllBe(at => game.Grid[at].Owner == 2 && IsFrozen(game, at) == (at == P(3, 3)));
    (game.Grid[home].Biome, game.Grid[P(3, 1)].Biome).ShouldBe((TribeType.Polaris, TribeType.Bardur));
  }

  [Fact]
  public void TestAGaamiWorksForWhoeverHasItOnTheirSide() {
    var game = NewDuel(TribeType.Bardur, TribeType.Polaris);
    SetKind(game, TileKind.Water, P(4, 4));
    // A friend of theirs lives next door.
    var town = Village(game, P(2, 5));
    game.Capture(1, P(2, 5)).Result.ShouldBe(GameActionResult.Ok);
    game.Grid.ModifyTile(P(2, 5), (ref Tile t) => t.Biome = TribeType.Kickoo);
    game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Gaami);
    game.PerformTileAction(1, P(3, 4), TileActionKind.FreezeArea).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(P(4, 4)), game.Grid[P(4, 5)].Biome, game.Grid[P(4, 6)].Biome).ShouldBe((TileOverlay.Ice, TribeType.Bardur, TribeType.Imperius));
    (game.Cities[town].Owner, game.Grid[P(2, 5)].Biome).ShouldBe((1, TribeType.Kickoo));
  }

  [Fact]
  public void TestTheyWalkOverTheSeaAndDoNotSailOnIt() {
    var game = NewDuel(TribeType.Polaris);
    var port = P(3, 4);
    game.Grid.ModifyTile(port, (ref Tile t) => (t.Kind, t.Building, t.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 1));
    LearnEverything(game, 1);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Warrior);
    game.ReachableTiles(1, _here).ShouldNotContain(port);
    // The harbor of a city that they have taken is only a piece of ice to them.
    game.SetOverlay(port, TileOverlay.Ice);
    game.MoveTroop(1, _here, port).ShouldBe(GameActionResult.Ok);
    game.Troops[port].Type.ShouldBe(TroopType.Warrior);
  }

  [Fact]
  public async Task TestOnlyTheirCapitalIsFrozenInTheBeginning() {
    foreach (var (tribes, isAlone) in new[] { ((TribeType[])[TribeType.Polaris, TribeType.Oumaji, TribeType.Bardur], false), ([TribeType.Polaris, TribeType.Polaris], true) }) {
      for (var seed = 1; seed <= 4; seed++) {
        var pieces = BuildPieces();
        var grid = new Grid(16);
        var cities = new CityManager(grid);
        IPlayer[] players = [.. tribes.Select((tribe, i) => new Player(tribe, i + 1))];
        await new TerrainGeneration(grid, cities, pieces.Tribes, players, seed) { MapType = MapType.Lakes }.GenerateMapAsync();
        var capitals = cities.Cities.Where(i => grid[i].GetCustomData<CityData>() is { Capital: true } city && tribes[city.Owner - 1] == TribeType.Polaris)
          .Select(grid.IndexToGridPosition).ToList();
        for (var i = 0u; i < 256; i++) {
          var isTheirs = capitals.Exists(capital => MatchExtensions.Distance(capital, grid.IndexToGridPosition(i)) <= 1);
          if (isTheirs) grid[i].Biome.ShouldBe(TribeType.Polaris);
          else if (isAlone) grid[i].Biome.ShouldBe(TribeType.Imperius);
          else grid[i].Biome.ShouldNotBe(TribeType.Polaris);
        }
      }
    }
  }
}
