namespace OpenPolytopia.Server;

/// <summary>
/// How much somebody can ask for. Everything has a price, and time gives back what was spent. Whoever has nothing left isn't sent away:
/// they wait until they have paid, and nobody else has to wait with them.
/// </summary>
/// <param name="most">What somebody has who hasn't asked for anything in a while.</param>
/// <param name="perSecond">What they get back every second.</param>
public sealed class Patience(int most, int perSecond) {
  private double _left = most;
  private TimeSpan _last;

  /// <summary>Pays for something, and returns how long to wait before it's done.</summary>
  /// <param name="price">What it costs.</param>
  /// <param name="now">The time on any clock that only goes forward.</param>
  public TimeSpan Pay(int price, TimeSpan now) {
    _left = Math.Min(most, _left + ((now - _last).TotalSeconds * perSecond)) - price;
    _last = now;
    return _left >= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(-_left / perSecond);
  }
}
