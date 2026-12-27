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
  private readonly Dictionary<uint, Guest> _guests = [];
  /// <summary>Where the people are whom we know, by their account. At home the same person can be in two windows.</summary>
  private readonly Dictionary<uint, List<uint>> _places = [];
  /// <summary>Those who still have to say who they are.</summary>
  private readonly HashSet<uint> _strangers = [];
  /// <summary>Who was at the connections where something has changed since <see cref="Begin"/>; null for nobody.</summary>
  private readonly Dictionary<uint, Guest?> _before = [];

  /// <summary>Who is at a connection, or a <see cref="Guest.Stranger"/>.</summary>
  public Guest this[uint connection] => _guests.GetValueOrDefault(connection, Guest.Stranger);

  /// <summary>How many people are here, whatever they do.</summary>
  public int People => _places.Count;
  public bool IsHere(uint account) => _places.ContainsKey(account);

  /// <summary>The connections of everybody whom we know.</summary>
  public IEnumerable<uint> Connections => _places.Values.SelectMany(place => place);
  /// <summary>The connections of some of them, as far as they are here.</summary>
  public IEnumerable<uint> ConnectionsOf(params IEnumerable<uint> accounts) =>
    accounts.SelectMany(account => _places.TryGetValue(account, out var place) ? place : []);

  /// <summary>The connections of everybody who is waiting since then, or even longer.</summary>
  public List<uint> WaitingSince(DateTimeOffset time) => [.. _strangers.Where(stranger => _guests[stranger].WaitingSince <= time)];

  /// <summary>Somebody has come in, and has to say who they are.</summary>
  public void Arrive(uint connection, DateTimeOffset now) {
    if (!_guests.ContainsKey(connection)) Change(connection, new Guest { WaitingSince = now });
  }

  /// <summary>Now we know who somebody is, or something about them has changed.</summary>
  public void Know(uint connection, Guest guest) => Change(connection, guest);

  /// <summary>Forgets somebody, and returns who it was.</summary>
  public Guest Leave(uint connection) {
    var guest = this[connection];
    Change(connection, null);
    return guest;
  }

  /// <summary>From here on everything can be taken back, see <see cref="Undo"/>.</summary>
  public void Begin() => _before.Clear();

  /// <summary>Nobody has come or gone since <see cref="Begin"/>.</summary>
  public void Undo() {
    foreach (var (connection, guest) in _before) Put(connection, guest);
    _before.Clear();
  }

  private void Change(uint connection, Guest? guest) {
    _before.TryAdd(connection, _guests.GetValueOrDefault(connection));
    Put(connection, guest);
  }

  private void Put(uint connection, Guest? guest) {
    if (this[connection] is { IsKnown: true } before && _places[before.Account] is var old && old.Remove(connection) && old.Count == 0)
      _places.Remove(before.Account);
    if (guest == null) _guests.Remove(connection);
    else _guests[connection] = guest;
    if (guest is { IsKnown: true }) {
      if (!_places.TryGetValue(guest.Account, out var place)) _places[guest.Account] = place = [];
      place.Add(connection);
    }
    if (guest?.WaitingSince != null) _strangers.Add(connection);
    else _strangers.Remove(connection);
  }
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
