namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Everything that Cymanti grow, and what it does to the others.</summary>
public class FungiTest {
  private static readonly Vector2I _field = P(2, 2);

  private static Game NewMatch(TribeType second = TribeType.Imperius) => NewDuel(TribeType.Cymanti, second);

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  private static void Plant(Game game, Vector2I position) {
    game.Grid.ModifyTile(position, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    game.Build(1, position, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
  }

  private static uint NewCity(Game game, Vector2I position) {
    var city = game.Cities.RegisterCity(position);
    game.Grid.ModifyTile(position, (ref Tile t) => (t.Kind, t.Modifier, t.Owner) = (TileKind.Village, (int)VillageTileModifier.City, 1));
    game.Cities.ModifyCity(city, (ref CityData c) => (c.Owner, c.Level) = (1, 1));
    return city;
  }

  private static void SetKind(Game game, TileKind kind, params Vector2I[] positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = kind);
  }

  [Fact]
  public void TestCymantiStartWithFungi() {
    var game = NewMatch();
    game[1]!.TechTree.ResearchedIds().ShouldBe(["farming"]);
    // A shaman comes along, but the next one takes some rituals.
    var capital = CapitalPos(game, 1);
    game.Troops[capital].Type.ShouldBe(TroopType.Shaman);
    game.Troops.DeleteTroop(capital);
    Teach(game, 1, TechIds.ORGANIZATION, TechIds.CLIMBING);
    game.TrainTroop(1, capital, TroopType.Shaman).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("rituals").ShouldBeTrue();
    game.TrainTroop(1, capital, TroopType.Shaman).ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestFungiGrowOnTheirOwn() {
    var game = NewMatch();
    var people = PeopleOf(game);
    Plant(game, _field);
    foreach (var level in new[] { 1, 2, 2 }) {
      (PeopleOf(game), Construction.LevelOf(game, _field)).ShouldBe((people + level, level));
      NextRound(game);
    }
    // With microbes there is room for one level more, no matter how old they are.
    Teach(game, 1, TechIds.CONSTRUCTION);
    (PeopleOf(game), Construction.LevelOf(game, _field)).ShouldBe((people + 2, 2));
    foreach (var _ in Enumerable.Range(0, 3)) {
      NextRound(game);
      (PeopleOf(game), Construction.LevelOf(game, _field)).ShouldBe((people + 3, 3));
    }
  }

  [Fact]
  public void TestMicrobesEatWhateverIsLeftToThem() {
    var game = NewMatch();
    Plant(game, _field);
    NextRound(game);
    game.PerformTileAction(1, _field, TileActionKind.Decompose).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.CONSTRUCTION, TechIds.CHIVALRY);
    // They don't tear anything down with their own hands.
    game.PerformTileAction(1, _field, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.TechLocked);
    game.PerformTileAction(1, P(2, 1), TileActionKind.Decompose).ShouldBe(GameActionResult.WrongTile);

    var (stars, people) = (game[1]!.Stars, PeopleOf(game));
    game.PerformTileAction(1, _field, TileActionKind.Decompose).ShouldBe(GameActionResult.Ok);
    // It takes them until the end of the turn, and until then nothing changes.
    (game[1]!.Stars, PeopleOf(game), Construction.TypeAt(game, _field)).ShouldBe((stars, people, BuildingType.Fungi));
    game.PerformTileAction(1, _field, TileActionKind.Decompose).ShouldBe(GameActionResult.WrongTile);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (game[1]!.Stars, PeopleOf(game), game.Grid[_field].Building).ShouldBe((stars + 5, people - 2, 0));
    Construction.IsDecaying(game.Grid[_field]).ShouldBeFalse();
    // The spores are still in the ground.
    game.EndTurn(2);
    game.Build(1, _field, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
    Construction.LevelOf(game, _field).ShouldBe(1);

    // A ruin tastes just as good, and whatever is in there as well.
    game.Grid.ModifyTile(P(2, 1), (ref Tile t) => t.Ruin = true);
    stars = game[1]!.Stars;
    game.PerformTileAction(1, P(2, 1), TileActionKind.Decompose).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1);
    (game.Grid[P(2, 1)].Ruin, game[1]!.Stars).ShouldBe((false, stars));
  }

  [Fact]
  public void TestNobodyGrowsOnMicrobes() {
    var game = NewMatch();
    Teach(game, 1, TechIds.CONSTRUCTION);
    Vector2I[] fields = [P(0, 0), P(1, 0), P(2, 0)];
    foreach (var at in fields) game.Grid.ModifyTile(at, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    var people = PeopleOf(game);
    while (game.Turn < 30) {
      foreach (var at in fields.Where(at => Construction.TypeAt(game, at) == null)) game.Build(1, at, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
      if (fields.All(at => Construction.LevelOf(game, at) == 3)) foreach (var at in fields) game.PerformTileAction(1, at, TileActionKind.Decompose).ShouldBe(GameActionResult.Ok);
      NextRound(game);
      PeopleOf(game).ShouldBe(people + fields.Sum(at => Construction.LevelOf(game, at)));
    }
    game.Cities[game.CityIdsOf(1).First()].Level.ShouldBe(4);
  }

  [Fact]
  public void TestACapturedFarmHasAlreadyFedItsCity() {
    var game = NewMatch();
    // Another city, or the match is over when the capital falls.
    var (village, capital) = (game.Cities.RegisterCity(P(4, 6)), CapitalPos(game, 2));
    game.Grid.ModifyTile(P(4, 6), (ref Tile t) => (t.Kind, t.Modifier, t.Owner) = (TileKind.Village, (int)VillageTileModifier.City, 2));
    game.Cities.ModifyCity(village, (ref CityData c) => (c.Owner, c.Level) = (2, 1));
    var farm = P(6, 0);
    game.Grid.ModifyTile(farm, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    game.EndTurn(1);
    Teach(game, 2, TechIds.FARMING);
    game[2]!.Stars = 10;
    game.Build(2, farm, BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2);
    game.Troops.DeleteTroop(capital);
    game.Troops.SpawnTroop(capital, 1, 0, TroopType.Mantis);
    game.Capture(1, capital).Result.ShouldBe(GameActionResult.Ok);
    var people = PeopleOf(game);
    int At(Vector2I city) => game.Cities[(uint)game.Grid[city].City] is var it ? it.Population + Enumerable.Range(2, it.Level - 1).Sum() : 0;
    var fed = At(capital);
    (Construction.TypeAt(game, farm), Construction.LevelOf(game, farm)).ShouldBe((BuildingType.Fungi, 2));
    for (var i = 0; i < 3; i++) NextRound(game);
    (At(capital), PeopleOf(game)).ShouldBe((fed, people));
  }

  [Fact]
  public void TestABridgeStaysWhereItIsWhenTheRuinBelowItIsEaten() {
    var game = NewMatch();
    Teach(game, 1, TechIds.CONSTRUCTION);
    game.Grid.ModifyTile(_field, (ref Tile t) => {
      (t.Kind, t.Ruin, t.Roads) = (TileKind.Water, true, true);
      t.SetCustomData(new BridgeData { Direction = BridgeDirection.Horizontal });
    });
    game.PerformTileAction(1, _field, TileActionKind.Decompose).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1);
    (game.Grid[_field].Ruin, game.Grid[_field].Roads, Construction.IsDecaying(game.Grid[_field]), game.Grid[_field].GetCustomData<BridgeData>().Direction)
      .ShouldBe((false, true, false, BridgeDirection.Horizontal));
  }

  [Fact]
  public void TestSporesTurnForestsIntoFungi() {
    var game = NewMatch();
    SetKind(game, TileKind.Forest, _field);
    Construction.Check(game, 1, _field, BuildingType.Fungi).ShouldBe(GameActionResult.WrongTile);
    game.SetOverlay(_field, TileOverlay.Spores);
    game.Build(1, _field, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
    (game.Grid[_field].Kind, game.GetOverlay(_field)).ShouldBe((TileKind.Field, TileOverlay.None));
    Construction.TypeAt(game, _field).ShouldBe(BuildingType.Fungi);
  }

  [Fact]
  public void TestFungiPoisonWhoWalksButNotWhoFlies() {
    foreach (var (type, isPoisoned) in new[] { (TroopType.Warrior, true), (TroopType.BabyDragon, false) }) {
      var game = NewMatch(TribeType.Elyrion);
      Plant(game, _field);
      game.Troops.SpawnTroop(P(3, 3), 2, 0, type);
      game.EndTurn(1);
      game.MoveTroop(2, P(3, 3), _field).ShouldBe(GameActionResult.Ok);
      game.GetTroopStatus(_field).HasFlag(TroopStatusFlags.Poisoned).ShouldBe(isPoisoned);
    }
  }

  [Fact]
  public void TestAKitonPoisonsWhoeverAttacksIt() {
    var game = NewMatch();
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Kiton);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Swordsman);
    game.EndTurn(1);
    Combat.Forecast(game, P(5, 4), P(4, 4)).PoisonsBack.ShouldBeTrue();
    game.Attack(2, P(5, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(5, 4)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();
  }

  [Fact]
  public void TestAMothLeavesPoisonBehind() {
    var game = NewMatch();
    var target = CapitalPos(game, 2);
    game.Troops.SpawnTroop(target + P(-1, 0), 1, 0, TroopType.Moth);
    game.Attack(1, target + P(-1, 0), target).AttackerKilled.ShouldBeTrue();
    game.GetTroopStatus(target).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();
  }

  [Fact]
  public void TestThereIsAlwaysStrengthLeftToExplode() {
    var game = NewMatch();
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Doomux);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Giant);
    game.Attack(1, P(4, 4), P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    var hp = game.Troops[P(5, 4)].Hp;
    game.PerformTileAction(1, P(4, 4), TileActionKind.Recover).ShouldNotBe(GameActionResult.Ok);
    game.PerformTileAction(1, P(4, 4), TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    (game.Troops[P(4, 4)].IsValid(), game.Troops[P(5, 4)].Hp < hp, game.GetOverlay(P(4, 4))).ShouldBe((false, true, TileOverlay.Spores));

    // Not when it can't move a leg, and not in the turn it was trained in.
    foreach (var isFrozen in new[] { true, false }) {
      game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Doomux);
      if (isFrozen) game.SetTroopStatus(P(3, 4), TroopStatusFlags.Frozen);
      else game.Troops.ModifyTroop(P(3, 4), (ref TroopData t) => (t.Moved, t.Attacked) = (true, true));
      game.PerformTileAction(1, P(3, 4), TileActionKind.Explode).ShouldBe(GameActionResult.TroopAlreadyActed);
      game.Troops.DeleteTroop(P(3, 4));
      game.SetTroopStatus(P(3, 4), TroopStatusFlags.None);
    }
  }

  [Fact]
  public void TestMyceliumHealsItsFriends() {
    var game = NewMatch();
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.ROADS);
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, _field).ShouldBe(BuildingType.Mycelium);
    // One for each city is enough.
    Construction.Check(game, 1, P(2, 1), BuildingType.Mycelium).ShouldBe(GameActionResult.BuildingAlreadyInCity);

    game.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(3, 2), 1, 0, TroopType.Archer);
    game.Troops.SpawnTroop(P(5, 5), 1, 0, TroopType.Warrior);
    foreach (var hurt in new[] { P(3, 3), P(3, 2), P(5, 5) }) {
      game.Troops.ModifyTroop(hurt, (ref TroopData t) => (t.Hp, t.Moved) = (3, true));
    }
    game.SetTroopStatus(P(3, 2), TroopStatusFlags.Poisoned);
    game.EndTurn(1);
    (game.Troops[P(3, 3)].Hp, game.Troops[P(3, 2)].Hp, game.Troops[P(5, 5)].Hp).ShouldBe((7u, 3u, 3u));
    game.GetTroopStatus(P(3, 2)).ShouldBe(TroopStatusFlags.None);
  }

