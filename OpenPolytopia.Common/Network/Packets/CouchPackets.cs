namespace OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Somebody comes back to a match where something has happened. After this one comes the match as they left it, then as much
/// news as it says, and then the match as it is now.
/// </summary>
[GeneratedPacket]
public partial class MissedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint Count;
}

/// <summary>
/// On this computer: gives a seat to somebody who is there in person. All they need is a name, and they are always ready. The
/// answer is a <see cref="HostActionResponsePacket"/>.
/// </summary>
[GeneratedPacket]
public partial class SeatFriendPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public string Name = "";
  /// <summary>uint.MaxValue for any.</summary>
  [PacketField] public uint Tribe;
}

/// <summary>On this computer: it's somebody else's turn to look at the match. With no match, the owner comes back.</summary>
[GeneratedPacket]
public partial class SitDownPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
}

/// <summary>Who is in front of the computer now. What they see of the match comes right after.</summary>
[GeneratedPacket]
public partial class SatDownPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint AccountId;
  [PacketField] public string Name = "";
  /// <summary>Their own set, and since when, as in the <see cref="AuthenticationPacket"/>: nobody paints the one of the host by mistake.</summary>
  [PacketField] public Kit Kit;
  [PacketField] public long KitChangedAt;
}

/// <summary>The only person in a match doesn't want to wait: until it's their turn again, the bots play as fast as they can.</summary>
[GeneratedPacket]
public partial class HurryPacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>It's the turn of somebody who is doing something else: in the lobby, or in another match.</summary>
[GeneratedPacket]
public partial class YourTurnPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public string GameName = "";
  /// <summary>Whose turn it is: who shares a computer hears about all of them.</summary>
  [PacketField] public string PlayerName = "";
}

/// <summary>The same account has come in from somewhere else, and there is only one chair: this connection is about to end.</summary>
[GeneratedPacket]
public partial class ElsewherePacket : IPacket { }

internal static class CouchPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<MissedPacket>(95);
    PacketRegistrar.RegisterPacket<SeatFriendPacket>(96);
    PacketRegistrar.RegisterPacket<SitDownPacket>(97);
    PacketRegistrar.RegisterPacket<SatDownPacket>(98);
    PacketRegistrar.RegisterPacket<HurryPacket>(99);
    PacketRegistrar.RegisterPacket<YourTurnPacket>(102);
    PacketRegistrar.RegisterPacket<ElsewherePacket>(103);
  }
}
