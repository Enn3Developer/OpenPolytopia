namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// Lets the bots play, one move at a time, and slowly enough to follow them. Somebody stays with a match for as long as bots have to play
/// there, and goes when it's the turn of a person.
/// </summary>
internal sealed class BotRunner(GameServer server) {
  private static readonly TimeSpan UNSEEN_PAUSE = TimeSpan.FromMilliseconds(25);
  /// <summary>Between two moves of a bot when nobody wants to wait: still enough to see that something is moving.</summary>
  private static readonly TimeSpan HURRIED_PAUSE = TimeSpan.FromMilliseconds(90);
  /// <summary>With less time than this on its clock a bot doesn't wait for anybody.</summary>
  private static readonly TimeSpan HURRY = TimeSpan.FromSeconds(15);
  /// <summary>Moves in a turn after which a bot stops taking its time.</summary>
  private const int PATIENCE = 10;

  /// <summary>Who is with which match: the next one may begin before the last one has quite gone.</summary>
  private readonly ConcurrentDictionary<ulong, Keeper> _keepers = new();

  /// <summary>Whoever is with a match, and what the bot there has in mind for its turn.</summary>
  private sealed class Keeper {
    public uint Turn { get; private set; }
    public int Bot { get; private set; }
    public BotTurnContext Context { get; private set; } = new();
    /// <summary>Whether the bot doesn't know any more what it was doing. Then all that it can do is to end its turn.</summary>
    public bool IsConfused { get; set; }
    /// <summary>Whether nobody wants to watch.</summary>
    public bool IsHurried { get; set; }

    /// <summary>With a new turn a bot begins to think anew.</summary>
    public void Look(Game game) {
      if ((game.Turn, game.CurrentPlayer) == (Turn, Bot)) return;
      (Turn, Bot, Context, IsConfused) = (game.Turn, game.CurrentPlayer, new BotTurnContext(), false);
    }
  }

  /// <summary>A bot has got confused. The move that it was thinking about has never happened.</summary>
  private sealed class LostThreadException(Exception reason) : Exception("A bot has lost the thread", reason);

  private static bool IsNext(GameSession match) =>
    match.Game is { Over: false } game && game[game.CurrentPlayer] is { BotDifficulty: > 0, Alive: true };

  /// <summary>Has a look at a match, and stays with it if it's the turn of a bot and nobody is there yet.</summary>
  public void Wake(GameSession match) {
    if (server.IsStopping || !IsNext(match)) return;
    var keeper = new Keeper();
    if (_keepers.TryAdd(match.Id, keeper)) _ = server.BusyAsync(() => StayAsync(match.Id, keeper));
  }

  /// <summary>Nobody wants to watch: the bots of a match go faster, until a person is next.</summary>
  public void Hurry(GameSession match) {
    if (_keepers.TryGetValue(match.Id, out var keeper)) keeper.IsHurried = true;
  }

  private async Task StayAsync(ulong match, Keeper keeper) {
    try {
      while (await MoveAsync(match, keeper) is { } pause) await server.WaitAsync(pause);
    }
    catch (OperationCanceledException) { }
    // It's nothing that has to do with the bot: in the next round somebody has another look at the match.
    catch (Exception e) { Console.Error.WriteLine($"The bot in match {match} has stopped playing: {e}"); }
    finally { Leave(match, keeper); }
  }

  private void Leave(ulong match, Keeper keeper) => _keepers.TryRemove(new(match, keeper));

  /// <summary>One move. Returns how long to wait until the next one, or null when there is nothing more to do here.</summary>
  private async Task<TimeSpan?> MoveAsync(ulong id, Keeper keeper) {
    TimeSpan? pause = null;
    try {
      await server.AtTableAsync(id, "the move of a bot", () => {
        if (server.Take(id) is { } match && IsNext(match)) pause = Move(match, keeper);
        // Whoever comes to the table next has to see that nobody is here any more, or they wouldn't call anybody.
        if (pause == null) Leave(id, keeper);
      });
    }
    catch (LostThreadException e) {
      // Whatever has confused it would confuse it again, and the others would wait forever.
      Console.Error.WriteLine($"The bot in match {id} doesn't know what to do, and ends its turn: {e}");
      (keeper.IsConfused, pause) = (true, TimeSpan.Zero);
    }
    return pause;
  }

  private TimeSpan? Move(GameSession match, Keeper keeper) {
    // Once the last person is out of it nobody cares how it ends, unless somebody is still watching.
    if (!match.IsAnybodyLeft && (match.Day != null || !match.IsWatched)) {
      match.Game.Finish();
      server.EndGame(match);
      return null;
    }
    keeper.Look(match.Game);
    var isSeen = server.Follow(match, keeper.IsConfused ? Herald.EndTurn(match, keeper.Bot) : Think(match, keeper));
    return IsNext(match) ? PauseAfter(match, keeper, isSeen) : null;
  }

  private Outcome Think(GameSession match, Keeper keeper) {
    try { return server.Brain(match, keeper.Bot, keeper.Context); }
    catch (Exception e) { throw new LostThreadException(e); }
  }

  /// <summary>
  /// How long a bot waits before its next move: enough to follow what it does, unless nobody is looking or its clock is about to run out.
  /// Long turns get faster towards the end.
  /// </summary>
  private TimeSpan PauseAfter(GameSession match, Keeper keeper, bool isSeen) {
    var isLate = match.Clock is { Mode: TurnTimerMode.Live } clock && clock.Remaining(server.Now) < HURRY;
    var most = keeper.IsHurried ? HURRIED_PAUSE : !isSeen || isLate ? UNSEEN_PAUSE
      : keeper.Context.ActionsTaken > PATIENCE ? server.BotPause / 2 : server.BotPause;
    return most < server.BotPause ? most : server.BotPause;
  }
}