  [Fact]
  public void TestRootsConnectCities() {
    var game = NewMatch();
    Teach(game, 1, TechIds.ROADS);
    var city = NewCity(game, P(5, 2));
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[city].Connected.ShouldBeTrue();
    var routes = TradeNetwork.Of(game, 1).Routes;
    routes.ShouldAllBe(route => route.Way == TradeWay.Roots);
    routes.Select(route => route.Tiles.Count).Order().ShouldBe([2, 4]);
    // Nobody digs through a mountain, nor below the sea.
    foreach (var y in Enumerable.Range(0, (int)SIZE)) SetKind(game, TileKind.Mountain, P(4, y));
    game.EndTurn(1);
    game.Cities[city].Connected.ShouldBeFalse();
  }

  [Fact]
  public void TestRootsGoAroundACityInTheWay() {
    var game = NewMatch();
    Teach(game, 1, TechIds.ROADS);
    var (close, far) = (P(3, 2), P(5, 2));
    foreach (var place in new[] { close, far }) NewCity(game, place);
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    var way = TradeNetwork.Of(game, 1).Routes.Single(route => route.Joins(_field, far));
    way.Tiles.Count.ShouldBe(4);
    way.Tiles.ShouldNotContain(close);
  }

  [Fact]
  public void TestAlgaeAreOnlyTheBeginning() {
    var game = NewMatch();
    var (pond, lake) = (P(2, 1), P(2, 0));
    SetKind(game, TileKind.Water, pond, lake);
    game.Build(1, pond, BuildingType.Algae).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.FISHING);
    var (stars, people) = (game[1]!.Stars, PeopleOf(game));
    game.Build(1, pond, BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    // Nobody lives there, and it isn't a building either.
    (game[1]!.Stars, PeopleOf(game), game.Grid[pond].Building, game.GetOverlay(pond)).ShouldBe((stars - 5, people, 0, TileOverlay.Algae));
    game.Build(1, pond, BuildingType.Algae).Result.ShouldBe(GameActionResult.WrongTile);

    // There is a fruit on top, once.
    Construction.HasNectar(game, pond).ShouldBeTrue();
    game.Build(1, pond, BuildingType.Fruit).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.ORGANIZATION);
    game.Build(1, lake, BuildingType.Fruit).Result.ShouldBe(GameActionResult.WrongTile);
    game.Build(1, pond, BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    (game[1]!.Stars, PeopleOf(game), game.GetOverlay(pond)).ShouldBe((stars - 7, people + 1, TileOverlay.Algae));
    game.Build(1, pond, BuildingType.Fruit).Result.ShouldBe(GameActionResult.WrongTile);

    // The roots of a mycelium hold on to them, and not to water.
    Teach(game, 1, TechIds.ROADS);
    game.Build(1, lake, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.WrongTile);
    game.Build(1, pond, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, pond), game.GetOverlay(pond)).ShouldBe((BuildingType.Mycelium, TileOverlay.Algae));
    Construction.IsMycelium(game.Grid[pond]).ShouldBeTrue();

