namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The bots have something to say too.</summary>
public partial class GameServer {
  /// <summary>Nobody answers before they have finished reading.</summary>
  private static readonly TimeSpan THINKING_TIME = TimeSpan.FromSeconds(1.6);

  private readonly Dictionary<ulong, BotTalk> _talks = [];

  /// <summary>When each connection has thrown its last token.</summary>
  private readonly Dictionary<uint, DateTimeOffset> _thrown = [];
  private static readonly TimeSpan BETWEEN_TOKENS = TimeSpan.FromSeconds(1.2);

  private BotTalk TalkOf(GameSession session) => _talks.TryGetValue(session.Id, out var talk) ? talk : _talks[session.Id] = new BotTalk();

  /// <summary>Everybody at the table hears it, or sees it: sometimes a token says it better.</summary>
  private void Speak(GameSession session, BotTalk.Remark? remark) {
    if (remark is not { } said) return;
    if (BotTalk.TokenFor(said.Topic) is { } token) {
      Throw(session, said.Bot, token);
      return;
    }
    BroadcastTo(session.ConnectionIds, new ChatMessagePacket {
      GameId = session.Id, SenderId = session.Accounts[said.Bot], SenderName = session.Names.GetValueOrDefault(said.Bot, ""), Text = said.Text
    });
  }

  private void Throw(GameSession session, int playerId, Reaction reaction) =>
    BroadcastTo(session.ConnectionIds.Concat(session.SpectatorConnections), new ReactionPacket { GameId = session.Id, PlayerId = (uint)playerId, Reaction = reaction });

  private void ManageReaction(NetworkConnection c, ReactionPacket p) {
    if (_gameManager[p.GameId] is not { } session || session.PlayerIdOf(c.Id) is not (> 0 and var playerId) || !Enum.IsDefined(p.Reaction)) return;
    var now = _timeProvider.GetUtcNow();
    if (_thrown.TryGetValue(c.Id, out var last) && now - last < BETWEEN_TOKENS) return;
    _thrown[c.Id] = now;
    Throw(session, playerId, p.Reaction);
    if (BotTalk.ThrowBack(session, p.Reaction) is { } back) _ = LaterAsync(session.Id, match => Throw(match, back.Bot, back.Reaction));
  }

  /// <summary>Does something at a table after the time it takes to think about it.</summary>
  private async Task LaterAsync(ulong gameId, Action<GameSession> act) {
    Interlocked.Increment(ref _activeRequests);
    try {
      await Task.Delay(BotPause == TimeSpan.Zero ? BotPause : THINKING_TIME, _cts.Token);
      await WithStateAsync(() => {
        if (_gameManager[gameId] is { Game.Over: false } session) act(session);
        return Task.CompletedTask;
      });
    }
    catch (OperationCanceledException) { }
    finally { Interlocked.Decrement(ref _activeRequests); }
  }
}
