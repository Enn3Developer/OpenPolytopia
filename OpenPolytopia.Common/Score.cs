namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;

public class Score {
  private int _value;

  public int ScoreValue {
    get => _value;
    private set => _value = value < 0 ? 0 : value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AddScore(ScoreType type) => ScoreValue += type.ToInt();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void Restore(int value) => ScoreValue = value;
}
