namespace OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Something looks different on tiles that a player knows, because of something that they can't see: there is a village below the
/// clouds that belongs to somebody now, and the land around it does too. What it was is nobody's business.
/// </summary>
[GeneratedPacket]
public partial class LandChangedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public GameUpdate Update = new();
}

internal static class LandChangedPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<LandChangedPacket>(116);
  }
}
