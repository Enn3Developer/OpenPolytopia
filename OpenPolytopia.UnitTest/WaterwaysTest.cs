namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Flooded land, those who live in it, and those who want it dry again.</summary>
public class WaterwaysTest {
  private static readonly Vector2I _here = P(3, 4);
  private static readonly Vector2I _there = P(4, 4);

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  private static void SetKind(Game game, TileKind kind, params Vector2I[] positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = kind);
  }

  private static void Soak(Game game, params Vector2I[] positions) {
    foreach (var position in positions) game.SetOverlay(position, TileOverlay.Flooded);
  }

  [Fact]
  public void TestTheLandOfAquarionIsUnderWater() {
    var pieces = BuildPieces();
    var (field, forest, mountain, theirs) = (P(4, 4), P(4, 5), P(4, 6), P(5, 4));
    foreach (var (at, kind) in new[] { (field, TileKind.Field), (forest, TileKind.Forest), (mountain, TileKind.Mountain) })
      pieces.Grid.ModifyTile(at, (ref Tile t) => (t.Kind, t.Biome) = (kind, TribeType.Aquarion));
    pieces.Grid.ModifyTile(theirs, (ref Tile t) => t.Biome = TribeType.Bardur);
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Aquarion, 1), new Player(TribeType.Bardur, 2)]);
    game.Start();
    new[] { field, forest, mountain, theirs }.Select(game.GetOverlay)
      .ShouldBe([TileOverlay.Flooded, TileOverlay.Flooded, TileOverlay.None, TileOverlay.None]);
  }

  [Fact]
  public void TestEverythingThatFitsOnLandAlsoFloats() {
    var game = NewDuel(TribeType.Aquarion);
    LearnEverything(game, 1);
    var (lake, sea) = (P(2, 1), P(2, 2));
    SetKind(game, TileKind.Water, lake);
    SetKind(game, TileKind.Ocean, sea);
    // Whatever works for them stands right between the two.
    foreach (var (type, kind, feeder) in new[] {
      (BuildingType.Sawmill, TileKind.Forest, (int)ForestTileBuilding.LumberHut), (BuildingType.Forge, TileKind.Mountain, (int)MountainTileBuilding.Mine),
      (BuildingType.Windmill, TileKind.Field, (int)FieldTileBuilding.Farm), (BuildingType.Temple, TileKind.Field, 0),
    }) {
      game.Grid.ModifyTile(P(1, 2), (ref Tile t) => (t.Kind, t.Building) = (kind, feeder));
      Construction.Check(game, 1, lake, type).ShouldBe(GameActionResult.Ok, $"{type}");
      Construction.Check(game, 1, sea, type).ShouldBe(GameActionResult.Ok, $"{type}");
    }
    // What comes out of the ground needs some, and there is no road at the bottom of a lake.
    foreach (var type in new[] { BuildingType.Farm, BuildingType.LumberHut, BuildingType.Mine, BuildingType.Fruit })
      Construction.Check(game, 1, lake, type).ShouldBe(GameActionResult.WrongTile, $"{type}");
    foreach (var type in new[] { BuildingType.Road, BuildingType.Bridge, BuildingType.Port })
      game.Buildings[type]!.IsFor(TribeType.Aquarion).ShouldBeFalse($"{type}");

    var people = PeopleOf(game);
    game.Grid.ModifyTile(P(1, 2), (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Field, (int)FieldTileModifier.Crop));
    game.Build(1, P(1, 2), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, lake, BuildingType.Windmill).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, lake).ShouldBe(BuildingType.Windmill);
    Construction.Check(game, 1, sea, BuildingType.Windmill).ShouldBe(GameActionResult.BuildingAlreadyInCity);
    // It grinds like any other.
    (PeopleOf(game), Construction.LevelOf(game, lake)).ShouldBe((people + 3, 1));
    // And a market next to it earns its star.
    game.Build(1, sea, BuildingType.Market).Result.ShouldBe(GameActionResult.Ok);
    Economy.Breakdown(game, 1).Markets.ShouldBe(1);

    game.PerformTileAction(1, lake, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, lake), PeopleOf(game)).ShouldBe((null, people + 2));

    // Nobody else has got the hang of it.
    var others = NewDuel(TribeType.Kickoo);
    LearnEverything(others, 1);
    SetKind(others, TileKind.Water, lake);
    Construction.Check(others, 1, lake, BuildingType.Windmill).ShouldBe(GameActionResult.WrongTile);
  }

  [Fact]
  public void TestWaterwaysLetTheWaterIn() {
    var game = NewDuel(TribeType.Aquarion);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Mermaid);
    game.Grid.ModifyTile(_here, (ref Tile t) => t.Roads = true);
    game.PerformTileAction(1, _here, TileActionKind.Flood).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.ROADS);
    game.PerformTileAction(1, _here, TileActionKind.Flood).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(_here), game.Grid[_here].Roads, game.Troops[_here].Moved).ShouldBe((TileOverlay.Flooded, false, true));
    game.PerformTileAction(1, _here, TileActionKind.Flood).ShouldBe(GameActionResult.WrongTile);
    game.PerformTileAction(1, _here, TileActionKind.Drain).ShouldBe(GameActionResult.InvalidParameters);

    // It takes all the strength of a unit, and it runs off a mountain.
    game.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.Mermaid);
    game.MoveTroop(1, P(1, 4), P(2, 4)).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(1, P(2, 4), TileActionKind.Flood).ShouldBe(GameActionResult.TroopAlreadyActed);
    SetKind(game, TileKind.Mountain, P(5, 5));
    game.Troops.SpawnTroop(P(5, 5), 1, 0, TroopType.Mermaid);
    game.PerformTileAction(1, P(5, 5), TileActionKind.Flood).ShouldBe(GameActionResult.WrongTile);

    // Everybody else wants it dry.
    Teach(game, 2, TechIds.RIDING, TechIds.ROADS);
    game.EndTurn(1);
    game.Troops.DeleteTroop(_here);
    game.Troops.SpawnTroop(P(3, 5), 2, 0, TroopType.Warrior);
    game.PerformTileAction(2, P(3, 5), TileActionKind.Flood).ShouldBe(GameActionResult.TechLocked);
    game.PerformTileAction(2, P(3, 5), TileActionKind.Drain).ShouldBe(GameActionResult.WrongTile);
    game.MoveTroop(2, P(3, 5), _here).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(2, _here, TileActionKind.Drain).ShouldBe(GameActionResult.TroopAlreadyActed);
    game.EndTurn(2);
    game.EndTurn(1);
    game.PerformTileAction(2, _here, TileActionKind.Drain).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(_here), game.Troops[_here].Moved).ShouldBe((TileOverlay.None, true));
  }

  [Fact]
  public void TestABubbleTakesAMermaidFurther() {
    var game = NewDuel(TribeType.Aquarion);
    Soak(game, P(2, 4), _here, _there, P(5, 4));
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Mermaid);
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(_here).ShouldBe(TroopStatusFlags.None);
    NextRound(game);
    game.ReachableTiles(1, _here).ShouldNotContain(P(5, 4));

    Teach(game, 1, TechIds.ROADS);
    game.MoveTroop(1, _here, _there).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(_there).ShouldBe(TroopStatusFlags.Bubbled);
    NextRound(game);
    game.ReachableTiles(1, _there).ShouldContain(P(2, 4));
    // Two kinds of hurry don't add up.
    game.SetTroopStatus(_there, TroopStatusFlags.Bubbled | TroopStatusFlags.Boosted);
    game.ReachableTiles(1, _there).ShouldNotContain(P(1, 4));
    game.SetTroopStatus(_there, TroopStatusFlags.Bubbled);

    // It goes with the unit through open water, and bursts on dry land.
    SetKind(game, TileKind.Water, P(4, 5));
    game.MoveTroop(1, _there, P(4, 5)).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(4, 5)).ShouldBe(TroopStatusFlags.Bubbled);
    NextRound(game);
    game.MoveTroop(1, P(4, 5), P(4, 6)).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(4, 6)).ShouldBe(TroopStatusFlags.None);

    // It bursts when somebody hits it, too.
    game.SetTroopStatus(P(4, 6), TroopStatusFlags.Bubbled);
    game.Troops.SpawnTroop(P(5, 6), 2, 0, TroopType.Warrior);
    game.EndTurn(1);
    game.Attack(2, P(5, 6), P(4, 6)).Result.ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(4, 6)).ShouldBe(TroopStatusFlags.None);
  }

  [Fact]
  public void TestSharksHaveNoUseForBubbles() {
    var game = NewDuel(TribeType.Aquarion);
    Teach(game, 1, TechIds.ROADS);
    SetKind(game, TileKind.Water, P(2, 4));
    Soak(game, _here, _there);
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Shark);
    // Flooded land is as far as it gets, one tile at a time.
    game.ReachableTiles(1, P(2, 4)).ShouldContain(_here);
    game.ReachableTiles(1, P(2, 4)).ShouldNotContain(_there);
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(_here).ShouldBe(TroopStatusFlags.None);
  }

  [Fact]
  public void TestAPufferCanAimAtTheGround() {
    var game = NewDuel(TribeType.Aquarion);
    SetKind(game, TileKind.Water, _here);
    SetKind(game, TileKind.Mountain, P(5, 5));
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Puffer);
    game.Attack(1, _here, P(5, 5)).Result.ShouldBe(GameActionResult.NoTarget);
    game.Attack(1, _here, P(7, 4)).Result.ShouldBe(GameActionResult.OutOfRange);
    Combat.TargetsOf(game, 1, _here).ShouldBe([CapitalPos(game, 2)]);
    game.Grid.ModifyTile(P(5, 4), (ref Tile t) => t.Roads = true);
    var splash = game.Attack(1, _here, P(5, 4));
    (splash.Result, splash.DefenderKilled, game.GetOverlay(P(5, 4)), game.Grid[P(5, 4)].Roads).ShouldBe((GameActionResult.Ok, false, TileOverlay.Flooded, false));
    game.Attack(1, _here, P(5, 3)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
    NextRound(game);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.NoTarget);
    // Nobody waters the garden of somebody they have promised to leave alone.
    game.Grid.ModifyTile(P(4, 5), (ref Tile t) => t.Owner = 2);
    game[1]!.MetPlayers.Add(2);
    game[2]!.MetPlayers.Add(1);
    foreach (var id in new[] { 1, 2 }) Teach(game, id, TechIds.CLIMBING, TechIds.HUNTING, TechIds.STRATEGY, TechIds.DIPLOMACY);
    Combat.CanDrench(game, 1, _here, P(4, 5)).ShouldBeTrue();
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(2);
    game.Attack(1, _here, P(4, 5)).Result.ShouldBe(GameActionResult.NoTarget);
    // Nobody finds out what is in the fog by throwing water at it.
    game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(P(5, 3)));
    game.Attack(1, _here, P(5, 3)).Result.ShouldNotBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestShipsSailOverFloodedLand() {
    var game = NewDuel(TribeType.Kickoo);
    SetKind(game, TileKind.Water, P(2, 4));
    Soak(game, _here, _there);
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Warrior);
    game.Grid.ModifyTile(P(2, 4), (ref Tile t) => (t.Building, t.Owner) = ((int)WaterTileBuilding.Port, 1));
    game.Troops.DeleteTroop(P(2, 4));
    game.Troops.SpawnTroop(P(2, 5), 1, 0, TroopType.Swordsman);
    game.MoveTroop(1, P(2, 5), P(2, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(2, 4)].Type.ShouldBe(TroopType.Raft);
    NextRound(game);

    // It doesn't become a swordsman again just because the water is shallow, but it can.
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    game.Troops[_here].Type.ShouldBe(TroopType.Raft);
    game.PerformTileAction(1, _here, TileActionKind.Disembark).ShouldBe(GameActionResult.TroopAlreadyActed);
    NextRound(game);
    game.PerformTileAction(1, _here, TileActionKind.Disembark).ShouldBe(GameActionResult.Ok);
    (game.Troops[_here].Type, game.CarriedTypeAt(_here)).ShouldBe((TroopType.Swordsman, null));
    game.PerformTileAction(1, _here, TileActionKind.Disembark).ShouldBe(GameActionResult.InvalidTroopType);

    // At sea there is nowhere to go, and on dry land nobody asks.
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Raft);
    game.PerformTileAction(1, P(2, 4), TileActionKind.Disembark).ShouldBe(GameActionResult.WrongTile);
    game.MoveTroop(1, P(2, 4), P(2, 3)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(2, 3)].Type.ShouldBe(TroopType.Warrior);
  }

  [Fact]
  public void TestACrewCanPullThePlug() {
    var game = NewDuel(TribeType.Kickoo, TribeType.Aquarion);
    Soak(game, _here, _there);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Scout);
    game.PerformTileAction(1, _here, TileActionKind.Drain).ShouldBe(GameActionResult.Ok);
    // They get off with their turn behind them.
    (game.GetOverlay(_here), game.Troops[_here].Type, game.Troops[_here].Moved, game.Troops[_here].Attacked).ShouldBe((TileOverlay.None, TroopType.Warrior, true, true));
    // Whatever has nobody on board stays where it can swim.
    game.Troops.SpawnTroop(_there, 1, 0, TroopType.Raychi);
    game.PerformTileAction(1, _there, TileActionKind.Drain).ShouldBe(GameActionResult.InvalidTroopType);
  }

  [Fact]
  public void TestABridgeIsAPlaceToGetOff() {
    var game = NewDuel(TribeType.Kickoo);
    SetKind(game, TileKind.Water, _here);
    game.Grid.ModifyTile(_here, (ref Tile t) => t.Roads = true);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Raft);
    game.PerformTileAction(1, _here, TileActionKind.Disembark).ShouldBe(GameActionResult.Ok);
    game.Troops[_here].Type.ShouldBe(TroopType.Warrior);
  }

  [Fact]
  public void TestAPortOnFloodedLand() {
    var game = NewDuel(TribeType.Kickoo);
    var harbor = P(2, 2);
    Teach(game, 1, TechIds.FREE_SPIRIT);
    Construction.Check(game, 1, harbor, BuildingType.Port).ShouldBe(GameActionResult.WrongTile);
    Soak(game, harbor);
    game.Build(1, harbor, BuildingType.Port).Result.ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, harbor), Construction.IsPort(game.Grid[harbor])).ShouldBe((BuildingType.Port, true));
    Construction.Check(game, 1, harbor, BuildingType.Road).ShouldBe(GameActionResult.WrongTile);

    // Whoever goes in comes out with a ship, and nobody pulls the plug.
    game.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Warrior);
    game.MoveTroop(1, P(3, 3), harbor).ShouldBe(GameActionResult.Ok);
    game.Troops[harbor].Type.ShouldBe(TroopType.Raft);
    game.Troops.DeleteTroop(harbor);
    game.Troops.SpawnTroop(harbor, 1, 0, TroopType.Warrior);
    game.PerformTileAction(1, harbor, TileActionKind.Drain).ShouldBe(GameActionResult.WrongTile);
  }

  [Fact]
  public void TestGoodsSailOverFloodedLandToo() {
    var game = NewDuel(TribeType.Kickoo);
    var far = game.Cities.RegisterCity(P(5, 5));
    game.Grid.ModifyTile(P(5, 5), (ref Tile t) => (t.Kind, t.Modifier, t.Owner) = (TileKind.Village, (int)VillageTileModifier.City, 1));
    game.Cities.ModifyCity(far, (ref CityData c) => (c.Owner, c.Level) = (1, 1));
    foreach (var harbor in new[] { P(2, 2), P(4, 4) }) {
      Soak(game, harbor);
      game.Grid.ModifyTile(harbor, (ref Tile t) => {
        t.Owner = 1;
        Construction.Place(ref t, BuildingType.Port, game.Buildings[BuildingType.Port]!);
      });
    }
    TradeNetwork.Of(game, 1).Cities.ShouldNotContain(far);
    Soak(game, P(3, 3));
    TradeNetwork.Of(game, 1).Cities.ShouldContain(far);
  }

  [Fact]
  public void TestFertileWaters() {
    var game = NewDuel(TribeType.Aquarion);
    var (field, forest) = (P(2, 1), P(2, 2));
    SetKind(game, TileKind.Forest, forest);
    Soak(game, field, forest);
    game[1]!.Stars = 3;
    game.PerformTileAction(1, field, TileActionKind.Fertilize).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.CONSTRUCTION);
    // They grow crops without burning anything down.
    game.PerformTileAction(1, forest, TileActionKind.BurnForest).ShouldBe(GameActionResult.TechLocked);
    game.PerformTileAction(1, forest, TileActionKind.Fertilize).ShouldBe(GameActionResult.WrongTile);
    game.PerformTileAction(1, P(1, 2), TileActionKind.Fertilize).ShouldBe(GameActionResult.WrongTile);
    game.PerformTileAction(1, field, TileActionKind.Fertilize).ShouldBe(GameActionResult.Ok);
    (game.Grid[field].Kind, game.Grid[field].Modifier, game[1]!.Stars).ShouldBe((TileKind.Field, (int)FieldTileModifier.Crop, 0));
    game.PerformTileAction(1, field, TileActionKind.Fertilize).ShouldBe(GameActionResult.WrongTile);

    var others = NewDuel(TribeType.Bardur);
    Teach(others, 1, TechIds.CONSTRUCTION);
    Soak(others, field);
    others.PerformTileAction(1, field, TileActionKind.Fertilize).ShouldBe(GameActionResult.TechLocked);
  }

  [Fact]
  public void TestARevoltOfMermaids() {
    var game = NewDuel(TribeType.Aquarion);
    var target = CapitalPos(game, 2);
    game.Cities.ModifyCity(game.CityIdsOf(2).First(), (ref CityData c) => c.Level = 3);
    SetKind(game, TileKind.Ocean, target + P(-1, -1));
    game.Troops.SpawnTroop(target + P(-1, 0), 1, 0, TroopType.Scuba);
    game.Attack(1, target + P(-1, 0), target).AttackerKilled.ShouldBeTrue();
    var rebels = game.Troops.Troops().Where(e => e.Troop.Player == 1 && e.Troop.City == 0).ToList();
    rebels.ShouldNotBeEmpty();
    rebels.ShouldAllBe(rebel => rebel.Troop.Type == TroopType.MermaidDagger);
  }

  [Fact]
  public void TestALostCityRisesFromTheSea() {
    var game = NewDuel(TribeType.Aquarion);
    var ruin = P(3, 5);
    SetKind(game, TileKind.Ocean, [.. game.NeighborsOf(ruin), ruin]);
    game.Grid.ModifyTile(P(4, 6), (ref Tile t) => t.Modifier = (int)OceanTileModifier.Kelp);
    game.Grid.ModifyTile(ruin, (ref Tile t) => t.Ruin = true);
    game.Troops.SpawnTroop(ruin, 1, 0, TroopType.Mermaid);
    game.PerformTileAction(1, ruin, TileActionKind.ExamineRuin, out var reward).ShouldBe(GameActionResult.Ok);
    ((RuinReward)reward).ShouldBe(RuinReward.LostCity);
    var city = game.CityAt(ruin).ShouldNotBeNull();
    (city.Owner, city.Level, city.Wall, city.Capital).ShouldBe((1, 1, false, false));
    game.CityIdsOf(1).Count().ShouldBe(2);
    var around = game.NeighborsOf(ruin).Select(at => game.Grid[at]).ToList();
    around.ShouldAllBe(tile => tile.Kind == TileKind.Water && tile.Owner == 1);
    around.Count(tile => tile.Modifier == (int)WaterTileModifier.Fish).ShouldBe(3);

    // Somebody has come on a ship that used to belong to others. They get off as the town comes up below them.
    var afloat = NewDuel(TribeType.Aquarion);
    SetKind(afloat, TileKind.Ocean, [.. afloat.NeighborsOf(ruin), ruin]);
    afloat.Grid.ModifyTile(ruin, (ref Tile t) => t.Ruin = true);
    afloat.Troops.SpawnTroop(ruin, 1, 0, TroopType.Raft);
    afloat.ModifyTroopNote(ruin, (ref TroopNote note) => note.Carried = TroopType.Rider);
    afloat.PerformTileAction(1, ruin, TileActionKind.ExamineRuin).ShouldBe(GameActionResult.Ok);
    (afloat.Troops[ruin].Type, afloat.CarriedTypeAt(ruin)).ShouldBe((TroopType.Rider, null));
    afloat.Troops[ruin].City.ShouldBe((uint)afloat.Grid[ruin].City);

    // It wouldn't have been lost next to another one, and nobody else knows what to look for.
    foreach (var (tribe, at) in new[] { (TribeType.Aquarion, P(3, 1)), (TribeType.Kickoo, ruin) }) {
      var other = NewDuel(tribe);
      SetKind(other, TileKind.Water, at);
      other.Grid.ModifyTile(at, (ref Tile t) => t.Ruin = true);
      other.Troops.SpawnTroop(at, 1, 0, tribe == TribeType.Aquarion ? TroopType.Mermaid : TroopType.Raft);
      other.PerformTileAction(1, at, TileActionKind.ExamineRuin, out var found).ShouldBe(GameActionResult.Ok);
      ((RuinReward)found).ShouldNotBe(RuinReward.LostCity);
    }
  }
}
