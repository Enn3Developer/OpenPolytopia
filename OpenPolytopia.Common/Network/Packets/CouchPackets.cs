namespace OpenPolytopia.Common.Network.Packets;

/// <summary>
/// On this computer: gives a seat to somebody who is there in person. All they need is a name, and they are always ready. The
/// answer is a <see cref="HostActionResponsePacket"/>.
/// </summary>
[Packet(96)]
public partial class SeatFriendPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public string Name = "";
  /// <summary>uint.MaxValue for any.</summary>
  public uint Tribe;
}

/// <summary>On this computer: it's somebody else's turn to look at the match. With no match, the owner comes back.</summary>
[Packet(97)]
public partial class SitDownPacket : IPacket {
  public ulong GameId;
  public uint PlayerId;
}

/// <summary>Who is in front of the computer now. What they see of the match comes right after.</summary>
[Packet(98)]
public partial class SatDownPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint AccountId;
  public string Name = "";
  /// <summary>Their own set, and since when, as in the <see cref="AuthenticationPacket"/>: nobody paints the one of the host by mistake.</summary>
  public Kit Kit;
  public long KitChangedAt;
}
