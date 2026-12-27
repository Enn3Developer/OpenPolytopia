namespace OpenPolytopia.Common.Network;

using Packets;

/// <summary>
/// Every packet there is. The list is generated from the numbers that are written on them, see <see cref="PacketAttribute"/>.
/// </summary>
public static partial class PacketCatalog {
  /// <summary>An empty packet with this number, to read into; null if nobody here knows it.</summary>
  public static partial IPacket? Create(uint id);
}
