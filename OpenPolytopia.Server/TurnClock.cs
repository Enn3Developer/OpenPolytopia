namespace OpenPolytopia.Server;

public enum TurnTimerMode { Live, Daily, None }
public enum TurnClockDecision { None, Completed, TimedOut, Eliminated, Overdue }

public class TurnClockPlayerState {
  public int PlayerId { get; set; }
  public double RemainingSeconds { get; set; }
  public int Timeouts { get; set; }
  public bool Eliminated { get; set; }
}

public class TurnClockState {
  public TurnTimerMode Mode { get; set; }
  public int ActivePlayer { get; set; }
  public DateTimeOffset? TurnStartedUtc { get; set; }
  public DateTimeOffset? DeadlineUtc { get; set; }
  public List<TurnClockPlayerState> Players { get; set; } = [];
}

/// <summary>Pure turn clock bookkeeper driven by caller-supplied timestamps.</summary>
public class TurnClock {
  public const double INITIAL_BANK_SECONDS = 60d;
  public const double TURN_BONUS_SECONDS = 8d;
  public const double CITY_BONUS_SECONDS = 12d;
  public const double UNIT_BONUS_SECONDS = 1d;
  public const int TIMEOUTS_BEFORE_ELIMINATION = 3;
  public static readonly TimeSpan DailyTurnLength = TimeSpan.FromHours(24);

  private readonly Dictionary<int, TurnClockPlayerState> _players;
  public TurnTimerMode Mode { get; }
  public int ActivePlayer { get; private set; }
  public DateTimeOffset? TurnStartedUtc { get; private set; }
  public DateTimeOffset? DeadlineUtc { get; private set; }
  public bool Running => ActivePlayer != 0;
  public IReadOnlyDictionary<int, TurnClockPlayerState> Players => _players;

  public TurnClock(TurnTimerMode mode, IEnumerable<int> playerIds) {
    if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
    ArgumentNullException.ThrowIfNull(playerIds);
    Mode = mode;
    _players = playerIds.ToDictionary(id => id,
      id => new TurnClockPlayerState { PlayerId = id, RemainingSeconds = INITIAL_BANK_SECONDS });
  }

  private TurnClock(TurnClockState state) {
    ArgumentNullException.ThrowIfNull(state);
    if (!Enum.IsDefined(state.Mode) || state.Players == null || state.Players.Count is < 1 or > 16 ||
        state.Players.Any(p => p.PlayerId is < 1 or > 16 || !double.IsFinite(p.RemainingSeconds) ||
          p.RemainingSeconds < 0 || p.Timeouts < 0) ||
        (state.ActivePlayer == 0 && (state.DeadlineUtc != null || state.TurnStartedUtc != null)) ||
        (state.ActivePlayer != 0 && ((state.DeadlineUtc == null) != (state.Mode == TurnTimerMode.None) || state.TurnStartedUtc == null ||
          state.DeadlineUtc < state.TurnStartedUtc ||
          !state.Players.Any(p => p.PlayerId == state.ActivePlayer && !p.Eliminated))))
      throw new ArgumentException("Invalid saved clock", nameof(state));
    Mode = state.Mode;
    ActivePlayer = state.ActivePlayer;
    TurnStartedUtc = state.TurnStartedUtc?.ToUniversalTime();
    DeadlineUtc = state.DeadlineUtc?.ToUniversalTime();
    _players = state.Players.ToDictionary(p => p.PlayerId, Clone);
  }

  public static TurnClock FromSnapshot(TurnClockState state) => new(state);
  public TurnClockState ToSnapshot() => new() {
    Mode = Mode, ActivePlayer = ActivePlayer, TurnStartedUtc = TurnStartedUtc,
    DeadlineUtc = DeadlineUtc, Players = [.. _players.Values.Select(Clone)]
  };

  public void Begin(int playerId, DateTimeOffset now) {
    if (Running) throw new InvalidOperationException($"turn of player {ActivePlayer} is still running");
    var player = PlayerOrThrow(playerId);
    if (player.Eliminated) throw new ArgumentException($"player {playerId} was eliminated", nameof(playerId));
    var start = now.ToUniversalTime();
    ActivePlayer = playerId;
    TurnStartedUtc = start;
    DeadlineUtc = Mode switch {
      TurnTimerMode.None => null,
      TurnTimerMode.Daily => start + DailyTurnLength,
      _ => start + TimeSpan.FromSeconds(Math.Max(0d, player.RemainingSeconds))
    };
  }

  public bool IsExpired(DateTimeOffset now) => DeadlineUtc is { } d && now.ToUniversalTime() >= d;
  public TurnClockDecision Poll(DateTimeOffset now) =>
    !Running || !IsExpired(now) ? TurnClockDecision.None
      : Mode == TurnTimerMode.Daily ? TurnClockDecision.Overdue : TurnClockDecision.TimedOut;
  public TimeSpan Remaining(DateTimeOffset now) =>
    DeadlineUtc is { } d && d - now.ToUniversalTime() is var left && left > TimeSpan.Zero ? left : TimeSpan.Zero;

  public TimeSpan BankOf(int playerId, DateTimeOffset now) {
    var player = PlayerOrThrow(playerId);
    return Mode != TurnTimerMode.Live ? TimeSpan.Zero
      : playerId == ActivePlayer ? Remaining(now) : TimeSpan.FromSeconds(Math.Max(0d, player.RemainingSeconds));
  }
  public TurnClockDecision Complete(int cities, int units, DateTimeOffset now) {
    EndTurn(cities, units, now);
    return TurnClockDecision.Completed;
  }
  public TurnClockDecision Skip(int cities, int units, DateTimeOffset now) {
    var player = RequireExpiredPlayer(now);
    EndTurn(cities, units, now);
    player.Timeouts++;
    if (Mode != TurnTimerMode.Live || player.Timeouts < TIMEOUTS_BEFORE_ELIMINATION) return TurnClockDecision.TimedOut;
    player.Eliminated = true;
    return TurnClockDecision.Eliminated;
  }
  public TurnClockDecision Kick(DateTimeOffset now) {
    var player = RequireExpiredPlayer(now);
    EndTurn(0, 0, now);
    player.Timeouts = TIMEOUTS_BEFORE_ELIMINATION;
    player.Eliminated = true;
    return TurnClockDecision.Eliminated;
  }
  private TurnClockPlayerState RequireExpiredPlayer(DateTimeOffset now) {
    if (!Running) throw new InvalidOperationException("no turn is running");
    if (!IsExpired(now)) throw new InvalidOperationException($"turn of player {ActivePlayer} hasn't expired yet");
    return _players[ActivePlayer];
  }
  private void EndTurn(int cities, int units, DateTimeOffset now) {
    if (!Running) throw new InvalidOperationException("no turn is running");
    if (Mode == TurnTimerMode.Live)
      _players[ActivePlayer].RemainingSeconds = Remaining(now).TotalSeconds +
        TURN_BONUS_SECONDS + (CITY_BONUS_SECONDS * cities) + (UNIT_BONUS_SECONDS * units);
    ActivePlayer = 0;
    TurnStartedUtc = null;
    DeadlineUtc = null;
  }

  private TurnClockPlayerState PlayerOrThrow(int playerId) =>
    _players.TryGetValue(playerId, out var player)
      ? player : throw new ArgumentException($"player {playerId} isn't part of this clock", nameof(playerId));
  private static TurnClockPlayerState Clone(TurnClockPlayerState p) => new() {
    PlayerId = p.PlayerId, RemainingSeconds = p.RemainingSeconds, Timeouts = p.Timeouts, Eliminated = p.Eliminated
  };
}
