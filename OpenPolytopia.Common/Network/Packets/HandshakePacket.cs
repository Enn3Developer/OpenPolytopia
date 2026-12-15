namespace OpenPolytopia.Common.Network.Packets;

[GeneratedPacket]
public partial class HandshakePacket : IPacket {
  [PacketField] public string Version = "";
}

[GeneratedPacket]
public partial class HandshakeResponsePacket : IPacket {
  [PacketField] public bool Ok;
  [PacketField] public uint PlayerId { get; set; }
}
