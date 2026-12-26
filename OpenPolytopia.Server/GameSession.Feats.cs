namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What there is to remember of a match, besides who won it.</summary>
public partial class GameSession {
  /// <summary>Ducks that everybody has thrown. Not even a restart of the server is a reason to write them down.</summary>
  private readonly Dictionary<int, int> _ducks = [];

  public void CountDuck(int playerId) => _ducks[playerId] = _ducks.GetValueOrDefault(playerId) + 1;

  private Dictionary<int, Feats> ListFeats(Replay? replay) {
    var cells = Game.Grid.Size * Game.Grid.Size;
    return Game.Players.Where(player => player.BotDifficulty == 0).ToDictionary(player => player.Id, player => {
      var (known, total) = Game.TechCountOf(player.Id);
      return new Feats(Game.Settings.FogEnabled && Game.GetVisibleTiles(player.Id).Count == cells, known == total, player.LastAttackTurn > 0, player.MonumentsBuilt != 0, _ducks.GetValueOrDefault(player.Id), KeyJudge.Count(Game, replay, player.Id));
    });
  }

  /// <summary>Everything that has been written down of it.</summary>
  private Replay? ReadRecording() => Replay.Read(new MatchReplayPacket {
    GridSize = Game.Grid.Size, StaticTerrain = _staticTerrain, CompressedFrames = Recording,
    Players = [.. Game.Players.Select(player => new ReplayPlayerMeta { PlayerId = (uint)player.Id, Tribe = (uint)player.Tribe, TeamId = player.TeamId })]
  });
}
