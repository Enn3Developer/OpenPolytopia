namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>Bots play whole matches with every tribe, while the rules are checked after each of their steps.</summary>
public class BotMatchTest {
  private const int TURNS = 40;

  [Theory]
  [InlineData(1, MapType.Continents, TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji, TribeType.Kickoo)]
  [InlineData(2, MapType.Archipelago, TribeType.Aquarion, TribeType.Kickoo, TribeType.Cymanti, TribeType.Polaris)]
  [InlineData(3, MapType.Dryland, TribeType.Elyrion, TribeType.Cymanti, TribeType.Vengir, TribeType.Zebasi)]
  [InlineData(4, MapType.Lakes, TribeType.Polaris, TribeType.Aquarion, TribeType.Elyrion, TribeType.Hoodrick)]
  [InlineData(5, MapType.Continents, TribeType.XinXi, TribeType.AiMo, TribeType.Quetzali, TribeType.Yadakk)]
  [InlineData(6, MapType.Lakes, TribeType.Cymanti, TribeType.Aquarion)]
  [InlineData(7, MapType.Pangea, TribeType.Bardur, TribeType.Elyrion, TribeType.Kickoo, TribeType.Hoodrick)]
  [InlineData(8, MapType.WaterWorld, TribeType.Imperius, TribeType.Polaris, TribeType.Cymanti, TribeType.Oumaji)]
  [InlineData(9, MapType.Lakes, TribeType.Luxidoor, TribeType.AiMo, TribeType.Luxidoor, TribeType.Vengir)]
  public async Task TestBotsPlayByTheRules(int seed, MapType map, params TribeType[] tribes) {
    var data = GameData.LoadEmbedded();
    var lobby = new LobbyData { Id = 1, MaxPlayers = (uint)tribes.Length, WorldSize = 14, MapType = (uint)map };
    foreach (var (tribe, index) in tribes.Select((t, i) => (t, i))) {
      lobby.Players.Add(new LobbyPlayerData {
        PlayerId = (uint)index + 1, Name = $"{tribe}", Tribe = (uint)tribe, Ready = true, IsBot = true, BotDifficulty = 3
      });
    }
    var session = await new GameManager().CreateGameAsync(lobby, data, seed);
    var game = session.Game;
    game.Random = new Random(seed);
    var mirrors = game.Players.ToDictionary(p => p.Id, p => session.BuildState(p.Id));

    while (!game.Over && game.Turn <= TURNS) {
      var context = new BotTurnContext((seed * 1000) + (int)game.Turn);
      var player = game.CurrentPlayer;
      while (!game.Over && game.CurrentPlayer == player) {
        BotBrain.ExecuteNextStep(session, player, context);
        CheckBoard(game);
        var update = session.TakeUpdate();
        foreach (var (viewer, mirror) in mirrors) Apply(mirror, session.FilterUpdateFor(viewer, update));
      }
      foreach (var (viewer, mirror) in mirrors) {
        if (!game.Over) CheckMirror(mirror, session.BuildState(viewer), game);
      }
    }

    CheckSnapshot(game, data);
    game.Players.Max(p => p.Score).ShouldBeGreaterThan(1000);
  }

