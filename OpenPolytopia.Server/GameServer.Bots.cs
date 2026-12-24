namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>The bots have something to say too.</summary>
public partial class GameServer {
  /// <summary>Nobody answers before they have finished reading.</summary>
  private static readonly TimeSpan THINKING_TIME = TimeSpan.FromSeconds(1.6);

  private readonly Dictionary<ulong, BotTalk> _talks = [];

  private BotTalk TalkOf(GameSession session) => _talks.TryGetValue(session.Id, out var talk) ? talk : _talks[session.Id] = new BotTalk();

  /// <summary>Everybody at the table hears it.</summary>
  private void Speak(GameSession session, (int Bot, string Text)? words) {
    if (words is not { } said) return;
    BroadcastTo(session.ConnectionIds, new ChatMessagePacket {
      GameId = session.Id, SenderId = session.Accounts[said.Bot], SenderName = session.Names.GetValueOrDefault(said.Bot, ""), Text = said.Text
    });
  }

  private async Task SpeakLaterAsync(ulong gameId, (int Bot, string Text) words) {
    Interlocked.Increment(ref _activeRequests);
    try {
      await Task.Delay(BotPause == TimeSpan.Zero ? BotPause : THINKING_TIME, _cts.Token);
      await WithStateAsync(() => {
        if (_gameManager[gameId] is { Game.Over: false } session) Speak(session, words);
        return Task.CompletedTask;
      });
    }
    catch (OperationCanceledException) { }
    finally { Interlocked.Decrement(ref _activeRequests); }
  }
}
