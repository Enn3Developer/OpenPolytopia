namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using Match = Common.Gameplay.Game;

/// <summary>The cards on the table can joke as much as they want, but when they give advice it has to be true.</summary>
public class SayingsTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 8;
  private static readonly Vector2I _home = new(1, 1), _enemyHome = new(6, 6);

  /// <summary>Two players far from each other on a field, everything still to be found.</summary>
  private static Match NewMatch() {
    var grid = new Grid(SIZE);
    var (cities, troops, tribes, buildings) = (new CityManager(grid), new TroopManager(SIZE), new TribeManager(), new BuildingManager());
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings()!);
    Found(grid, cities, _home, 1);
    Found(grid, cities, _enemyHome, 2);
    var match = new Match(grid, cities, troops, tribes, buildings, TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree()!), [new Player(TribeType.Imperius, 1), new Player(TribeType.Imperius, 2)]);
    match.Start();
    foreach (var player in match.Players) player.Stars = 100;
    foreach (var (index, _) in match.Troops.Troops().ToList()) match.Troops.DeleteTroop(match.Grid.IndexToGridPosition(index));
    return match;
  }

  private static void Found(Grid grid, CityManager cities, Vector2I place, int player, bool isCapital = true) {
    var id = cities.RegisterCity(place);
    foreach (var tile in Around(place).Append(place)) grid.ModifyTile(tile, (ref Tile t) => (t.Owner, t.City) = (player, (int)id));
    grid.ModifyTile(place, (ref Tile t) => (t.Kind, t.Modifier, t.Biome) = (TileKind.Village, (int)VillageTileModifier.City, TribeType.Imperius));
    cities.ModifyCity(id, (ref CityData city) => (city.Capital, city.Owner, city.Level) = (isCapital, player, 1));
  }

  private static IEnumerable<Vector2I> Around(Vector2I place) => from x in Enumerable.Range(-1, 3) from y in Enumerable.Range(-1, 3) where (x, y) != (0, 0) select place + new Vector2I(x, y);

  private static void Put(Match match, Vector2I place, TroopType type, int player = 1) => match.Troops.SpawnTroop(place, (uint)player, 0, type);
  private static void Build(Match match, BuildingType type, params Vector2I[] places) {
    foreach (var place in places) match.Grid.ModifyTile(place, (ref Tile t) => t.Building = match.Buildings[type]!.TileBuilding);
  }
  private static void Learn(Match match, params string[] ids) {
    // Whatever comes before it in its branch has to be learned first.
    foreach (var id in ids) for (var i = 0; i < 5 && !match[1]!.TechTree.HasResearched(id); i++)
      foreach (var node in Enum.GetValues<BranchType>().Select(b => match[1]!.TechTree[b]).Where(b => b.Nodes.Any(n => n.Id == id)).SelectMany(b => b.Nodes).ToList()) match[1]!.TechTree.Research(node.Id);
  }
  private static bool Sees(Match match, Vector2I place) => match[1]!.ExploredTiles.Contains(match.Grid.GridPositionToIndex(place));
  private static void ShowEverything(Match match) {
    foreach (var player in match.Players) for (var index = 0u; index < SIZE * SIZE; index++) player.ExploredTiles.Add(index);
  }
  private static void NextRound(Match match) {
    match.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    match.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>A word that is only in one piece of advice, and what makes it true.</summary>
  private static readonly (string About, Func<Match, bool> Holds)[] _proofs = [
    ("wounded", m => {
      Put(m, new(4, 4), TroopType.Warrior);
      Put(m, new(4, 5), TroopType.Warrior, 2);
      var healthy = Combat.Forecast(m, new(4, 4), new(4, 5)).Damage;
      m.Troops.ModifyTroop(new Vector2I(4, 4), (ref TroopData t) => t.Hp = 3);
      return Combat.Forecast(m, new(4, 4), new(4, 5)).Damage < healthy;
    }),
    ("two tiles away", m => {
      // Nobody strikes back at what they can't see.
      ShowEverything(m);
      Put(m, new(4, 3), TroopType.Archer);
      Put(m, new(4, 5), TroopType.Swordsman, 2);
      return Combat.Forecast(m, new(4, 3), new(4, 5)) is { Damage: > 0, Retaliation: 0 } && Combat.Forecast(m, new(4, 3), new(4, 5), 1).Retaliation > 0;
    }),
    ("nothing for a whole turn", m => {
      foreach (var place in (Vector2I[])[new(1, 2), new(4, 4)]) {
        Put(m, place, TroopType.Warrior);
        m.Troops.ModifyTroop(place, (ref TroopData t) => t.Hp = 3);
      }
      NextRound(m);
      return (m.Troops[new Vector2I(1, 2)].Hp, m.Troops[new Vector2I(4, 4)].Hp) == (7u, 5u);
    }),
    ("village", m => {
      ShowEverything(m);
      Found(m.Grid, m.Cities, new(4, 3), 0, isCapital: false);
      m.Cities.ModifyCity((uint)m.Grid[new Vector2I(4, 3)].City, (ref CityData city) => city.Level = 0);
      Put(m, new(3, 3), TroopType.Warrior);
      m.MoveTroop(1, new(3, 3), new(4, 3)).ShouldBe(GameActionResult.Ok);
      var today = m.Capture(1, new(4, 3)).Result;
      NextRound(m);
      return today == GameActionResult.TroopAlreadyActed && m.Capture(1, new(4, 3)).Result == GameActionResult.Ok;
    }),
    ("The more cities", m => m[1]!.TechTree.ComputeCost(TechIds.FISHING, 3) > m[1]!.TechTree.ComputeCost(TechIds.FISHING, 2)),
    ("Philosophy", m => {
      var before = m[1]!.TechTree.ComputeCost(TechIds.SAILING, 4);
      Learn(m, TechIds.PHILOSOPHY);
      return before == 12 && m[1]!.TechTree.ComputeCost(TechIds.SAILING, 4) == 8;
    }),
    ("Behind a wall", m => {
      m.Cities.ModifyCity((uint)m.Grid[_home].City, (ref CityData city) => city.Wall = true);
      Put(m, _home, TroopType.Warrior);
      var warrior = Combat.DefenseBonus(m, _home);
      m.Troops.DeleteTroop(_home);
      Put(m, _home, TroopType.Swordsman);
      return (warrior, Combat.DefenseBonus(m, _home)) == (4f, 1f);
    }),
    ("top of a mountain", m => {
      Learn(m, TechIds.CLIMBING);
      m.Grid.ModifyTile(new Vector2I(3, 3), (ref Tile t) => t.Kind = TileKind.Mountain);
      Put(m, new(2, 2), TroopType.Warrior);
      m.MoveTroop(1, new(2, 2), new(3, 2));
      var fromTheField = Sees(m, new(5, 3));
      NextRound(m);
      m.MoveTroop(1, new(3, 2), new(3, 3)).ShouldBe(GameActionResult.Ok);
      return !fromTheField && Sees(m, new(5, 3));
    }),
    ("Horses", m => {
      ShowEverything(m);
      Put(m, new(3, 3), TroopType.Rider);
      var free = m.ReachableTiles(1, new(3, 3)).Contains(new(5, 5));
      Put(m, new(5, 4), TroopType.Warrior, 2);
      return free && !m.ReachableTiles(1, new(3, 3)).Contains(new(5, 5));
    }),
    ("On a road", m => {
      ShowEverything(m);
      Put(m, new(3, 3), TroopType.Warrior);
      var onFoot = m.ReachableTiles(1, new(3, 3)).Contains(new(5, 3));
      foreach (var x in (int[])[3, 4, 5]) m.Grid.ModifyTile(new Vector2I(x, 3), (ref Tile t) => t.Roads = true);
      return !onFoot && m.ReachableTiles(1, new(3, 3)).Contains(new(5, 3));
    }),
    ("Connect a city", m => {
      ShowEverything(m);
      Found(m.Grid, m.Cities, new(1, 4), 1, isCapital: false);
      (int, int) People() => (m.Cities[(uint)m.Grid[_home].City].Population, m.Cities[(uint)m.Grid[new Vector2I(1, 4)].City].Population);
      var before = People();
      foreach (var y in (int[])[2, 3]) m.Grid.ModifyTile(new Vector2I(1, y), (ref Tile t) => t.Roads = true);
      NextRound(m);
      var connected = People();
      m.Grid.ModifyTile(new Vector2I(1, 2), (ref Tile t) => t.Roads = false);
      NextRound(m);
      return connected == (before.Item1 + 1, before.Item2 + 1) && People() == before;
    }),
    ("veteran", m => {
      Put(m, new(4, 4), TroopType.Warrior);
      m.Troops.ModifyTroop(new Vector2I(4, 4), (ref TroopData t) => t.Hp = 1);
      m.Troops.SetVeteran(new(4, 4));
      return TileActions.KILLS_TO_PROMOTE == 3 && m.Troops[new Vector2I(4, 4)].Hp == m.Troops[TroopType.Warrior].MaxHp + 5;
    }),
    ("Windmills", m => (m.Buildings[BuildingType.Windmill]!.AdjacentTo, m.Buildings[BuildingType.Sawmill]!.AdjacentTo, m.Buildings[BuildingType.Forge]!.AdjacentTo) == (BuildingType.Farm, BuildingType.LumberHut, BuildingType.Mine)),
    ("A market", m => {
      Build(m, BuildingType.Market, new Vector2I(4, 4));
      Build(m, BuildingType.Windmill, new(3, 4), new(5, 4));
      var few = Construction.StarsAt(m, new(4, 4));
      Build(m, BuildingType.Farm, new(2, 3), new(2, 4), new(2, 5), new(3, 3), new(3, 5), new(4, 3), new(4, 5), new(5, 3));
      return few < 8 && Construction.StarsAt(m, new(4, 4)) == 8;
    }),
    ("one unit more", _ => Training.CapacityOf(new CityData { Level = 3 }) == 4),
    ("forest you clear", m => {
      Learn(m, TechIds.FORESTRY);
      m.Grid.ModifyTile(new Vector2I(1, 2), (ref Tile t) => t.Kind = TileKind.Forest);
      var stars = m[1]!.Stars;
      return m.PerformTileAction(1, new(1, 2), TileActionKind.ClearForest) == GameActionResult.Ok && m[1]!.Stars == stars + 1;
    }),
    ("finds the others first", m => {
      Put(m, new(3, 3), TroopType.Warrior);
      m[1]!.ExploredTiles.Add(m.Grid.GridPositionToIndex(new Vector2I(4, 4)));
      var (mine, theirs) = (m[1]!.Stars, m[2]!.Stars);
      m.MoveTroop(1, new(3, 3), new(4, 4)).ShouldBe(GameActionResult.Ok);
      return (m[1]!.Stars, m[2]!.Stars) == (mine + 3, theirs);
    }),
    ("embassy", m => {
      Learn(m, TechIds.DIPLOMACY);
      m[1]!.MetPlayers.Add(2);
      m[2]!.MetPlayers.Add(1);
      m.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
      return (m.DiplomacyIncome(1), m.DiplomacyIncome(2)) == (2, 2) && AtPeace(m, true) - AtPeace(NewMatch(), false) == 4;
    }),
    ("earns nothing", m => {
      var before = Economy.Income(m, 1);
      Put(m, _home, TroopType.Warrior, 2);
      return before > 0 && Economy.Income(m, 1) == 0;
    }),
    ("catapult", m => m.Troops[TroopType.Catapult].Defense == 0f),
    ("Riders", m => {
      ShowEverything(m);
      Put(m, new(3, 3), TroopType.Rider);
      Put(m, new(5, 3), TroopType.Warrior, 2);
      m.MoveTroop(1, new(3, 3), new(4, 3)).ShouldBe(GameActionResult.Ok);
      m.Attack(1, new(4, 3), new(5, 3)).Result.ShouldBe(GameActionResult.Ok);
      return m.MoveTroop(1, new(4, 3), new(3, 3)) == GameActionResult.Ok;
    }),
    ("knight", m => {
      ShowEverything(m);
      Put(m, new(3, 3), TroopType.Knight);
      foreach (var tired in (Vector2I[])[new(3, 4), new(4, 5), new(5, 5)]) {
        Put(m, tired, TroopType.Warrior, 2);
        m.Troops.ModifyTroop(tired, (ref TroopData t) => t.Hp = 1);
      }
      return m.Attack(1, new(3, 3), new(3, 4)).Result == GameActionResult.Ok && m.Attack(1, new(3, 4), new(4, 5)).Result == GameActionResult.Ok && m.Attack(1, new(4, 5), new(5, 5)).Result == GameActionResult.Ok;
    }),
    ("Forests only protect", m => {
      m.Grid.ModifyTile(new Vector2I(4, 4), (ref Tile t) => t.Kind = TileKind.Forest);
      m.Grid.ModifyTile(new Vector2I(4, 3), (ref Tile t) => t.Kind = TileKind.Mountain);
      foreach (var y in (int[])[3, 4]) Put(m, new(4, y), TroopType.Warrior);
      (float, float) Cover() => (Combat.DefenseBonus(m, new(4, 4)), Combat.DefenseBonus(m, new(4, 3)));
      var nobody = Cover();
      Learn(m, TechIds.ARCHERY);
      var archers = Cover();
      Learn(m, TechIds.CLIMBING);
      return (nobody, archers, Cover()) == ((1f, 1f), (1.5f, 1f), (1.5f, 1.5f));
    }),
    // It grows four times after it has been built, and never again.
    ("temple", _ => Enumerable.Range(1, 60).Where(age => Construction.GrowsNow((uint)age)).SequenceEqual([2, 4, 6, 8])),
  ];

  /// <summary>What the first player earns from the second one when they are at peace.</summary>
  private static int AtPeace(Match match, bool isMatchOfTheEmbassy) {
    foreach (var (player, other) in ((int, int)[])[(1, 2), (2, 1)]) match[player]!.MetPlayers.Add(other);
    if (!isMatchOfTheEmbassy) Learn(match, TechIds.DIPLOMACY);
    match.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    match.EndTurn(1);
    match.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    return match.DiplomacyIncome(1);
  }

  [Test]
  public void TestTheAdviceIsTrue() {
    foreach (var advice in Sayings.Advice) {
      var proofs = _proofs.Where(proof => advice.Contains(proof.About, StringComparison.Ordinal)).ToList();
      proofs.Count.ShouldBe(1, $"Every piece of advice needs one proof: {advice}");
      proofs[0].Holds(NewMatch()).ShouldBeTrue(advice);
    }
    _proofs.Length.ShouldBe(Sayings.Advice.Length);
  }

  [Test]
  public void TestTheDeckIsWellMade() {
    string[] deck = [.. Sayings.Advice, .. Sayings.Humor];
    deck.Length.ShouldBeInRange(38, 48);
    deck.Distinct().Count().ShouldBe(deck.Length);
    foreach (var card in deck) {
      card.Length.ShouldBeLessThan(130, $"It has to be read at a glance: {card}");
      (char.IsUpper(card[0]) && card[^1] is '.' or '?' or '!').ShouldBeTrue($"A full sentence: {card}");
    }
    // Wherever the deck is now, two rounds later every card has been seen, and none more than three times.
    var seen = Enumerable.Range(0, deck.Length * 2).Select(_ => Sayings.Next()).GroupBy(card => card).ToDictionary(cards => cards.Key, cards => cards.Count());
    seen.Count.ShouldBe(deck.Length);
    seen.Values.Max().ShouldBeLessThanOrEqualTo(3);
  }
}
