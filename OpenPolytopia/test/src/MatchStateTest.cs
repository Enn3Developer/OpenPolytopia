namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Maps;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What the client knows about a match, and what it can tell a player before they ask the server.</summary>
public class MatchStateTest(Node testScene) : TestClass(testScene) {
  private static readonly Vector2I _home = new(3, 3);

  [Test, Timeout(40_000)]
  public async Task TestARealMatch() {
    var grid = new Grid(11);
    var (cities, troops) = (new CityManager(grid), new TroopManager(11, GameData.Current.Troops));
    var players = new[] { new Player(TribeType.Imperius, 1), new Player(TribeType.Bardur, 2) };
    await Task.Run(new MapGenerator(grid, cities, GameData.Current.Tribes, players, seed: 42).Generate);
    var game = new Game(new Board(grid, cities, troops), GameData.Current, players);
    game.Start();
    var packet = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 99, WorldSize = 11, Turn = game.Turn, CurrentPlayer = (uint)game.CurrentPlayer,
      Players = [.. game.Players.Select(player => new GamePlayerData {
        PlayerId = (uint)player.Id, AccountId = (uint)(100 + player.Id), Name = $"Player {player.Id}", Tribe = (uint)player.Tribe, Stars = player.Stars,
        Alive = true, ResearchedTechs = [.. player.TechTree.ResearchedIds()]
      })],
      Tiles = [.. Enumerable.Range(0, 121).Select(i => grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, 121).Select(i => troops[(uint)i].Raw)]
    };
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);

    (state.GameId, state.MyPlayerId, state.IsMyTurn, state.OwnedCities(1)).ShouldBe((99ul, 1u, true, 1u));
    state.Income(1).ShouldBeGreaterThan(0);
    var capital = state.FindMyCapital().ShouldNotBeNull();
    state.Troops[capital].IsValid().ShouldBeTrue("Everybody begins with somebody at home");
    state.GetReachableTiles(capital).ShouldNotBeEmpty();
    state.UnactedUnitCount.ShouldBe(1);
    state.GetTrainOptions(capital).ShouldNotBeEmpty();
    state.GetTrainOptions(capital).ShouldAllBe(option => !option.Available, "There is only room for one in the middle of a city");
    var techs = state.GetTechTreeForMe();
    (techs.Count, techs.Count(tech => tech.Researched)).ShouldBe((25, 1));
    techs.ShouldContain(tech => tech.CanResearch && tech.CanAfford);

    state.ApplyTurnStarted(new TurnStartedPacket { GameId = 99, Turn = 1, PlayerId = 2, Update = new GameUpdate { Players = packet.Players } });
    (state.IsMyTurn, state.CurrentPlayerId).ShouldBe((false, 2u));
    state.ApplyGameOver(new GameOverPacket { GameId = 99, Winner = 1, Players = packet.Players });
    (state.Over, state.Winner).ShouldBe((true, 1u));
  }

  // Units ----------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestNextUnitGoesAroundTheBoard() {
    Vector2I first = new(1, 1), second = new(6, 3), third = new(3, 5);
    var state = new HandLaid().Seat(TribeType.Imperius).City(_home, owner: 1, isCapital: true)
      .Unit(third, TroopType.Rider).Unit(first, TroopType.Warrior).Unit(second, TroopType.Warrior).For(1);
    state.UnactedUnitCount.ShouldBe(3);
    var seen = new List<Vector2I?> { null };
    for (var i = 0; i < 4; i++) seen.Add(state.FindNextUnactedUnit(seen[^1]));
    seen.Skip(1).ShouldBe([first, second, third, first]);
  }

  /// <summary>Whoever has nowhere to go and whoever is frozen isn't waiting for orders.</summary>
  [Test]
  public void TestNobodyIsAskedToMoveWhoCanNot() {
    Vector2I corner = new(0, 0), frozen = new(3, 5), free = new(6, 6);
    var state = new HandLaid().Seat(TribeType.Imperius).City(_home, owner: 1, isCapital: true)
      .Land(new(1, 0), TileKind.Water).Land(new(0, 1), TileKind.Water).Land(new(1, 1), TileKind.Water)
      .Unit(corner, TroopType.Warrior).Unit(free, TroopType.Warrior).Unit(frozen, TroopType.Rider, status: TroopStatusFlags.Frozen).For(1);
    (state.CanUnitAct(corner), state.CanUnitAct(frozen), state.CanUnitAct(free)).ShouldBe((false, false, true));
    (state.UnactedUnitCount, state.FindNextUnactedUnit(null)).ShouldBe((1, free));
    state.GetReachableTiles(frozen).ShouldBeEmpty();
    state.GetAttackableTargets(frozen).ShouldBeEmpty();
    state.GetTroopStatus(frozen).ShouldBe(TroopStatusFlags.Frozen);
  }

  // What one can do ------------------------------------------------------------------------------------------------------------

  private static bool Offers(ClientGameState state, Vector2I at, BuildingType building) => state.GetBuildOptions(at).Any(option => option.Type == building && option.Available);
  private static bool Offers(ClientGameState state, Vector2I at, TileActionKind action) => state.GetTileActionOptions(at).Any(option => option.Action == action && option.Available);
  private static bool Offers(ClientGameState state, Vector2I city, TroopType unit) => state.GetTrainOptions(city).Any(option => option.Type == unit && option.Available);

  [Test]
  public void TestElyrionLiveAnotherLife() {
    Vector2I animals = new(2, 3), wood = new(4, 3), sea = new(3, 2);
    HandLaid Match(params string[] knows) => new HandLaid(TribeType.Elyrion).Seat(TribeType.Elyrion, knows).City(_home, owner: 1, level: 3, isCapital: true)
      .Land(animals, TileKind.Forest, city: 1, modifier: (int)ForestTileModifier.Animal).Land(wood, TileKind.Forest, city: 1).Land(sea, TileKind.Ocean, city: 1);
    var state = Match("forest_magic").For(1);
    var tree = state.GetTechTreeForMe().ToDictionary(tech => tech.Id);
    tree.Count.ShouldBe(25);
    tree.ShouldNotContainKey(TechIds.HUNTING);
    (tree["forest_magic"].Name, tree["forest_magic"].Researched).ShouldBe(("Forest Magic", true));
    (tree[TechIds.FORESTRY].CanResearch, tree[TechIds.FORESTRY].CanAfford).ShouldBe((true, true));
    tree[TechIds.FORESTRY].Description.ShouldContain("Sanctuary");
    tree[TechIds.FORESTRY].Description.ShouldNotContain("clear", Case.Insensitive, "Nobody promises them to clear a forest");
    state.GetBuildOptions(animals).ShouldNotContain(option => option.Type == BuildingType.Hunting);
    Offers(state, animals, TileActionKind.EnchantAnimal).ShouldBeTrue();
    Offers(state, wood, BuildingType.Sanctuary).ShouldBeFalse("Not yet");

    state = Match("forest_magic", "forestry", "chivalry", "fishing", "sailing", "aquatism").For(1);
    (Offers(state, wood, BuildingType.Sanctuary), Offers(state, wood, BuildingType.LumberHut)).ShouldBe((true, true));
    Offers(state, wood, TileActionKind.BurnForest).ShouldBeFalse("They would never");
    Offers(state, _home, TroopType.Knight).ShouldBeTrue();
    state.GetBuildOptions(sea).ShouldNotContain(option => option.Type == BuildingType.Port, "Ports need the coast");
    Offers(state, sea, BuildingType.WaterTemple).ShouldBeTrue();
  }

  [Test]
  public void TestEverybodyElseWorksTheirLand() {
    Vector2I field = new(2, 3), wood = new(4, 3), farm = new(3, 2);
    var state = new HandLaid().Seat(TribeType.Imperius, ["organization", "riding", "free_spirit", "chivalry", "hunting", "forestry", "spiritualism", "farming", "construction"])
      .City(_home, owner: 1, level: 2, isCapital: true).Land(field, TileKind.Field, city: 1).Land(wood, TileKind.Forest, city: 1)
      .Land(farm, TileKind.Field, city: 1, building: (int)FieldTileBuilding.Farm)
      .Unit(field, TroopType.Warrior).Unit(wood, TroopType.Warrior, isSpent: true).For(1);
    (Offers(state, field, TileActionKind.Disband), Offers(state, field, TileActionKind.GrowForest)).ShouldBe((true, true));
    state.GetTileActionOptions(wood).ShouldNotContain(option => option.Action == TileActionKind.Disband, "It has moved already");
    Offers(state, wood, TileActionKind.BurnForest).ShouldBeTrue();
    Offers(state, farm, TileActionKind.DestroyBuilding).ShouldBeTrue();
    state.GetBuildOptions(wood).ShouldNotContain(option => option.Type == BuildingType.Sanctuary, "That's for Elyrion");
  }

  [Test]
  public void TestSpecialTribesHaveThingsOfTheirOwn() {
    Vector2I spores = new(2, 3), pond = new(4, 3), sheet = new(5, 2), bomb = new(4, 2);
    Vector2I north = new(8, 2), frozenSea = new(8, 3), snow = new(7, 2), reef = new(8, 8);
    var match = new HandLaid(TribeType.Cymanti)
      .Seat(TribeType.Cymanti, ["hydrology", "organization", "farming", "riding", "pescetism", "shock_tactics"])
      .Seat(TribeType.Polaris, ["frostwork", "sledding", "ice_fishing", "polar_warfare", "trade", "hunting", "archery"])
      .Seat(TribeType.Aquarion, ["riding", "waterways", "spearing"])
      .City(_home, owner: 1, level: 3, isCapital: true).City(north, owner: 2, level: 2, isCapital: true).City(reef, owner: 3, level: 2, isCapital: true)
      .Land(spores, TileKind.Field, city: 1, cover: TileOverlay.Spores).Land(pond, TileKind.Water, city: 1)
      .Land(sheet, TileKind.Water, looksLike: TribeType.Polaris, cover: TileOverlay.Ice)
      .Land(frozenSea, TileKind.Water, city: 2, looksLike: TribeType.Polaris, cover: TileOverlay.Ice).Land(snow, TileKind.Field, city: 2, looksLike: TribeType.Polaris)
      .Unit(bomb, TroopType.Doomux);

    var cymanti = match.For(1);
    (cymanti.GetOverlay(sheet), cymanti.GetOverlay(spores)).ShouldBe((TileOverlay.Ice, TileOverlay.Spores));
    (Offers(cymanti, spores, BuildingType.Fungi), Offers(cymanti, pond, BuildingType.Algae), Offers(cymanti, _home, TroopType.Doomux)).ShouldBe((true, true, true));
    (Offers(cymanti, bomb, TileActionKind.Explode), Offers(cymanti, bomb, TileActionKind.BreakIce)).ShouldBe((true, true));
    Offers(cymanti, sheet, TileActionKind.BreakIce).ShouldBeFalse("A unit does that, and not the ice");

    var polaris = match.For(2);
    (Offers(polaris, frozenSea, BuildingType.Outpost), Offers(polaris, snow, BuildingType.IceBank), Offers(polaris, north, TroopType.IceArcher)).ShouldBe((true, true, true));
    Offers(match.For(3), reef, TroopType.Tridention).ShouldBeTrue();
    foreach (var (player, tech) in ((uint, string)[])[(1, "hydrology"), (2, "frostwork"), (3, "spearing")])
      match.For(player).GetTechTreeForMe().ShouldContain(node => node.Id == tech && node.Researched);
  }

  // What one knows -------------------------------------------------------------------------------------------------------------

  /// <summary>If the fog said what one can build somewhere, one would know what is below it.</summary>
  [Test]
  public void TestTheFogKeepsItsSecrets() {
    Vector2I corner = new(10, 10), next = new(6, 3);
    var state = new HandLaid().Seat(TribeType.Imperius, ["riding", "roads"]).City(_home, owner: 1, isCapital: true).Knows(_home, 2).For(1);
    (state.IsTileExplored(_home), state.IsTileExplored(corner), state.IsTileExplored(next)).ShouldBe((true, false, false));
    state.GetBuildOptions(corner).ShouldBeEmpty();
    state.GetTileActionOptions(corner).ShouldBeEmpty();
    state.ApplyUpdate(new GameUpdate { Tiles = [new TileUpdate { Index = HandLaid.IndexOf(next), Tile = new Tile(TileKind.Forest).Raw }], Players = [.. state.Players] });
    state.IsTileExplored(next).ShouldBeTrue("What somebody has been told about they have seen");
  }

  /// <summary>Alice and Bob play against Clara and Dario, but she has made peace with Clara.</summary>
  private static HandLaid Teams() => new HandLaid()
    .Seat(TribeType.Elyrion, ["forest_magic", "organization", "strategy", "diplomacy"], alice => (alice.TeamId, alice.Embassies, alice.PeaceAllies) = (1, [3], [3]))
    .Seat(TribeType.Oumaji, ["riding"], bob => bob.TeamId = 1)
    .Seat(TribeType.Quetzali, ["organization", "strategy", "diplomacy"], clara => (clara.TeamId, clara.Embassies, clara.PeaceAllies) = (2, [1], [1]))
    .Seat(TribeType.Vengir, ["climbing", "mining", "smithery"], dario => dario.TeamId = 2)
    .City(new(2, 2), owner: 1, level: 3, isCapital: true).City(new(2, 5), owner: 2, level: 2, isCapital: true)
    .City(new(5, 2), owner: 3, level: 3, isCapital: true).City(new(6, 4), owner: 4, level: 3, isCapital: true)
    .Unit(new(5, 4), TroopType.Cloak).Unit(new(6, 4), TroopType.Swordsman, player: 4).Unit(new(5, 2), TroopType.Defender, player: 3);

  [Test]
  public void TestFriendsAndTreaties() {
    var state = Teams().For(1);
    (state.AreTeammates(1, 2), state.AreTeammates(1, 3)).ShouldBe((true, false));
    (state.AreAllies(1, 2), state.AreAllies(1, 3), state.AreAllies(1, 4)).ShouldBe((true, true, false));
    state.HasEmbassy(1, 3).ShouldBeTrue();
    state.DiplomacyIncome(1).ShouldBeGreaterThan(0);
    (state.CanEstablishEmbassy(2), state.CanEstablishEmbassy(3), state.CanEstablishEmbassy(4)).ShouldBe((false, false, true), "Not with one's own team, and one is enough");
    (state.CanOfferPeace(3), state.CanOfferPeace(4)).ShouldBe((false, true));
    (state.CanBreakPeace(2), state.CanBreakPeace(3)).ShouldBe((false, true));
  }

  [Test]
  public void TestACloakKnowsWhatItWouldSteal() {
    var state = Teams().For(1);
    var loot = state.GetInfiltratePreview(new(5, 4), new(6, 4)).ShouldNotBeNull();
    (loot.StealStars, loot.RebelCount).ShouldSatisfyAllConditions(() => loot.StealStars.ShouldBeGreaterThan(0), () => loot.RebelCount.ShouldBeGreaterThan(0));
    state.GetInfiltratePreview(new(5, 4), new(5, 2)).ShouldBeNull("One doesn't do that to somebody one is at peace with");
  }

  [Test]
  public void TestSpectatorsOnlyWatch() {
    var state = Teams().ForSpectator();
    (state.IsSpectator, state.IsMyTurn, state.CanEstablishEmbassy(4)).ShouldBe((true, false, false));
    state.GetReachableTiles(new(5, 4)).ShouldBeEmpty();
    state.GetAttackableTargets(new(5, 4)).ShouldBeEmpty();
    state.GetBuildOptions(new(2, 2)).ShouldBeEmpty();
    state.GetTileActionOptions(new(2, 2)).ShouldBeEmpty();
  }
}
