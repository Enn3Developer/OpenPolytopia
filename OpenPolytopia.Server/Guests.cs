namespace OpenPolytopia.Server;

/// <summary>
/// Somebody who is connected. Nobody changes a guest, there is always another one in their place: so it's enough to put the old ones back
/// when something goes wrong.
/// </summary>
internal sealed record Guest {
  /// <summary>Whoever hasn't said who they are.</summary>
  public static readonly Guest Stranger = new();

  /// <summary>Since when they are standing in the hall without having said who they are.</summary>
  public DateTimeOffset? WaitingSince { get; init; }
  /// <summary>Who they are; 0 as long as nobody knows.</summary>
  public uint Account { get; init; }
  public string Name { get; init; } = "";
  /// <summary>What they can come back with.</summary>
  public string Token { get; init; } = "";
  /// <summary>Whose computer it is, when somebody else is sitting in front of it.</summary>
  public (uint Account, string Name)? Owner { get; init; }

  public bool IsKnown => Account != 0;
}

/// <summary>
/// Everybody who is connected, by their connection. They only come and go while somebody is alone in the <see cref="Room"/>; at the tables
/// one can look at them, and that's all.
/// </summary>
internal sealed class Guests {
  private Dictionary<uint, Guest> _guests = [];

  /// <summary>Who is at a connection, or a <see cref="Guest.Stranger"/>.</summary>
  public Guest this[uint connection] => _guests.GetValueOrDefault(connection, Guest.Stranger);

  public bool IsHere(uint account) => _guests.Values.Any(guest => guest.Account == account);

  /// <summary>The connections of everybody whom we know, or only of some of them.</summary>
  public List<uint> ConnectionsOf(Func<uint, bool>? isOne = null) =>
    [.. _guests.Where(guest => guest.Value.IsKnown && isOne?.Invoke(guest.Value.Account) != false).Select(guest => guest.Key)];

  /// <summary>The connections of everybody who is waiting since then, or even longer.</summary>
  public List<uint> WaitingSince(DateTimeOffset time) =>
    [.. _guests.Where(guest => guest.Value.WaitingSince <= time).Select(guest => guest.Key)];

  /// <summary>Somebody has come in, and has to say who they are.</summary>
  public void Arrive(uint connection, DateTimeOffset now) => _guests.TryAdd(connection, new Guest { WaitingSince = now });

  /// <summary>Now we know who somebody is, or something about them has changed.</summary>
  public void Know(uint connection, Guest guest) => _guests[connection] = guest;

  /// <summary>Forgets somebody, and returns who it was.</summary>
  public Guest Leave(uint connection) => _guests.Remove(connection, out var guest) ? guest : Guest.Stranger;

  /// <summary>Who is here right now, to go back to it with <see cref="Restore"/>.</summary>
  public IReadOnlyDictionary<uint, Guest> Remember() => new Dictionary<uint, Guest>(_guests);
  public void Restore(IReadOnlyDictionary<uint, Guest> before) => _guests = new(before);
}

/// <summary>How much somebody has asked for lately. Nobody writes that down, and it's forgotten when they go.</summary>
internal sealed class Manners {
  /// <summary>
  /// What a connection can spend at once, and what it gets back every second. Orders at a table cost 1: that's three hundred clicks before
  /// anybody has to wait for the next one, and nobody clicks fifty times a second for long.
  /// </summary>
  private const int PATIENCE = 300, PATIENCE_PER_SECOND = 50;
  private static readonly TimeSpan BETWEEN_TOKENS = TimeSpan.FromSeconds(1.2), BETWEEN_ADVICES = TimeSpan.FromSeconds(0.8);

  private readonly Patience _patience = new(PATIENCE, PATIENCE_PER_SECOND);
  private DateTimeOffset _lastToken, _lastAdvice;

  /// <inheritdoc cref="Patience.Pay"/>
  public TimeSpan Pay(int price, TimeSpan now) => _patience.Pay(price, now);

  /// <summary>Whether somebody can throw another token. If they can, they have.</summary>
  public bool MayThrow(DateTimeOffset now) => MayDo(ref _lastToken, now, BETWEEN_TOKENS);
  /// <summary>The same for asking a bot what to do.</summary>
  public bool MayAsk(DateTimeOffset now) => MayDo(ref _lastAdvice, now, BETWEEN_ADVICES);

  private static bool MayDo(ref DateTimeOffset last, DateTimeOffset now, TimeSpan pause) {
    if (now - last < pause) return false;
    last = now;
    return true;
  }
}
