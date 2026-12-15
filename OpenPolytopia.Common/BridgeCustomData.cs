namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;

public enum BridgeDirection { Vertical = 0, Horizontal = 1 }

public struct BridgeData : ITileCustomData {
  private const int ONE_BIT = 1;

  public BridgeDirection Direction { get; set; }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FromULong(ulong value) => Direction = (BridgeDirection)value.GetBits(ONE_BIT, 0);

  public ulong ToULong() {
    var value = 0ul;
    value.SetBits((ulong)Direction, ONE_BIT, 0);
    return value;
  }
}
