namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What there is to say about a match when it's over: who has won, how it went, and what everybody has done.</summary>
public static class Epilogue {
  public static CompletedMatchRecord Of(GameSession match, long finishedAt) {
    var (game, settings) = (match.Game, match.Game.Settings);
    var recording = match.Recording;
    var people = game.Players.Select(player => new ReplayPlayerMeta { PlayerId = (uint)player.Id, Tribe = (uint)player.Tribe });
    var replay = Replay.Read(new MatchReplayPacket {
      GridSize = game.Grid.Size, StaticTerrain = match.Land, CompressedFrames = recording, Players = [.. people]
    });
    CompletedMatchPlayer Describe(PlayerState player) {
      var (seat, isBot) = (match.SeatOf(player.Id), player.BotDifficulty > 0);
      return new CompletedMatchPlayer(player.Id, seat.Account, seat.Name, (uint)player.Tribe, player.TeamId, player.Score, isBot) {
        Paint = seat.Paint, Kit = seat.Kit
      };
    }
    return new CompletedMatchRecord(match.Id, (uint)settings.Mode, (uint)settings.MapType, game.Grid.Size, settings.FogEnabled, game.Turn,
      game.Winner, game[game.Winner]?.TeamId ?? 0, finishedAt, game.Grid.Size, match.Land, recording, [.. game.Players.Select(Describe)]) {
      Name = match.Name, Day = match.Day, Tale = MatchTale.Of(replay), House = settings.House,
      Feats = game.Players.Where(player => player.BotDifficulty == 0)
        .ToDictionary(player => player.Id, player => FeatsOf(match, replay, player))
    };
  }

  private static Feats FeatsOf(GameSession match, Replay? replay, PlayerState player) {
    var (game, tiles) = (match.Game, match.Game.Grid.Size * match.Game.Grid.Size);
    var (known, total) = game.TechCountOf(player.Id);
    return new Feats(
      SawEverything: game.Settings.FogEnabled && game.GetVisibleTiles(player.Id).Count == tiles, KnowsEverything: known == total,
      HasAttacked: player.LastAttackTurn > 0, HasMonument: player.MonumentsBuilt != 0, Ducks: match.DucksOf(player.Id),
      Secret: KeyJudge.Count(game, replay, player.Id));
  }
}
