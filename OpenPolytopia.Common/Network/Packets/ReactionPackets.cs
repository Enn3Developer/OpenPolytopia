namespace OpenPolytopia.Common.Network.Packets;

/// <summary>What a player can throw on the table instead of words.</summary>
public enum Reaction : byte { Laugh, Cry, Angry, Wow, Heart, Trophy, Hourglass, Duck }

/// <summary>
/// Somebody at the table throws a token that everybody sees. The server says who it was, and takes away the ones that come too
/// close to each other.
/// </summary>
[GeneratedPacket]
public partial class ReactionPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Reaction Reaction;
}

internal static class ReactionPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<ReactionPacket>(90);
  }
}
