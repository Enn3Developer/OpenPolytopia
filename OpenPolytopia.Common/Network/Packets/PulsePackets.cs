namespace OpenPolytopia.Common.Network.Packets;

/// <summary>
/// The game asks every now and then whether the server is still there, and how the match on its screen is going. Servers before 0.5.1
/// don't know the question, and don't say anything.
/// </summary>
[GeneratedPacket]
public partial class PulsePacket : IPacket {
  /// <summary>Comes back as it is: whoever has asked knows how long ago that was.</summary>
  [PacketField] public uint Stamp;
  /// <summary>The match on screen, or 0.</summary>
  [PacketField] public ulong GameId;
}

/// <summary>
/// Everything that has happened in the match before this has also been told before this. A game that thinks that it's somebody else's
/// turn has missed something.
/// </summary>
[GeneratedPacket]
public partial class PulseResponsePacket : IPacket {
  [PacketField] public uint Stamp;
  /// <summary>The match that the question was about.</summary>
  [PacketField] public ulong GameId;
  /// <summary>Whether whoever asks is told what happens there.</summary>
  [PacketField] public bool IsThere;
  /// <summary>The turn, or 0 for those who only watch: they may see an older one.</summary>
  [PacketField] public uint Turn;
  [PacketField] public uint CurrentPlayer;
}

internal static class PulsePacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<PulsePacket>(122);
    PacketRegistrar.RegisterPacket<PulseResponsePacket>(123);
  }
}
