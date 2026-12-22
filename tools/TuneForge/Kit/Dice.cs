namespace TuneForge.Kit;

/// <summary>Repeatable chance: the same seed always gives the same performance.</summary>
public sealed class Dice {
  private uint _state;

  public Dice(uint seed) {
    _state = (seed * 2654435769u) ^ 0x5BD1E995u;
    if (_state == 0) _state = 1;
    for (var i = 0; i < 4; i++) Next();
  }

  /// <summary>Anything from 0 to 1.</summary>
  public double Next() {
    _state ^= _state << 13;
    _state ^= _state >> 17;
    _state ^= _state << 5;
    return _state / 4294967296.0;
  }

  /// <summary>Anything between minus and plus <paramref name="amount"/>.</summary>
  public double Spread(double amount) => ((Next() * 2) - 1) * amount;

  /// <summary>A bell curve around zero, with <paramref name="deviation"/> as its standard deviation.</summary>
  public double Bell(double deviation) => (Next() + Next() + Next() + Next() - 2) * 1.732 * deviation;

  /// <summary>Another set of dice that has nothing to do with this one.</summary>
  public Dice Branch(int index) => new(_state ^ ((uint)(index + 1) * 374761393u));
}
