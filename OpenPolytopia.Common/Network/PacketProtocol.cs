namespace OpenPolytopia.Common.Network;

using System.IO;
using Packets;

public class ProtocolViolationException(string message) : Exception(message);

/// <summary>Wire framing: [uint content length][uint packet id][payload], big-endian.</summary>
public static class PacketProtocol {
  public static void FramePacket(IPacket packet, List<byte> bytes) {
    var startIndex = bytes.Count;
    PacketRegistrar.GetPacketId(packet).Serialize(bytes);
    packet.Serialize(bytes);

    var contentLength = (uint)(bytes.Count - startIndex);
    if (contentLength > NetworkConstants.MAX_PACKET_SIZE) {
      bytes.RemoveRange(startIndex, bytes.Count - startIndex);
      throw new ProtocolViolationException($"Packet too big: {contentLength} bytes");
    }

    bytes.InsertRange(startIndex, contentLength.Serialize());
  }

  public static byte[] FramePacket(IPacket packet) {
    List<byte> bytes = [];
    FramePacket(packet, bytes);
    return [.. bytes];
  }

  /// <summary>Reads the next packet; null if it's one that nobody here knows.</summary>
  public static Task<IPacket?> ReadPacketAsync(Stream stream, CancellationToken ct = default) =>
    ReadPacketAsync(stream, NetworkConstants.MAX_PACKET_SIZE, ct);

  /// <param name="stream">Where it comes from.</param>
  /// <param name="longest">How many bytes it may have, before anybody makes room for them.</param>
  /// <param name="ct">Stops waiting for it.</param>
  public static async Task<IPacket?> ReadPacketAsync(Stream stream, uint longest, CancellationToken ct = default) {
    var header = new byte[4];
    await stream.ReadExactlyAsync(header, ct);
    var index = 0u;
    var contentLength = UIntSerialization.Read(header, ref index);

    if (contentLength < 4 || contentLength > longest)
      throw new ProtocolViolationException($"Invalid packet length: {contentLength}");

    var content = new byte[contentLength];
    await stream.ReadExactlyAsync(content, ct);

    index = 0u;
    var packet = PacketRegistrar.CreatePacket(UIntSerialization.Read(content, ref index));
    if (packet == null) return null;

    try {
      packet.Deserialize(content, ref index);
    }
    catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException
                                or OverflowException or InvalidDataException) {
      throw new ProtocolViolationException($"Malformed payload for packet {packet.GetType().Name}");
    }

    if (index != content.Length)
      throw new ProtocolViolationException($"Malformed payload length for packet {packet.GetType().Name}");

    return packet;
  }
}
