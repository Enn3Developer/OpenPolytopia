namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>How long everybody has for their turn, and what happens when it's over.</summary>
public sealed partial class GameServer {
  private static bool IsLate(GameSession match, DateTimeOffset now) =>
    !match.Game.Over && match.Clock is { Mode: TurnTimerMode.Live } clock && clock.IsExpired(now);

  /// <summary>What somebody has on the board gives them some more time for the next turn.</summary>
  private static (int Cities, int Units) ClockBonus(GameSession match, int player) =>
    ((int)match.Game.OwnedCities(player), match.Game.Troops.Troops().Count(unit => unit.Troop.Player == player));

  private void SendClock(GameSession match, IEnumerable<uint> recipients) {
    if (match.Clock?.DeadlineUtc is not { } deadline || match.Game.Over) return;
    BroadcastTo(recipients, new GameClockPacket {
      GameId = match.Id, TimerMode = (uint)match.Clock.Mode, PlayerId = (uint)match.Game.CurrentPlayer,
      DeadlineUnixMilliseconds = deadline.ToUnixTimeMilliseconds(), ServerUnixMilliseconds = Now.ToUnixTimeMilliseconds()
    });
  }

  /// <summary>Whoever has run out of time has had their turn, also when nobody has looked at the clock in the meantime.</summary>
  private void ProcessTimer(GameSession match, DateTimeOffset now) {
    if (!IsLate(match, now)) return;
    Take(match.Id);
    while (IsLate(match, now)) AdvanceExpired(match, false, match.Clock!.DeadlineUtc!.Value);
  }

  /// <summary>Lets the clock go on with whoever is playing now, if it's still running for somebody else.</summary>
  private void SynchronizeClock(GameSession match, DateTimeOffset now) {
    if (match.Clock is not { Running: true } clock || (!match.Game.Over && clock.ActivePlayer == match.Game.CurrentPlayer)) return;
    Take(match.Id);
    var (cities, units) = ClockBonus(match, clock.ActivePlayer);
    clock.Complete(cities, units, now);
    if (match.Game.Over) return;
    clock.Begin(match.Game.CurrentPlayer, now);
    SendClock(match, match.LiveAudience);
  }

  private void AdvanceExpired(GameSession match, bool kick, DateTimeOffset at) {
    var (clock, player) = (match.Clock!, match.Game.CurrentPlayer);
    var (cities, units) = ClockBonus(match, player);
    if (kick) clock.Kick(at);
    var isOut = kick || clock.Skip(cities, units, at);
    var result = isOut ? match.Game.Resign(player) : match.Game.EndTurn(player);
    if (result.Result != GameActionResult.Ok) throw new InvalidOperationException("Clock and game disagree on the current turn");
    if (isOut) Tell(match, Herald.Farewell(match, player));
    if (!match.Game.Over) clock.Begin(match.Game.CurrentPlayer, at);
    Follow(match, Herald.NextTurn(match));
    if (!match.Game.Over) SendClock(match, match.LiveAudience);
  }

  /// <summary>Whoever has a day for their turn and lets it go by can be skipped, or thrown out, by the others.</summary>
  private void ManageResolveOverdueTurn(NetworkConnection c, ResolveOverdueTurnPacket p) {
    var now = Now;
    var result = ResolveMember(c, p.GameId, out var match, out var player);
    if (result == GameActionResult.Ok) {
      var (game, clock) = (match!.Game, match.Clock);
      var isTheirs = game.CurrentPlayer != player && (game.Turn, (uint)game.CurrentPlayer) == (p.ExpectedTurn, p.ExpectedPlayer);
      result = game.Over ? GameActionResult.GameOver
        : !game[player]!.Alive ? GameActionResult.PlayerEliminated
        : isTheirs && clock is { Mode: TurnTimerMode.Daily } && clock.IsExpired(now) ? GameActionResult.Ok
        : GameActionResult.InvalidParameters;
    }
    if (result == GameActionResult.Ok) AdvanceExpired(match!, p.Kick, now);
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
  }
}
