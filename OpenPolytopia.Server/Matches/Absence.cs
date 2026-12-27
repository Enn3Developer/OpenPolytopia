namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// What somebody misses while they are away: how they left the match, and everything they would have seen since then. It's only kept in
/// memory: after a restart it begins again.
/// </summary>
/// <param name="then">The match in their eyes when they looked away, ready to be sent.</param>
public sealed class Absence(byte[] then) {
  /// <summary>Whoever has missed more than this only gets to see the end of it.</summary>
  private const int MOST_NEWS = 400, MOST_BYTES = 1 << 20;
  /// <summary>
  /// News travel together: a connection only has room for so many things waiting to be sent, and whoever can't keep up is left behind.
  /// </summary>
  private const int PARCEL_BYTES = 1 << 15;

  private readonly List<List<byte>> _parcels = [];
  private int _size;

  public byte[] Then { get; } = then;
  /// <summary>How many news there are.</summary>
  public int Count { get; private set; }
  /// <summary>All of them, one after the other, ready to be sent.</summary>
  public IEnumerable<byte[]> Parcels => _parcels.Select(parcel => parcel.ToArray());
  public bool IsTooLong => Count >= MOST_NEWS || _size >= MOST_BYTES;

  /// <summary>Puts all of it into as little room as possible, for a match that is asleep.</summary>
  internal FoldedAbsence Fold() => new(Press.Fold(Then), [.. Parcels.Select(parcel => Press.Fold(parcel))], Count);

  internal static Absence Unfold(FoldedAbsence folded) {
    var absence = new Absence(Press.Unfold(folded.Then)) { Count = folded.Count };
    absence._parcels.AddRange(folded.Parcels.Select(parcel => Press.Unfold(parcel).ToList()));
    absence._size = absence._parcels.Sum(parcel => parcel.Count);
    return absence;
  }

  public void Add(IPacket news) {
    var frame = PacketProtocol.FramePacket(news);
    if (_parcels.Count == 0 || _parcels[^1].Count >= PARCEL_BYTES) _parcels.Add([]);
    _parcels[^1].AddRange(frame);
    Count++;
    _size += frame.Length;
  }
}

/// <summary>What somebody misses in a match that is asleep, see <see cref="Absence"/>.</summary>
internal sealed record FoldedAbsence(byte[] Then, IReadOnlyList<byte[]> Parcels, int Count);
