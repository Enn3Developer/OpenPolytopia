namespace OpenPolytopia.Common.Network.Packets;

[GeneratedPacket]
public partial class SetNamePacket : IPacket {
  [PacketField] public string Name = "";
}

[GeneratedPacket]
public partial class SetNameResponsePacket : IPacket {
  [PacketField] public bool Ok;
}