  private static void CheckBoard(Game game) {
    foreach (var (index, troop) in game.Troops.Troops()) {
      var position = game.Grid.IndexToGridPosition(index);
      var definition = game.Troops[troop.Type];
      var tile = game.Grid[index];
      var where = $"{troop.Type} of {game[(int)troop.Player]!.Tribe} at {position}, turn {game.Turn}";
      troop.Hp.ShouldBeInRange(1u, game.MaxHpAt(position), where);
      if (definition.Skills.HasSkill(Skill.Water))
        (TroopMovement.IsWater(tile) || tile.Kind == TileKind.Village || game.GetOverlay(position) == TileOverlay.Flooded).ShouldBeTrue($"{where} is a fish out of water");
      if (definition.Skills.HasSkill(Skill.Carry)) tile.Kind.ShouldNotBe(TileKind.Village, $"{where} is a ship ashore");
      if (definition.Skills.Walks() && TroopMovement.IsWater(tile))
        (tile.Roads || game.GetOverlay(position) is TileOverlay.Ice or TileOverlay.Algae)
          .ShouldBeTrue($"{where} walks on water");
      if (troop.City != 0) game.Cities[troop.City].Owner.ShouldBe((int)troop.Player, $"{where} lives with the enemy");
    }
    for (var index = 0u; index < game.Grid.Size * game.Grid.Size; index++) {
      var (tile, position) = (game.Grid[index], game.Grid.IndexToGridPosition(index));
      if (game.FindCity((uint)tile.City) is not { } city) continue;
      if (tile.Owner != city.Owner) Assert.Fail($"{position} is part of a city of {city.Owner} and belongs to {tile.Owner}, turn {game.Turn}");
      if (tile.Owner != 0 && game.TribeOf(tile.Owner) == TribeType.Polaris && TroopMovement.IsGround(tile) && !Construction.IsFrozen(game, position))
        Assert.Fail($"{position} is too warm for Polaris, turn {game.Turn}");
    }
    foreach (var player in game.Players) {
      foreach (var cityId in game.CityIdsOf(player.Id)) {
        game.Cities[cityId].Troops.ShouldBe(game.Troops.Troops().Count(e => e.Troop.City == cityId),
          $"city {cityId} of {player.Tribe} lost count of its units on turn {game.Turn}");
      }
    }
  }

  private static void Apply(GameStatePacket mirror, GameUpdate update) {
    foreach (var tile in update.Tiles) {
      mirror.Tiles[tile.Index] = tile.Tile;
      mirror.Troops[tile.Index] = tile.Troop;
      mirror.TileOverlays[tile.Index] = tile.Overlay;
      mirror.TroopStatuses[tile.Index] = tile.TroopStatus;
      mirror.TroopNotes[tile.Index] = tile.TroopNote;
      mirror.BuiltTurns[tile.Index] = tile.BuiltTurn;
    }
  }

  /// <summary>What a player has pieced together from updates has to be what a fresh look at the match shows.</summary>
  private static void CheckMirror(GameStatePacket mirror, GameStatePacket fresh, Game game) {
    for (var i = 0u; i < fresh.Tiles.Length; i++) {
      if (mirror.Tiles[i] == fresh.Tiles[i] && mirror.Troops[i] == fresh.Troops[i] &&
          mirror.TileOverlays[i] == fresh.TileOverlays[i] && mirror.TroopStatuses[i] == fresh.TroopStatuses[i] &&
          mirror.TroopNotes[i] == fresh.TroopNotes[i] && mirror.BuiltTurns[i] == fresh.BuiltTurns[i])
        continue;
      var (seen, real) = (new TroopData { Raw = mirror.Troops[i] }, new TroopData { Raw = fresh.Troops[i] });
      Assert.Fail($"tile {game.Grid.IndexToGridPosition(i)} is out of date on turn {game.Turn}: " +
                  $"{seen.Type} {seen.Raw:x} instead of {real.Type} {real.Raw:x}");
    }
  }

  private static void CheckSnapshot(Game game, GameData data) {
    var snapshot = game.ToSnapshot();
    var troops = new TroopManager(snapshot.GridSize);
    troops.RegisterTroops(data.TroopsSerializedData);
    var again = Game.Restore(snapshot, troops, data.Tribes, data.Buildings, data.TechTreeDefinition).ToSnapshot();
    again.Tiles.ShouldBe(snapshot.Tiles);
    again.Troops.ShouldBe(snapshot.Troops);
    again.TroopNotes.ShouldBe(snapshot.TroopNotes);
    again.BuiltTurns.ShouldBe(snapshot.BuiltTurns);
    again.TileOverlays.ShouldBe(snapshot.TileOverlays);
    again.TroopStatuses.ShouldBe(snapshot.TroopStatuses);
  }
}
