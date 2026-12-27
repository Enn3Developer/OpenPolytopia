namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What servers before 0.4.0 wrote down at every turn of a match; the ones that were being played then still have some.</summary>
public sealed record OldReplayFrame(uint Turn, byte[] PackedTiles, int[] Scores);

/// <summary>Writes down everything that happens in a match, for whoever wants to watch it again, see <see cref="Replay"/>.</summary>
internal sealed class Scribe {
  private readonly Game _game;
  /// <summary>The land as it was when the match began.</summary>
  private readonly byte[] _land;
  private ReplayRecorder _recorder;

  /// <param name="game">The match.</param>
  /// <param name="board">All of the board as it is now.</param>
  public Scribe(Game game, GameUpdate board) {
    _game = game;
    _land = [.. Enumerable.Range(0, (int)(game.Grid.Size * game.Grid.Size)).Select(index => (byte)game.Grid[(uint)index].Kind)];
    _recorder = Begin();
    _recorder.Add(Lay(board));
  }

  public byte[] Land => _land;
  public byte[] Recording => _recorder.ToArray();
  /// <inheritdoc cref="ReplayRecorder.TakePages"/>
  public List<ReplayPage> TakePages() => _recorder.TakePages();

  private ReplayRecorder Begin() => new(_game.Grid.Size, _game.Settings.MaxTurns, [.. _game.Players.Select(player => (uint)player.Id)]);
  private ReplayFrame Lay(GameUpdate board) => Frame(ReplayEvent.Board, _game.CurrentPlayer, _game.Turn, board);
  private static ReplayFrame Frame(ReplayEvent what, int player, uint number, GameUpdate update) =>
    new() { Event = what, Player = (uint)player, Numbers = [number], Update = update };

  private bool KnowsTheTurn => (_recorder.Turn, _recorder.CurrentPlayer) == (_game.Turn, (uint)_game.CurrentPlayer);

  /// <summary>Writes down what has just happened, in the words that everybody was told about it.</summary>
  public void Write(IPacket? news, GameUpdate update) {
    var frame = news == null ? null : ReplayFrame.Of(news, update);
    _recorder.Add(frame == null || (frame.Event == ReplayEvent.Turn && KnowsTheTurn) ? Lay(update) : frame);
    // Whoever gives up passes the turn without a word.
    if (!_game.Over && !KnowsTheTurn) _recorder.Add(Frame(ReplayEvent.Turn, _game.CurrentPlayer, _game.Turn, new GameUpdate()));
  }

  /// <summary>The last line.</summary>
  public void Finish(GameUpdate update) => _recorder.Add(Frame(ReplayEvent.End, _game.Winner, (uint)_game.Winner, update));

  /// <summary>
  /// Goes on with what somebody has written before. It may be missing, or in the old form: what it doesn't know about the present is added
  /// at the end.
  /// </summary>
  public void Resume(IReadOnlyList<ReplayPage> pages, IReadOnlyList<OldReplayFrame>? oldFrames, GameUpdate board) {
    if (pages.Count == 0 && oldFrames is not { Count: > 0 }) return;
    try { _recorder = pages.Count > 0 ? ReplayRecorder.Resume(pages) : Translate(oldFrames!); }
    catch (Exception e) when (e is InvalidDataException or IOException) {
      // A match is worth more than its replay, which starts from here.
      Console.WriteLine($"The recording of a match is lost: {e.Message}");
      return;
    }
    if (_recorder.IsNews(board)) _recorder.Add(Lay(board));
  }

  private ReplayRecorder Translate(IReadOnlyList<OldReplayFrame> oldFrames) {
    var recorder = Begin();
    var players = _game.Players.Select(player => new ReplayPlayerMeta { PlayerId = (uint)player.Id, Tribe = (uint)player.Tribe }).ToList();
    foreach (var frame in Replay.FromBorders(_land, players, [.. oldFrames.Select(old => (old.Turn, old.PackedTiles, old.Scores))]))
      recorder.Add(frame);
    return recorder;
  }
}
