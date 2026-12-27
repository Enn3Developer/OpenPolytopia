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
  private const long MOST_KILOBYTES = 75;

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
    var match = await BotMatch.OfAsync(BotMatch.Table(map, 14, tribes), seed);
    PlayAndCheck(match, TURNS);
    match.Game.Players.Max(player => player.Score).ShouldBeGreaterThan(1000);
  }

  /// <summary>
  /// Whatever people agree on, and whoever sits at the table. The large numbers are matches where something went wrong once: a centipede
  /// went to sea with its tail, and a city rose from the sea with a ship on top.
  /// </summary>
  [Theory]
  [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6), InlineData(7), InlineData(8)]
  [InlineData(276), InlineData(957), InlineData(100331), InlineData(100370)]
  public async Task TestAnyMatchHoldsTogether(int seed) => PlayAndCheck(await BotMatch.OfAsync(BotMatch.AnyTable(seed), seed), 34);

  /// <summary>
  /// Whatever a bot throws away while it thinks has to be cleaned up, and the whole server waits for that. The same seeds always make the
  /// same mess: it doesn't matter how fast a computer is, or how busy.
  /// </summary>
  [Fact]
  public async Task TestBotsClearAwayMostOfWhatTheyNeed() {
    var match = await BotMatch.OfAsync(BotMatch.Table(MapType.Continents, 11, TribeType.Imperius, TribeType.Bardur), seed: 1);
    var (game, mess, steps) = (match.Game, 0L, 0);
    while (!game.Over && game.Turn <= 25) {
      var (bot, context) = (game.CurrentPlayer, new BotTurnContext((int)game.Turn));
      while (!game.Over && game.CurrentPlayer == bot) {
        var before = GC.GetAllocatedBytesForCurrentThread();
        BotBrain.ExecuteNextStep(match.Session, bot, context);
        mess += GC.GetAllocatedBytesForCurrentThread() - before;
        steps++;
      }
    }
    (mess / steps / 1024).ShouldBeLessThan(MOST_KILOBYTES, "KB for each step: somebody makes lists of things that could just be counted");
  }

  private static void PlayAndCheck(BotMatch match, uint last) {
    var (session, game) = (match.Session, match.Game);
    var mirrors = game.Players.ToDictionary(p => p.Id, p => session.BuildState(p.Id));
    while (!game.Over && game.Turn <= last) {
      foreach (var move in match.OneTurn()) {
        CheckBoard(game);
        foreach (var (viewer, mirror) in mirrors) Apply(mirror, session.FilterUpdateFor(viewer, move.Update));
      }
      foreach (var (viewer, mirror) in mirrors) {
        if (!game.Over) CheckMirror(mirror, session.BuildState(viewer), game);
      }
    }
    CheckSnapshot(game);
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

  private static void CheckSnapshot(Game game) {
    var snapshot = game.ToSnapshot();
    var again = Field.Reopen(snapshot).ToSnapshot();
    again.Tiles.ShouldBe(snapshot.Tiles);
    again.Troops.ShouldBe(snapshot.Troops);
    again.TroopNotes.ShouldBe(snapshot.TroopNotes);
    again.BuiltTurns.ShouldBe(snapshot.BuiltTurns);
    again.TileOverlays.ShouldBe(snapshot.TileOverlays);
    again.TroopStatuses.ShouldBe(snapshot.TroopStatuses);
    (again.CentipedeChains?.Count ?? 0).ShouldBe(snapshot.CentipedeChains?.Count ?? 0, "A centipede has fallen apart");
    foreach (var (player, before) in again.Players.Zip(snapshot.Players)) player.Score.ShouldBe(before.Score);
  }
}