    // What freezes over is gone, fruit and all.
    game.Build(1, lake, BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game.Troops.SpawnTroop(P(3, 0), 2, 0, TroopType.Gaami);
    game.Troops.DeleteTroop(CapitalPos(game, 1));
    game.EndTurn(1);
    game.PerformTileAction(2, P(3, 0), TileActionKind.FreezeArea).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(lake), Construction.HasNectar(game, lake)).ShouldBe((TileOverlay.Ice, false));
  }

  [Fact]
  public void TestAClathrusLivesOnTheFungiAroundIt() {
    var game = NewMatch();
    Teach(game, 1, TechIds.RIDING, TechIds.ROADS);
    Construction.Check(game, 1, P(2, 1), BuildingType.Clathrus).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.TRADE);
    game.Build(1, P(2, 1), BuildingType.Clathrus).Result.ShouldBe(GameActionResult.MissingResource);
    Plant(game, _field);
    game.Build(1, P(2, 1), BuildingType.Clathrus).Result.ShouldBe(GameActionResult.Ok);
    (Construction.StarsAt(game, P(2, 1)), Economy.Breakdown(game, 1).Markets).ShouldBe((1, 1));
    NextRound(game);
    Construction.StarsAt(game, P(2, 1)).ShouldBe(2);
    Plant(game, P(2, 0));
    Economy.Breakdown(game, 1).Markets.ShouldBe(3);
    Construction.Check(game, 1, P(1, 2), BuildingType.Clathrus).ShouldBe(GameActionResult.BuildingAlreadyInCity);
    // Cymanti have it instead of the market, a network of their own instead of roads, and no mills at all.
    foreach (var type in new[] { BuildingType.Market, BuildingType.Road, BuildingType.Bridge, BuildingType.Windmill, BuildingType.AltarOfPeace })
      game.Buildings[type]!.IsFor(TribeType.Cymanti).ShouldBeFalse($"{type}");
  }

  [Fact]
  public void TestTheCultOfCiruIsForThoseWhoConvinceTheOthers() {
    var game = NewMatch();
    Teach(game, 1, TechIds.CLIMBING, TechIds.MEDITATION);
    var tasks = Monuments.TasksOf(game, 1).Select(task => task.Wonder).ToList();
    tasks.ShouldContain(Wonder.CultOfCiru);
    tasks.ShouldNotContain(Wonder.AltarOfPeace);
    Monuments.TasksOf(game, 2).ShouldNotContain(task => task.Wonder == Wonder.CultOfCiru);

    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Shaman);
    for (var convert = 1u; convert <= 3; convert++) {
      game.Build(1, _field, BuildingType.CultOfCiru).Result.ShouldNotBe(GameActionResult.Ok);
      game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
      game.Attack(1, P(4, 4), P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
      game[1]!.Converts.ShouldBe(convert);
      game.Troops.DeleteTroop(P(5, 4));
      NextRound(game);
    }
    var people = PeopleOf(game);
    game.Build(1, _field, BuildingType.CultOfCiru).Result.ShouldBe(GameActionResult.Ok);
    (game.Grid[_field].Wonder, PeopleOf(game)).ShouldBe((Wonder.CultOfCiru, people + 3));
  }
}
