namespace OpenPolytopia;

using System.Text.Json;
using System.Text.Json.Nodes;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

public class MegaQaIntegrationTest {
  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };
  private static readonly Vector2I[] _neighbors = [
    new(-1, -1), new(0, -1), new(1, -1),
    new(-1, 0), new(1, 0),
    new(-1, 1), new(0, 1), new(1, 1),
  ];

  [Fact]
  public async Task TestOnlineElyrionVsImperiusMatchAndRestart() {
    using var db = new TempDatabase();
    ulong gameId;
    string elyrionToken, imperiusToken;
    Vector2I capitalPos;
    GameStatePacket beforeRestart;
    GameStatePacket beforeRestartImperius;
    var enchantedAnimal = false;
    var builtSanctuary = false;
    var builtLumberHut = false;
    Vector2I? enchantedPos = null;
    Vector2I? sanctuaryPos = null;
    Vector2I? lumberHutPos = null;

    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var elyrion = await first.RegisterAsync("elyrion_qa");
      using var imperius = await first.RegisterAsync("imperius_qa");
      (elyrionToken, imperiusToken) = (elyrion.Token, imperius.Token);

      gameId = await CreateTribeMatchAsync(elyrion, imperius, TribeType.Elyrion, TribeType.Imperius);
      var state = await elyrion.GetStateAsync(gameId);
      state.Result.ShouldBe(GameActionResult.Ok);
      state.CurrentPlayer.ShouldBe(1u);

      var p1 = PlayerOf(state, 1);
      var p2 = PlayerOf(state, 2);
      p1.Tribe.ShouldBe((uint)TribeType.Elyrion);
      p1.ResearchedTechs.ShouldContain(TechIds.FOREST_MAGIC);
      p2.Tribe.ShouldBe((uint)TribeType.Imperius);
      p2.ResearchedTechs.ShouldContain("organization");

      capitalPos = FindCapital(state, 1);
      var capitalCityId = TileAt(state, capitalPos).City;
      var turn = state.Turn;

      // Research sanctuary, riding, free spirit, and dragon taming using real turn income.
      turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 6);
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, TechIds.SANCTUARY);

      // Enchant an animal if there is one, build a sanctuary and a lumber hut on owned forest tiles.
      state = await elyrion.GetStateAsync(gameId);
      var ownedForests = Enumerable.Range(0, state.Tiles.Length)
        .Select(i => new Vector2I(i % (int)state.WorldSize, i / (int)state.WorldSize))
        .Where(pos => {
          var t = TileAt(state, pos);
          return t.Kind == TileKind.Forest && t.Owner == 1 && t.City == capitalCityId && t.Building == 0;
        })
        .ToList();

      var animalForest = ownedForests.FirstOrDefault(pos => TileAt(state, pos).Modifier == (int)ForestTileModifier.Animal, new(-1, -1));
      if (animalForest.X >= 0) {
        turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 3);
        await ActAndExpectAsync(elyrion, gameId, turn, animalForest, TileActionKind.EnchantAnimal);
        (await elyrion.GetStateAsync(gameId)).TroopAt(animalForest).Type.ShouldBe(TroopType.Polytaur);
        enchantedAnimal = true;
        enchantedPos = animalForest;
        ownedForests.Remove(animalForest);
      }

      if (ownedForests.Count >= 1) {
        turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 5);
        sanctuaryPos = ownedForests[0];
        await BuildAndExpectAsync(elyrion, imperius, gameId, turn, sanctuaryPos.Value, BuildingType.Sanctuary);
        builtSanctuary = true;
        ownedForests.RemoveAt(0);
      }

      if (ownedForests.Count >= 1) {
        turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 3);
        lumberHutPos = ownedForests[0];
        await BuildAndExpectAsync(elyrion, imperius, gameId, turn, lumberHutPos.Value, BuildingType.LumberHut);
        builtLumberHut = true;
      }

      // Dragon taming sits at slot 4 of the riding branch, requiring riding and free spirit first.
      turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 5);
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "riding");
      turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 6);
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "free_spirit");
      turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 7);
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, TechIds.DRAGON_TAMING);

      // Move Elyrion's starting warrior off its capital, then train a knight on the capital.
      state = await elyrion.GetStateAsync(gameId);
      var movedWarrior = false;
      foreach (var delta in _neighbors) {
        var dest = capitalPos + delta;
        if (!IsInside(dest, (int)state.WorldSize)) continue;
        var reply = await elyrion.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket {
          GameId = gameId, ExpectedTurn = turn, From = capitalPos, To = dest
        });
        if (reply.Result != GameActionResult.Ok) continue;
        await elyrion.ExpectAsync<TroopMovedPacket>(p => p.GameId == gameId && p.From == capitalPos && p.To == dest);
        var imperiusView = await imperius.GetStateAsync(gameId);
        var capIdx = (uint)((capitalPos.Y * (int)state.WorldSize) + capitalPos.X);
        var destIdx = (uint)((dest.Y * (int)state.WorldSize) + dest.X);
        if (!imperiusView.IsTileExplored(capIdx) && !imperiusView.IsTileExplored(destIdx)) {
          (await imperius.TryReceiveAsync<TroopMovedPacket>(
            p => p.GameId == gameId && p.From == capitalPos && p.To == dest,
            TimeSpan.FromMilliseconds(200))).ShouldBeNull();
        }
        movedWarrior = true;
        break;
      }
      movedWarrior.ShouldBeTrue("Elyrion starting warrior should have at least one reachable adjacent tile");

      turn = await EnsureStarsAsync(elyrion, imperius, gameId, turn, 8);
      await TrainAndExpectAsync(elyrion, imperius, gameId, turn, capitalPos, TroopType.Knight);

      beforeRestart = await elyrion.GetStateAsync(gameId);
      beforeRestartImperius = await imperius.GetStateAsync(gameId);
      beforeRestart.TroopAt(capitalPos).Type.ShouldBe(TroopType.Knight);
      beforeRestart.TroopAt(capitalPos).Player.ShouldBe(1u);
      var elyrionBefore = PlayerOf(beforeRestart, 1);
      elyrionBefore.ResearchedTechs.ShouldContain(TechIds.FOREST_MAGIC);
      elyrionBefore.ResearchedTechs.ShouldContain(TechIds.SANCTUARY);
      elyrionBefore.ResearchedTechs.ShouldContain(TechIds.DRAGON_TAMING);
    }

    // Restart a second server on the same database and verify full persistence.
    await using var second = await TestServer.StartAsync(db.Path);
    using var elyrionAfter = await second.ResumeAsync(elyrionToken);
    using var imperiusAfter = await second.ResumeAsync(imperiusToken);

    var rejoinedElyrion = await elyrionAfter.JoinGameAsync(gameId);
    var rejoinedImperius = await imperiusAfter.JoinGameAsync(gameId);

    AssertStatesIdentical(beforeRestart, rejoinedElyrion);
    AssertStatesIdentical(beforeRestartImperius, rejoinedImperius);
    rejoinedElyrion.FogMask.ShouldNotBeEmpty();
    rejoinedImperius.FogMask.ShouldNotBeEmpty();

    var restoredElyrion = PlayerOf(rejoinedElyrion, 1);
    restoredElyrion.ResearchedTechs.ShouldContain(TechIds.FOREST_MAGIC);
    restoredElyrion.ResearchedTechs.ShouldContain(TechIds.SANCTUARY);
    restoredElyrion.ResearchedTechs.ShouldContain(TechIds.DRAGON_TAMING);
    rejoinedElyrion.TroopAt(capitalPos).Type.ShouldBe(TroopType.Knight);
    if (enchantedAnimal && enchantedPos is { } ep) rejoinedElyrion.TroopAt(ep).Type.ShouldBe(TroopType.Polytaur);
    if (builtSanctuary && sanctuaryPos is { } sp) TileAt(rejoinedElyrion, sp).Building.ShouldBe(3);
    if (builtLumberHut && lumberHutPos is { } lp) TileAt(rejoinedElyrion, lp).Building.ShouldBe((int)ForestTileBuilding.LumberHut);
  }

  [Fact]
  public async Task TestFullOnlineMechanicsAndSqlitePersistenceRoundtrip() {
    using var db = new TempDatabase();
    ulong gameId;
    string elyrionToken, imperiusToken;
    var city1Pos = new Vector2I(2, 2);
    var city2Pos = new Vector2I(2, 5);
    var villagePos = new Vector2I(9, 5);

    // Step A: Register accounts and start a real two-player match so database rows and clock exist.
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var elyrion = await first.RegisterAsync("elyrion_full");
      using var imperius = await first.RegisterAsync("imperius_full");
      (elyrionToken, imperiusToken) = (elyrion.Token, imperius.Token);
      gameId = await CreateTribeMatchAsync(elyrion, imperius, TribeType.Elyrion, TribeType.Imperius);
    }

    // Step B: Replace the persisted game snapshot with a deterministic 11x11 test board.
    var crafted = BuildDeterministicBoard();
    ReplacePersistedGame(db.Path, gameId, crafted.ToSnapshot());

    GameStatePacket beforeRestart;
    await using (var second = await TestServer.StartAsync(db.Path)) {
      using var elyrion = await second.ResumeAsync(elyrionToken);
      using var imperius = await second.ResumeAsync(imperiusToken);

      var state = await elyrion.JoinGameAsync(gameId);
      await imperius.JoinGameAsync(gameId);
      state.Result.ShouldBe(GameActionResult.Ok);
      state.WorldSize.ShouldBe(11u);
      var turn = state.Turn;

      // Verify starting tribes and tech overrides.
      PlayerOf(state, 1).Tribe.ShouldBe((uint)TribeType.Elyrion);
      PlayerOf(state, 1).ResearchedTechs.ShouldContain(TechIds.FOREST_MAGIC);
      PlayerOf(state, 2).Tribe.ShouldBe((uint)TribeType.Imperius);
      PlayerOf(state, 2).ResearchedTechs.ShouldContain("organization");

      // Pre-sanctuary and pre-dragon-taming lock checks.
      (await elyrion.RequestAsync<BuildResponsePacket>(new BuildPacket {
        GameId = gameId, ExpectedTurn = turn, Position = new(2, 1), Building = (uint)BuildingType.Sanctuary
      })).Result.ShouldBe(GameActionResult.TechLocked);
      (await elyrion.RequestAsync<BuildResponsePacket>(new BuildPacket {
        GameId = gameId, ExpectedTurn = turn, Position = new(3, 1), Building = (uint)BuildingType.LumberHut
      })).Result.ShouldBe(GameActionResult.TechLocked);
      (await elyrion.RequestAsync<TrainTroopResponsePacket>(new TrainTroopPacket {
        GameId = gameId, ExpectedTurn = turn, City = city1Pos, TroopType = (uint)TroopType.Knight
      })).Result.ShouldBe(GameActionResult.TechLocked);

      // Capture neutral village via real TCP packet.
      var captureBroadcast = await CaptureAndExpectAsync(elyrion, imperius, gameId, turn, villagePos);
      captureBroadcast.PreviousOwner.ShouldBe(0u);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, villagePos).Owner.ShouldBe(1);
      CityAt(state, villagePos).Level.ShouldBe(1);

      // A sanctuary next to a wild animal earns a star every turn.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, TechIds.SANCTUARY);
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(2, 1), BuildingType.Sanctuary);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(2, 1)).Building.ShouldBe(3);
      (CityAt(state, city1Pos).Level, CityAt(state, city1Pos).Population).ShouldBe((1, 1));

      // Forest magic turns the animal into a polytaur, and the trees are free for a lumber hut -> Lv.2 workshop.
      (await elyrion.RequestAsync<BuildResponsePacket>(new BuildPacket {
        GameId = gameId, ExpectedTurn = turn, Position = new(1, 1), Building = (uint)BuildingType.Hunting
      })).Result.ShouldBe(GameActionResult.TechLocked);
      await ActAndExpectAsync(elyrion, gameId, turn, new(1, 1), TileActionKind.EnchantAnimal);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(1, 1)).Modifier.ShouldBe(0);
      state.TroopAt(new(1, 1)).Type.ShouldBe(TroopType.Polytaur);
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(1, 1), BuildingType.LumberHut);
      await ChooseRewardAndExpectAsync(elyrion, imperius, gameId, turn, city1Pos, 0u, 2u);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, city1Pos).Level.ShouldBe(2);
      CityAt(state, city1Pos).Population.ShouldBe(0);
      CityAt(state, city1Pos).Forge.ShouldBeTrue();

      // Build lumber hut on (3,1) -> Lv.2 pop 1.
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(3, 1), BuildingType.LumberHut);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(3, 1)).Building.ShouldBe((int)ForestTileBuilding.LumberHut);
      CityAt(state, city1Pos).Population.ShouldBe(1);

      // Research riding, free spirit, dragon taming, and train a knight on city 1.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "riding");
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "free_spirit");
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, TechIds.DRAGON_TAMING);
      await TrainAndExpectAsync(elyrion, imperius, gameId, turn, city1Pos, TroopType.Knight);
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(city1Pos).Type.ShouldBe(TroopType.Knight);

      // Research mathematics and build sawmill adjacent to lumber hut -> Lv.2 pop 2.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "mathematics");
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(3, 2), BuildingType.Sawmill);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, city1Pos).Population.ShouldBe(2);

      // Research roads, build road through forest (2,3) and field (2,4) to connect city 2 to capital.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "roads");
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(2, 3), BuildingType.Road);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(2, 3)).Kind.ShouldBe(TileKind.Forest);
      TileAt(state, new(2, 3)).Roads.ShouldBeTrue();
      CityAt(state, city2Pos).Connected.ShouldBeFalse();

      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(2, 4), BuildingType.Road);
      await ChooseRewardAndExpectAsync(elyrion, imperius, gameId, turn, city1Pos, 0u, 3u);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, city2Pos).Connected.ShouldBeTrue();
      CityAt(state, city2Pos).Population.ShouldBe(1);
      // Capital gained +1 pop from connection -> Lv.3 with city wall.
      CityAt(state, city1Pos).Level.ShouldBe(3);
      CityAt(state, city1Pos).Population.ShouldBe(0);
      CityAt(state, city1Pos).Wall.ShouldBeTrue();

      // Verify warrior (movement 1) crosses 2 tiles onto forest road in a single move packet.
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, city2Pos, new(2, 3));
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(new(2, 3)).Type.ShouldBe(TroopType.Warrior);
      state.TroopAt(new(2, 3)).Player.ShouldBe(1u);

      // A market next to the sawmill earns as much as the sawmill is worth; another lumber hut makes both grow.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "trade");
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(3, 3), BuildingType.Market);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(3, 3)).Building.ShouldBe((int)FieldTileBuilding.Market);
      CityAt(state, city1Pos).Population.ShouldBe(0);
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(2, 3), BuildingType.LumberHut);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, city1Pos).Population.ShouldBe(2);

      // Lv.3 -> Lv.4 via farm at (1,3) (+2 pop) -> 5x5 borders claimed including (0,1) and (0,2).
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "organization");
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "farming");
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(1, 3), BuildingType.Farm);
      await ChooseRewardAndExpectAsync(elyrion, imperius, gameId, turn, city1Pos, 0u, 4u);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, city1Pos).Level.ShouldBe(4);
      CityAt(state, city1Pos).Population.ShouldBe(0);
      TileAt(state, new(0, 1)).Owner.ShouldBe(1);
      TileAt(state, new(0, 2)).Owner.ShouldBe(1);

      // The third kill earns a promotion, and the promotion brings all the health back, and some more.
      var vetCombat = await AttackAndExpectAsync(elyrion, imperius, gameId, turn, new(7, 7), new(8, 7));
      vetCombat.DefenderKilled.ShouldBeTrue();
      vetCombat.AttackerPosition.ShouldBe(new(8, 7));
      state = await elyrion.GetStateAsync(gameId);
      (state.TroopAt(new(8, 7)).Veteran, NoteAt(state, new(8, 7)).Kills, PlayerOf(state, 1).Kills)
        .ShouldBe((false, 3u, 1u));
      await ActAndExpectAsync(elyrion, gameId, turn, new(8, 7), TileActionKind.Promote);
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(new(8, 7)).Veteran.ShouldBeTrue();
      state.TroopAt(new(8, 7)).Hp.ShouldBe(15u);

      // Move knight off city 1 to (3,3) and place warrior on city 1 so that the Lv.5 dragon egg pushes the warrior.
      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, city1Pos, new(3, 3));
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, new(2, 3), city1Pos);

      // Lv.4 -> Lv.5 via mine (+2), farm (+2), and fruit (+1) -> dragon egg laid on the capital, warrior pushed adjacent.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "climbing");
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "mining");
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(1, 2), BuildingType.Mine);
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(0, 1), BuildingType.Farm);
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(0, 2), BuildingType.Fruit);
      await ChooseRewardAndExpectAsync(elyrion, imperius, gameId, turn, city1Pos, 0u, 5u);
      state = await elyrion.GetStateAsync(gameId);
      CityAt(state, city1Pos).Level.ShouldBe(5);
      CityAt(state, city1Pos).Population.ShouldBe(0);
      state.TroopAt(city1Pos).Type.ShouldBe(TroopType.DragonEgg);
      state.TroopAt(city1Pos).Player.ShouldBe(1u);
      _neighbors.Select(d => city1Pos + d)
        .Any(pos => state.TroopAt(pos).IsValid() && state.TroopAt(pos).Type == TroopType.Warrior && state.TroopAt(pos).Player == 1u)
        .ShouldBeTrue("existing warrior should have been pushed to a neighbor when the egg was laid");

      // Naval port: embark on a raft, cross water, disembark back to land unit.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "fishing");
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, TechIds.SAILING);
      await BuildAndExpectAsync(elyrion, imperius, gameId, turn, new(1, 5), BuildingType.Port);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(1, 5)).Building.ShouldBe((int)WaterTileBuilding.Port);

      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, new(2, 6), new(1, 5));
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(new(1, 5)).Type.ShouldBe(TroopType.Raft);

      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, new(1, 5), new(1, 6));
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(1, 6)).Kind.ShouldBe(TileKind.Water);
      state.TroopAt(new(1, 6)).Type.ShouldBe(TroopType.Raft);

      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, new(1, 6), new(1, 7));
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(1, 7)).Kind.ShouldBe(TileKind.Field);
      state.TroopAt(new(1, 7)).Type.ShouldBe(TroopType.Warrior);

      // Research ramming and turn the raft of a second land unit into a rammer.
      await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, TechIds.RAMMING);
      await TrainAndExpectAsync(elyrion, imperius, gameId, turn, city2Pos, TroopType.Warrior);
      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, city2Pos, new(1, 5));
      await ActAndExpectAsync(elyrion, gameId, turn, new(1, 5), TileActionKind.UpgradeRammer);
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(new(1, 5)).Type.ShouldBe(TroopType.Rammer);

      // A ruin is examined on the turn after getting there, and the answer says what was inside.
      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, new(4, 7), new(5, 7));
      (await elyrion.RequestAsync<TileActionResponsePacket>(new TileActionPacket {
        GameId = gameId, ExpectedTurn = turn, Position = new(5, 7), Action = (uint)TileActionKind.ExamineRuin
      })).Result.ShouldBe(GameActionResult.TroopAlreadyActed);
      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      TileAt(await elyrion.GetStateAsync(gameId), new(5, 7)).Ruin.ShouldBeTrue();
      var found = await ActAndExpectAsync(elyrion, gameId, turn, new(5, 7), TileActionKind.ExamineRuin);
      ((RuinReward)found.Detail).ShouldBeOneOf(RuinReward.Stars, RuinReward.Tech, RuinReward.Population,
        RuinReward.Veteran);
      state = await elyrion.GetStateAsync(gameId);
      TileAt(state, new(5, 7)).Ruin.ShouldBeFalse();

      // Mind bender: research meditation + philosophy (if not already granted by the ruin), train on city 2, heal and convert.
      if (!PlayerOf(state, 1).ResearchedTechs.Contains("meditation"))
        await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "meditation");
      if (!PlayerOf(state, 1).ResearchedTechs.Contains("philosophy"))
        await ResearchAndExpectAsync(elyrion, imperius, gameId, turn, "philosophy");
      await TrainAndExpectAsync(elyrion, imperius, gameId, turn, city2Pos, TroopType.MindBender);
      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);

      await MoveAndExpectAsync(elyrion, imperius, gameId, turn, city2Pos, new(3, 5));
      // Damage friendly warrior at (3,6) against enemy swordsman at (4,6): after a fight there is no rest.
      var healSetupCombat = await AttackAndExpectAsync(elyrion, imperius, gameId, turn, new(3, 6), new(4, 6));
      healSetupCombat.AttackerKilled.ShouldBeFalse();
      healSetupCombat.DefenderKilled.ShouldBeFalse();
      var damagedHp = healSetupCombat.AttackerHp;
      damagedHp.ShouldBeLessThan(10u);

      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(new(3, 6)).Hp.ShouldBe(damagedHp);
      await ActAndExpectAsync(elyrion, gameId, turn, new(3, 5), TileActionKind.HealOthers);
      state = await elyrion.GetStateAsync(gameId);
      state.TroopAt(new(3, 6)).Hp.ShouldBe(Math.Min(damagedHp + 4u, 10u));

      turn = await CompleteRoundTripAsync(elyrion, imperius, gameId, turn);
      var convertCombat = await AttackAndExpectAsync(elyrion, imperius, gameId, turn, new(3, 5), new(4, 6));
      convertCombat.DefenderKilled.ShouldBeFalse();
      convertCombat.AttackerKilled.ShouldBeFalse();

      // Verify opponent (Imperius, who has NOT explored Elyrion's base) never received fogged build/train/move packets.
      var imperiusFogState = await imperius.GetStateAsync(gameId);
      var cap1Idx = (uint)((city1Pos.Y * (int)state.WorldSize) + city1Pos.X);
      var sanctuaryIdx = (uint)((1 * (int)state.WorldSize) + 2);
      imperiusFogState.IsTileExplored(cap1Idx).ShouldBeFalse();
      imperiusFogState.IsTileExplored(sanctuaryIdx).ShouldBeFalse();
      (await imperius.TryReceiveAsync<BuildingBuiltPacket>(
        p => p.GameId == gameId && p.Position == new Vector2I(2, 1),
        TimeSpan.FromMilliseconds(200))).ShouldBeNull();
      (await imperius.TryReceiveAsync<TroopTrainedPacket>(
        p => p.GameId == gameId && p.Position == city1Pos,
        TimeSpan.FromMilliseconds(200))).ShouldBeNull();
      (await imperius.TryReceiveAsync<TroopMovedPacket>(
        p => p.GameId == gameId && p.From == city2Pos && p.To == new Vector2I(2, 3),
        TimeSpan.FromMilliseconds(200))).ShouldBeNull();

      beforeRestart = await elyrion.GetStateAsync(gameId);
      beforeRestart.TroopAt(new(4, 6)).Player.ShouldBe(1u);
      beforeRestart.TroopAt(new(4, 6)).Type.ShouldBe(TroopType.Swordsman);
    }

    // Step D: Restart a third server on the same database and verify every tile, troop, city, and player matches.
    await using var third = await TestServer.StartAsync(db.Path);
    using var elyrionRestored = await third.ResumeAsync(elyrionToken);
    using var imperiusRestored = await third.ResumeAsync(imperiusToken);

    var afterRestart = await elyrionRestored.JoinGameAsync(gameId);
    await imperiusRestored.JoinGameAsync(gameId);
    AssertStatesIdentical(beforeRestart, afterRestart);

    TileAt(afterRestart, new(2, 1)).Building.ShouldBe(3);
    TileAt(afterRestart, new(3, 3)).Building.ShouldBe((int)FieldTileBuilding.Market);
    TileAt(afterRestart, new(2, 3)).Kind.ShouldBe(TileKind.Forest);
    TileAt(afterRestart, new(2, 3)).Roads.ShouldBeTrue();
    CityAt(afterRestart, city2Pos).Connected.ShouldBeTrue();
    var finalCity1 = CityAt(afterRestart, city1Pos);
    (finalCity1.Level >= 5, finalCity1.Wall, finalCity1.Forge, finalCity1.Parks).ShouldBe((true, true, true, 0));
    afterRestart.TroopAt(new(8, 7)).Veteran.ShouldBeTrue();
    afterRestart.TroopAt(new(8, 7)).Hp.ShouldBe(15u);
    afterRestart.TroopAt(new(1, 5)).Type.ShouldBe(TroopType.Rammer);
    afterRestart.TroopAt(new(1, 7)).Type.ShouldBe(TroopType.Warrior);
    NoteAt(afterRestart, new(1, 5)).Carried.ShouldBe(TroopType.Warrior);
    afterRestart.TroopAt(new(3, 3)).Type.ShouldBe(TroopType.Knight);
    afterRestart.TroopAt(new(1, 1)).Type.ShouldBe(TroopType.Polytaur);
    // The egg has had time to hatch, and the dragon to grow up.
    afterRestart.TroopAt(city1Pos).Type.ShouldBe(TroopType.FireDragon);
    afterRestart.TroopAt(new(3, 5)).Type.ShouldBe(TroopType.MindBender);
    afterRestart.TroopAt(new(4, 6)).Player.ShouldBe(1u);
    var p1After = PlayerOf(afterRestart, 1);
    p1After.ResearchedTechs.ShouldContain(TechIds.FOREST_MAGIC);
    p1After.ResearchedTechs.ShouldContain(TechIds.SANCTUARY);
    p1After.ResearchedTechs.ShouldContain(TechIds.DRAGON_TAMING);

    // Confirm gameplay continues cleanly with another turn transition after restart.
    var nextTurn = await EndTurnAndExpectAsync(elyrionRestored, imperiusRestored, gameId, afterRestart.Turn, 2u);
    nextTurn.Turn.ShouldBe(afterRestart.Turn);
  }

  [Fact]
  public void TestQaPersistenceAndEdgeCaseAudit() {
    var data = GameData.LoadEmbedded();
    const uint size = 10;
    var grid = new Grid(size);
    var cities = new CityManager(grid);
    var troops = new TroopManager(size);
    troops.RegisterTroops(data.TroopsSerializedData);

    // City 1: Elyrion capital at (1,1).
    var city1Id = RegisterCity(grid, cities, size, new(1, 1), owner: 1, level: 2, capital: true, biome: TribeType.Elyrion);
    // City 2: Elyrion city at (1,4), connected before snapshot.
    var city2Id = RegisterCity(grid, cities, size, new(1, 4), owner: 1, level: 1, capital: false, biome: TribeType.Elyrion);
    // City 3: Elyrion city at (4,1), NOT yet connected before snapshot (tests capital fallback after restore).
    var city3Id = RegisterCity(grid, cities, size, new(4, 1), owner: 1, level: 1, capital: false, biome: TribeType.Elyrion);
    // City 4: Imperius capital at (8,8).
    RegisterCity(grid, cities, size, new(8, 8), owner: 2, level: 1, capital: true, biome: TribeType.Imperius);

    // Set up forest tiles for sanctuary and lumber hut, field tiles for sawmill and market, and water for port.
    grid.ModifyTile(P(0, 1), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(2, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(1, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(0, 0), (ref Tile t) => t.Kind = TileKind.Field);
    grid.ModifyTile(P(0, 2), (ref Tile t) => t.Kind = TileKind.Field);
    grid.ModifyTile(P(2, 2), (ref Tile t) => t.Kind = TileKind.Water);
    // Road connecting city 1 to city 2 before snapshot.
    grid.ModifyTile(P(1, 2), (ref Tile t) => t.Roads = true);
    grid.ModifyTile(P(1, 3), (ref Tile t) => t.Roads = true);

    var game = new Game(grid, cities, troops, data.Tribes, data.Buildings, data.TechTreeDefinition,
      [new Player(TribeType.Elyrion, 1), new Player(TribeType.Imperius, 2)]);
    game.Start();

    // Remove auto-spawned capital warriors and give ample stars.
    troops.DeleteTroop(new(1, 1));
    troops.DeleteTroop(new(8, 8));
    cities.ModifyCity(city1Id, (ref CityData c) => c.Troops = 0);
    game[1]!.Stars = 500;
    game[2]!.Stars = 500;

    // Research Elyrion techs and supporting buildings.
    game.ResearchTech(1, TechIds.SANCTUARY).ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "riding").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "free_spirit").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, TechIds.DRAGON_TAMING).ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "roads").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "mathematics").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "trade").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "fishing").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, TechIds.SAILING).ShouldBe(GameActionResult.Ok);

    // Build sanctuary, lumber hut, sawmill, market, and port in city 1.
    game.Build(1, new(0, 1), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, new(1, 0), BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, new(2, 1), BuildingType.Sawmill).Result.ShouldBe(GameActionResult.Ok);
    // A market needs a workshop next door.
    game.Build(1, new(0, 2), BuildingType.Market).Result.ShouldBe(GameActionResult.MissingResource);
    game.Build(1, new(1, 2), BuildingType.Market).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, new(2, 2), BuildingType.Port).Result.ShouldBe(GameActionResult.Ok);

    // Duplicate unique buildings must be rejected.
    game.Build(1, new(2, 0), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    game.Build(1, new(0, 0), BuildingType.Market).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);

    // Place a veteran warrior next to the port and a veteran giant ready to embark after restore.
    troops.SpawnTroop(new(1, 2), 1, 0, TroopType.Warrior);
    troops.SetVeteran(new(1, 2));
    troops.SpawnTroop(new(3, 2), 1, 0, TroopType.Giant);
    troops.SetVeteran(new(3, 2));

    // Verify city 2 is already connected while city 3 is not yet connected.
    game.Cities[city2Id].Connected.ShouldBeTrue();
    game.Cities[city3Id].Connected.ShouldBeFalse();

    // Direct Game.ToSnapshot() -> Game.Restore(...) round-trip.
    var snapshot = game.ToSnapshot();
    var restoredTroops = new TroopManager(size);
    restoredTroops.RegisterTroops(data.TroopsSerializedData);
    var restored = Game.Restore(snapshot, restoredTroops, data.Tribes, data.Buildings, data.TechTreeDefinition);

    restored[1]!.TechTree.HasResearched(TechIds.FOREST_MAGIC).ShouldBeTrue();
    restored[1]!.TechTree.HasResearched(TechIds.SANCTUARY).ShouldBeTrue();
    restored[1]!.TechTree.HasResearched(TechIds.DRAGON_TAMING).ShouldBeTrue();
    restored.Grid[P(0, 1)].Building.ShouldBe(3);
    restored.Grid[P(1, 2)].Building.ShouldBe((int)FieldTileBuilding.Market);
    restored.Cities[city2Id].Connected.ShouldBeTrue();
    restored.Cities[city3Id].Connected.ShouldBeFalse();
    restored.Troops[P(1, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(1, 2)].Hp.ShouldBe(15u);

    // Form a NEW road connection after restore to verify ResolveCapitalId fallback works without _capitalIdByPlayer.
    var city1PopBefore = restored.Cities[city1Id].Population;
    var city1LevelBefore = restored.Cities[city1Id].Level;
    var city3PopBefore = restored.Cities[city3Id].Population;
    restored.Build(1, P(2, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    restored.Build(1, P(3, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    restored.Cities[city3Id].Connected.ShouldBeTrue();
    (restored.Cities[city1Id].Population > city1PopBefore || restored.Cities[city1Id].Level > city1LevelBefore).ShouldBeTrue();
    restored.Cities[city3Id].Population.ShouldBe(city3PopBefore + 1);

    // Duplicate unique building rejection still holds after restore.
    restored.Build(1, P(2, 0), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);

    // Veteran warrior embarks onto port and disembarks onto land -> veteran flag persists and HP stays 15.
    restored.MoveTroop(1, P(1, 2), P(2, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(2, 2)].Type.ShouldBe(TroopType.Raft);
    restored.Troops[P(2, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(2, 2)].Hp.ShouldBe(15u);

    restored.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    restored.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    restored.MoveTroop(1, P(2, 2), P(1, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(1, 2)].Type.ShouldBe(TroopType.Warrior);
    restored.Troops[P(1, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(1, 2)].Hp.ShouldBe(15u);

    // Veteran giant (45 HP) embarks onto port -> transforms into Juggernaut retaining veteran flag and 45 HP,
    // and disembarks back into Giant with veteran flag and 45 HP intact.
    restored.MoveTroop(1, P(3, 2), P(2, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(2, 2)].Type.ShouldBe(TroopType.Juggernaut);
    restored.Troops[P(2, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(2, 2)].Hp.ShouldBe(45u);

    restored.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    restored.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    restored.MoveTroop(1, P(2, 2), P(3, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(3, 2)].Type.ShouldBe(TroopType.Giant);
    restored.Troops[P(3, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(3, 2)].Hp.ShouldBe(45u);

    // Verify QA bug fixes: ForestTileBuilding.Sanctuary == 3, OceanTileBuilding.Temple == 2,
    // Ocean Port rejected, Ocean WaterTemple allowed, and non-Elyrion Sanctuary rejected.
    restored.Grid[P(0, 1)].GetTileBuilding<ForestTileBuilding>().ShouldBe(ForestTileBuilding.Sanctuary);
    restored.Grid.ModifyTile(P(2, 0), (ref Tile t) => { t.Kind = TileKind.Ocean; t.Building = 0; });
    restored.ResearchTech(1, TechIds.RAMMING).ShouldBe(GameActionResult.Ok);
    restored.ResearchTech(1, "aquatism").ShouldBe(GameActionResult.Ok);
    restored.Build(1, P(2, 0), BuildingType.Port).Result.ShouldBe(GameActionResult.WrongTile);
    restored.Build(1, P(2, 0), BuildingType.WaterTemple).Result.ShouldBe(GameActionResult.Ok);
    restored.Grid[P(2, 0)].GetTileBuilding<OceanTileBuilding>().ShouldBe(OceanTileBuilding.Temple);

    restored.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    restored.Grid.ModifyTile(P(7, 8), (ref Tile t) => { t.Kind = TileKind.Forest; t.Building = 0; });
    restored.ResearchTech(2, "hunting").ShouldBe(GameActionResult.Ok);
    restored.ResearchTech(2, "forestry").ShouldBe(GameActionResult.Ok);
    restored.Build(2, P(7, 8), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.TechLocked);
    restored.Build(2, P(7, 8), BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public async Task TestWaveOneGameModesMapTypesAndCityNames() {
    // 1. Deterministic city naming across all tribes.
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      var nameA = CityNames.NameFor(tribe, 1, P(2, 2));
      var nameB = CityNames.NameFor(tribe, 2, P(5, 5));
      nameA.ShouldNotBeNullOrWhiteSpace();
      nameB.ShouldNotBeNullOrWhiteSpace();
      CityNames.NameFor(tribe, 1, P(2, 2)).ShouldBe(nameA);
    }

    // 2. MapType terrain generation across Continents, Dryland, Lakes, and Archipelago.
    var data = GameData.LoadEmbedded();
    var landCounts = new Dictionary<MapType, int>();
    foreach (var mapType in Enum.GetValues<MapType>()) {
      var grid = new Grid(11);
      var cities = new CityManager(grid);
      var players = new[] { new Player(TribeType.Elyrion, 1), new Player(TribeType.Imperius, 2) };
      var generator = new TerrainGeneration(grid, cities, data.Tribes, players, seed: 77) { MapType = mapType };
      await generator.GenerateMapAsync();

      var land = 0;
      for (var i = 0u; i < grid.Size * grid.Size; i++) {
        if (grid[i].Kind is not (TileKind.Water or TileKind.Ocean)) land++;
      }
      land.ShouldBeGreaterThan(0);
      landCounts[mapType] = land;
    }
    landCounts[MapType.Dryland].ShouldBeGreaterThan(landCounts[MapType.Archipelago]);

    // 3. GameMode settings: Perfection (30 turns) and Glory (10k score victory) + real TCP Lobby roundtrip.
    new GameSettings { Mode = GameMode.Perfection }.EffectiveMaxTurns.ShouldBe(30u);
    new GameSettings { Mode = GameMode.Might }.EffectiveMaxTurns.ShouldBe(0u);

    await using var server = await TestServer.StartTempAsync();
    using var host = await server.RegisterAsync("mode_host");
    using var guest = await server.RegisterAsync("mode_guest");
    var created = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2,
      WorldSize = TestGames.WORLD_SIZE,
      Tribe = (uint)TribeType.Elyrion,
      TimerMode = 1,
      GameMode = (uint)GameMode.Glory,
      MapType = (uint)MapType.Lakes,
    });
    created.Result.ShouldBe(LobbyActionResult.Ok);
    var lobby = (await host.GetLobbiesAsync()).Lobbies.Single(l => l.Id == created.LobbyId);
    lobby.GameMode.ShouldBe((uint)GameMode.Glory);
    lobby.MapType.ShouldBe((uint)MapType.Lakes);

    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = created.LobbyId, Tribe = (uint)TribeType.Imperius
    })).Result.ShouldBe(LobbyActionResult.Ok);
    (await host.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = created.LobbyId, Ready = true }))
      .Result.ShouldBe(LobbyActionResult.Ok);
    (await guest.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = created.LobbyId, Ready = true }))
      .Result.ShouldBe(LobbyActionResult.Ok);

    var timeout = TimeSpan.FromSeconds(60);
    await host.ExpectAsync<GameStartedPacket>(p => p.LobbyId == created.LobbyId, timeout);
    var state = await host.ExpectAsync<GameStatePacket>(p => p.GameId == created.LobbyId, timeout);
    state.Result.ShouldBe(GameActionResult.Ok);
    state.Over.ShouldBeFalse();
  }

  [Fact]
  public async Task TestWaveTwoTwelveTribesStartingUnitsAndServerFogOfWar() {
    // 1. All 15 Tribes (12 classic + 3 special) load cleanly with expected starting units.
    var loaded = EmbeddedResources.LoadTribes().ShouldNotBeNull();
    loaded.Tribes.Count.ShouldBe(15);
    var tribeManager = new TribeManager();
    tribeManager.RegisterTribes(loaded);

    foreach (var tribeType in Enum.GetValues<TribeType>()) {
      tribeManager[tribeType].ShouldNotBeNull($"tribe {tribeType} must be registered");
    }

    tribeManager[TribeType.Oumaji]!.StartingUnit.ShouldBe(TroopType.Rider);
    tribeManager[TribeType.Vengir]!.StartingUnit.ShouldBe(TroopType.Swordsman);
    tribeManager[TribeType.Hoodrick]!.StartingUnit.ShouldBe(TroopType.Archer);
    tribeManager[TribeType.Quetzali]!.StartingUnit.ShouldBe(TroopType.Defender);

    // 2. Starting units spawn accurately for Oumaji, Vengir, Hoodrick, and Quetzali.
    var data = GameData.LoadEmbedded();
    foreach (var (t1, u1, t2, u2) in new[] {
      (TribeType.Oumaji, TroopType.Rider, TribeType.Vengir, TroopType.Swordsman),
      (TribeType.Hoodrick, TroopType.Archer, TribeType.Quetzali, TroopType.Defender),
    }) {
      var grid = new Grid(11);
      var cities = new CityManager(grid);
      var troops = new TroopManager(11);
      troops.RegisterTroops(data.TroopsSerializedData);
      var cap1 = P(2, 2);
      var cap2 = P(8, 8);
      RegisterCity(grid, cities, 11, cap1, owner: 1, level: 1, capital: true, biome: t1);
      RegisterCity(grid, cities, 11, cap2, owner: 2, level: 1, capital: true, biome: t2);

      var game = new Game(grid, cities, troops, data.Tribes, data.Buildings, data.TechTreeDefinition,
        [new Player(t1, 1), new Player(t2, 2)]);
      game.Start();
      game.Troops[cap1].Type.ShouldBe(u1);
      game.Troops[cap2].Type.ShouldBe(u2);
    }

    // 3. Authoritative Fog of War over real TCP server (Oumaji vs Hoodrick).
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("oumaji_fog");
    using var p2 = await server.RegisterAsync("hoodrick_fog");
    var gameId = await CreateTribeMatchAsync(p1, p2, TribeType.Oumaji, TribeType.Hoodrick);

    var state1 = await p1.GetStateAsync(gameId);
    var state2 = await p2.GetStateAsync(gameId);
    state1.FogMask.ShouldNotBeEmpty();
    state2.FogMask.ShouldNotBeEmpty();

    var cap1Pos = FindCapital(state1, 1);
    var cap2Pos = FindCapital(state2, 2);
    var cap1Index = (uint)((cap1Pos.Y * (int)state1.WorldSize) + cap1Pos.X);
    var cap2Index = (uint)((cap2Pos.Y * (int)state1.WorldSize) + cap2Pos.X);

    state1.IsTileExplored(cap1Index).ShouldBeTrue();
    state1.TroopAt(cap1Pos).Type.ShouldBe(TroopType.Rider);
    state2.IsTileExplored(cap2Index).ShouldBeTrue();
    state2.TroopAt(cap2Pos).Type.ShouldBe(TroopType.Archer);

    // Opponent's distant capital must be fog-masked for Player 1 (raw tile & troop hidden as 0).
    if (Math.Max(Math.Abs(cap1Pos.X - cap2Pos.X), Math.Abs(cap1Pos.Y - cap2Pos.Y)) > 2) {
      state1.IsTileExplored(cap2Index).ShouldBeFalse();
      state1.Tiles[cap2Index].ShouldBe(0UL);
      state1.Troops[cap2Index].ShouldBe(0u);
    }
  }

  private static Game BuildDeterministicBoard() {
    var data = GameData.LoadEmbedded();
    const uint size = 11;
    var grid = new Grid(size);
    var cities = new CityManager(grid);
    var troops = new TroopManager(size);
    troops.RegisterTroops(data.TroopsSerializedData);

    // City 1: Elyrion capital at (2,2).
    var city1Id = RegisterCity(grid, cities, size, new(2, 2), owner: 1, level: 1, capital: true, biome: TribeType.Elyrion);
    // City 2: Elyrion second city at (2,5).
    RegisterCity(grid, cities, size, new(2, 5), owner: 1, level: 1, capital: false, biome: TribeType.Elyrion);
    // City 3: Imperius capital at (9,9).
    var city3Id = RegisterCity(grid, cities, size, new(9, 9), owner: 2, level: 1, capital: true, biome: TribeType.Imperius);
    // City 4: Neutral village at (9,5) for capture test.
    var city4Id = cities.RegisterCity(P(9, 5));
    grid.ModifyTile(P(9, 5), (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.Village;
      t.Owner = 0;
    });
    cities.ModifyCity(city4Id, (ref CityData c) => {
      c.Owner = 0;
      c.Level = 0;
      c.Capital = false;
    });

    // City 1 inner tiles (x=1..3, y=1..3).
    grid.ModifyTile(P(1, 1), (ref Tile t) => { t.Kind = TileKind.Forest; t.Modifier = (int)ForestTileModifier.Animal; });
    grid.ModifyTile(P(2, 1), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(3, 1), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(1, 2), (ref Tile t) => { t.Kind = TileKind.Mountain; t.Modifier = (int)MountainTileModifier.Ore; });
    grid.ModifyTile(P(3, 2), (ref Tile t) => t.Kind = TileKind.Field);
    grid.ModifyTile(P(1, 3), (ref Tile t) => { t.Kind = TileKind.Field; t.Modifier = (int)FieldTileModifier.Crop; });
    grid.ModifyTile(P(2, 3), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(3, 3), (ref Tile t) => t.Kind = TileKind.Field);

    // Outer neutral tiles claimed when city 1 grows to Lv.4 (radius 2).
    grid.ModifyTile(P(0, 1), (ref Tile t) => { t.Kind = TileKind.Field; t.Modifier = (int)FieldTileModifier.Crop; });
    grid.ModifyTile(P(0, 2), (ref Tile t) => { t.Kind = TileKind.Field; t.Modifier = (int)FieldTileModifier.Fruit; });

    // Road gap between city 1 (2,2) and city 2 (2,5).
    grid.ModifyTile(P(2, 4), (ref Tile t) => t.Kind = TileKind.Field);

    // Water corridor for port embarkation, crossing, and disembarking.
    grid.ModifyTile(P(1, 5), (ref Tile t) => t.Kind = TileKind.Water);
    grid.ModifyTile(P(1, 6), (ref Tile t) => t.Kind = TileKind.Water);
    grid.ModifyTile(P(1, 7), (ref Tile t) => t.Kind = TileKind.Field);

    // Ruin tile for exploration test (closest to city 2 if pop reward triggers).
    grid.ModifyTile(P(5, 7), (ref Tile t) => { t.Kind = TileKind.Field; t.Ruin = true; });

    var game = new Game(grid, cities, troops, data.Tribes, data.Buildings, data.TechTreeDefinition,
      [new Player(TribeType.Elyrion, 1), new Player(TribeType.Imperius, 2)]);
    game.Start();

    // Clear auto-spawned capital warriors so troop placement and city troop counts are exact.
    troops.DeleteTroop(new(2, 2));
    troops.DeleteTroop(new(9, 9));
    cities.ModifyCity(city1Id, (ref CityData c) => c.Troops = 0);
    cities.ModifyCity(city3Id, (ref CityData c) => c.Troops = 0);

    // Player 1 knows the whole map: units only walk where somebody has been.
    for (var i = 0u; i < size * size; i++) game[1]!.ExploredTiles.Add(i);
    cities.ModifyCity(city1Id, (ref CityData c) => c.Population = 1);

    // Grant generous stars for full tech, building, and unit coverage.
    game[1]!.Stars = 1000;
    game[2]!.Stars = 1000;

    // Place deterministic test troops (independent City = 0 so city troop caps stay predictable).
    troops.SpawnTroop(new(2, 5), 1, 0, TroopType.Warrior);   // Forest road 2x movement -> (2,3) -> (2,2) -> pushed by the egg.
    troops.SpawnTroop(new(2, 6), 1, 0, TroopType.Warrior);   // Embarks at (1,5) -> (1,6) -> (1,7).
    troops.SpawnTroop(new(3, 6), 1, 0, TroopType.Warrior);   // Damaged against swordsman at (4,6), healed by mind bender.
    troops.SpawnTroop(new(4, 6), 2, 0, TroopType.Swordsman); // Converted by mind bender at (3,5).
    troops.SpawnTroop(new(4, 7), 1, 0, TroopType.Warrior);   // Explores ruin at (5,7).
    troops.SpawnTroop(new(7, 7), 1, 0, TroopType.Warrior);   // Kills weakened enemy at (8,7), its third one.
    troops.SpawnTroop(P(8, 7), 2, 0, TroopType.Warrior);
    troops.ModifyTroop(P(8, 7), (ref TroopData d) => d.Hp = 1);
    game.ModifyTroopNote(P(7, 7), (ref TroopNote note) => note.Kills = 2);
    troops.SpawnTroop(new(9, 5), 1, 0, TroopType.Warrior);   // Captures neutral village at (9,5).
    troops.SpawnTroop(new(9, 9), 2, city3Id, TroopType.Warrior);
    cities.ModifyCity(city3Id, (ref CityData c) => c.Troops = 1);

    return game;
  }

  private static uint RegisterCity(Grid grid, CityManager cities, uint size, Vector2I pos, int owner, int level,
    bool capital, TribeType biome) {
    var cityId = cities.RegisterCity(pos);
    grid.ModifyTile(pos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = owner;
      t.Biome = biome;
    });
    cities.ModifyCity(cityId, (ref CityData c) => {
      c.Owner = owner;
      c.Level = level;
      c.Capital = capital;
    });
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var n = new Vector2I(pos.X + dx, pos.Y + dy);
        if (!IsInside(n, (int)size)) continue;
        grid.ModifyTile(n, (ref Tile t) => {
          if (t.Owner == 0 && t.Kind != TileKind.Village) {
            t.Owner = owner;
            t.City = (int)cityId;
          }
        });
      }
    }
    return cityId;
  }

  private static void ReplacePersistedGame(string dbPath, ulong gameId, GameSnapshot snapshot) {
    using var store = new ServerStore(dbPath);
    var jsonText = store.LoadState().ShouldNotBeNull();
    var root = JsonNode.Parse(jsonText).ShouldNotBeNull();
    var games = root["Games"]!.AsArray();
    var match = games.FirstOrDefault(g => g?["Id"]?.GetValue<ulong>() == gameId).ShouldNotBeNull();
    match["Game"] = JsonSerializer.SerializeToNode(snapshot, _json);
    store.SaveState(root.ToJsonString(_json));
  }

  private static async Task<ulong> CreateTribeMatchAsync(TestClient host, TestClient guest, TribeType hostTribe,
    TribeType guestTribe, uint worldSize = TestGames.WORLD_SIZE, uint timerMode = 1) {
    var created = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2, WorldSize = worldSize, Tribe = (uint)hostTribe, TimerMode = timerMode
    });
    created.Result.ShouldBe(LobbyActionResult.Ok);
    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = created.LobbyId, Tribe = (uint)guestTribe
    })).Result.ShouldBe(LobbyActionResult.Ok);
    (await host.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket {
      LobbyId = created.LobbyId, Ready = true
    })).Result.ShouldBe(LobbyActionResult.Ok);
    (await guest.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket {
      LobbyId = created.LobbyId, Ready = true
    })).Result.ShouldBe(LobbyActionResult.Ok);
    var timeout = TimeSpan.FromSeconds(60);
    await host.ExpectAsync<GameStartedPacket>(p => p.LobbyId == created.LobbyId, timeout);
    await host.ExpectAsync<GameStatePacket>(p => p.GameId == created.LobbyId, timeout);
    await guest.ExpectAsync<GameStartedPacket>(p => p.LobbyId == created.LobbyId, timeout);
    await guest.ExpectAsync<GameStatePacket>(p => p.GameId == created.LobbyId, timeout);
    return created.LobbyId;
  }

  private static async Task<uint> EnsureStarsAsync(TestClient p1, TestClient p2, ulong gameId, uint turn, int needed) {
    while (PlayerOf(await p1.GetStateAsync(gameId), 1).Stars < needed)
      turn = await CompleteRoundTripAsync(p1, p2, gameId, turn);
    return turn;
  }

  private static async Task<uint> CompleteRoundTripAsync(TestClient p1, TestClient p2, ulong gameId, uint turn) {
    var p2Turn = await EndTurnAndExpectAsync(p1, p2, gameId, turn, 2u);
    var p1Turn = await EndTurnAndExpectAsync(p2, p1, gameId, p2Turn.Turn, 1u);
    return p1Turn.Turn;
  }

  private static async Task<TurnStartedPacket> EndTurnAndExpectAsync(TestClient mover, TestClient observer, ulong gameId,
    uint expectedTurn, uint expectedNextPlayer) {
    (await mover.EndTurnAsync(gameId, expectedTurn)).Result.ShouldBe(GameActionResult.Ok);
    var b1 = await mover.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.PlayerId == expectedNextPlayer);
    var b2 = await observer.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.PlayerId == expectedNextPlayer);
    b1.Turn.ShouldBe(b2.Turn);
    return b1;
  }

  private static async Task ResearchAndExpectAsync(TestClient p1, TestClient p2, ulong gameId, uint turn, string techId) {
    (await p1.RequestAsync<ResearchTechResponsePacket>(new ResearchTechPacket {
      GameId = gameId, ExpectedTurn = turn, TechId = techId
    })).Result.ShouldBe(GameActionResult.Ok);
    await p1.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.PlayerId == 1u && p.TechId == techId);
    await p2.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.PlayerId == 1u && p.TechId == techId);
  }

  private static async Task BuildAndExpectAsync(TestClient p1, TestClient p2, ulong gameId, uint turn, Vector2I pos,
    BuildingType building) {
    _ = p2;
    (await p1.RequestAsync<BuildResponsePacket>(new BuildPacket {
      GameId = gameId, ExpectedTurn = turn, Position = pos, Building = (uint)building
    })).Result.ShouldBe(GameActionResult.Ok);
    await p1.ExpectAsync<BuildingBuiltPacket>(p => p.GameId == gameId && p.Position == pos && p.Building == (uint)building);
  }

  private static async Task<TileActionAppliedPacket> ActAndExpectAsync(TestClient p1, ulong gameId, uint turn,
    Vector2I pos, TileActionKind action) {
    (await p1.RequestAsync<TileActionResponsePacket>(new TileActionPacket {
      GameId = gameId, ExpectedTurn = turn, Position = pos, Action = (uint)action
    })).Result.ShouldBe(GameActionResult.Ok);
    return await p1.ExpectAsync<TileActionAppliedPacket>(
      p => p.GameId == gameId && p.Position == pos && p.Action == (uint)action);
  }

  private static async Task MoveAndExpectAsync(TestClient p1, TestClient p2, ulong gameId, uint turn, Vector2I from,
    Vector2I to) {
    _ = p2;
    (await p1.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket {
      GameId = gameId, ExpectedTurn = turn, From = from, To = to
    })).Result.ShouldBe(GameActionResult.Ok);
    await p1.ExpectAsync<TroopMovedPacket>(p => p.GameId == gameId && p.From == from && p.To == to);
  }

  private static async Task TrainAndExpectAsync(TestClient p1, TestClient p2, ulong gameId, uint turn, Vector2I city,
    TroopType troopType) {
    _ = p2;
    (await p1.RequestAsync<TrainTroopResponsePacket>(new TrainTroopPacket {
      GameId = gameId, ExpectedTurn = turn, City = city, TroopType = (uint)troopType
    })).Result.ShouldBe(GameActionResult.Ok);
    await p1.ExpectAsync<TroopTrainedPacket>(p => p.GameId == gameId && p.Position == city && p.TroopType == (uint)troopType);
  }

  private static async Task<CombatPacket> AttackAndExpectAsync(TestClient p1, TestClient p2, ulong gameId, uint turn,
    Vector2I from, Vector2I target) {
    _ = p2;
    (await p1.RequestAsync<AttackResponsePacket>(new AttackPacket {
      GameId = gameId, ExpectedTurn = turn, From = from, Target = target
    })).Result.ShouldBe(GameActionResult.Ok);
    return await p1.ExpectAsync<CombatPacket>(p => p.GameId == gameId && p.From == from && p.Target == target);
  }

  private static async Task<CityCapturedPacket> CaptureAndExpectAsync(TestClient p1, TestClient p2, ulong gameId,
    uint turn, Vector2I pos) {
    _ = p2;
    (await p1.RequestAsync<CaptureResponsePacket>(new CapturePacket {
      GameId = gameId, ExpectedTurn = turn, Position = pos
    })).Result.ShouldBe(GameActionResult.Ok);
    return await p1.ExpectAsync<CityCapturedPacket>(p => p.GameId == gameId && p.Position == pos);
  }

  private static async Task<CityRewardChosenPacket> ChooseRewardAndExpectAsync(TestClient p1, TestClient p2, ulong gameId,
    uint turn, Vector2I pos, uint choice, uint expectedLevel) {
    _ = p2;
    (await p1.RequestAsync<ChooseCityRewardResponsePacket>(new ChooseCityRewardPacket {
      GameId = gameId, ExpectedTurn = turn, Position = pos, Choice = choice
    })).Result.ShouldBe(GameActionResult.Ok);
    var chosen = await p1.ExpectAsync<CityRewardChosenPacket>(p => p.GameId == gameId && p.Position == pos);
    (chosen.PlayerId, chosen.Level, chosen.Choice).ShouldBe((1u, expectedLevel, choice));
    return chosen;
  }

  private static void AssertStatesIdentical(GameStatePacket expected, GameStatePacket actual) {
    actual.GameId.ShouldBe(expected.GameId);
    actual.WorldSize.ShouldBe(expected.WorldSize);
    actual.Turn.ShouldBe(expected.Turn);
    actual.CurrentPlayer.ShouldBe(expected.CurrentPlayer);
    actual.MaxTurns.ShouldBe(expected.MaxTurns);
    actual.Over.ShouldBe(expected.Over);
    actual.Winner.ShouldBe(expected.Winner);
    actual.Tiles.ShouldBe(expected.Tiles);
    actual.Troops.ShouldBe(expected.Troops);
    actual.TroopNotes.ShouldBe(expected.TroopNotes);
    actual.BuiltTurns.ShouldBe(expected.BuiltTurns);
    actual.FogMask.ShouldBe(expected.FogMask);
    actual.Players.Count.ShouldBe(expected.Players.Count);
    for (var i = 0; i < expected.Players.Count; i++) {
      var ep = expected.Players[i];
      var ap = actual.Players[i];
      (ap.PlayerId, ap.AccountId, ap.Name, ap.Tribe, ap.Stars, ap.Score, ap.Alive)
        .ShouldBe((ep.PlayerId, ep.AccountId, ep.Name, ep.Tribe, ep.Stars, ep.Score, ep.Alive));
      ap.ResearchedTechs.ShouldBe(ep.ResearchedTechs);
    }
  }

  private static Vector2I FindCapital(GameStatePacket state, int playerId) {
    var size = (int)state.WorldSize;
    for (var i = 0; i < state.Tiles.Length; i++) {
      var t = new Tile { Raw = state.Tiles[i] };
      if (t.Kind == TileKind.Village && t.Owner == playerId && t.GetCustomData<CityData>().Capital)
        return new Vector2I(i % size, i / size);
    }
    throw new Xunit.Sdk.XunitException($"capital not found for player {playerId}");
  }

  private static Tile TileAt(GameStatePacket state, Vector2I pos) =>
    new() { Raw = state.Tiles[(pos.Y * (int)state.WorldSize) + pos.X] };

  private static TroopNote NoteAt(GameStatePacket state, Vector2I pos) =>
    new() { Raw = state.TroopNotes[(pos.Y * (int)state.WorldSize) + pos.X] };

  private static CityData CityAt(GameStatePacket state, Vector2I pos) =>
    TileAt(state, pos).GetCustomData<CityData>();

  private static GamePlayerData PlayerOf(GameStatePacket state, uint playerId) =>
    state.Players.Single(p => p.PlayerId == playerId);

  private static Vector2I P(int x, int y) => new(x, y);

  private static bool IsInside(Vector2I pos, int size) =>
    pos.X >= 0 && pos.Y >= 0 && pos.X < size && pos.Y < size;
}
