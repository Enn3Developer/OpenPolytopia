namespace OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Sent periodically by the server to check if a client is still alive
/// </summary>
/// <remarks>
/// The client echoes it back; a client that doesn't send anything for too long gets disconnected
/// </remarks>
[Packet(0)]
public partial class KeepAlivePacket : IPacket;

[Packet(1)]
public partial class HandshakePacket : IPacket {
  public string Version = "";
}

[Packet(2)]
public partial class HandshakeResponsePacket : IPacket {
  public bool Ok;
  public uint PlayerId { get; set; }
}

/// <summary>
/// The game asks every now and then whether the server is still there, and how the match on its screen is going. Servers before 0.5.1
/// don't know the question, and don't say anything.
/// </summary>
[Packet(122)]
public partial class PulsePacket : IPacket {
  /// <summary>Comes back as it is: whoever has asked knows how long ago that was.</summary>
  public uint Stamp;
  /// <summary>The match on screen, or 0.</summary>
  public ulong GameId;
}

/// <summary>
/// Everything that has happened in the match before this has also been told before this. A game that thinks that it's somebody else's
/// turn has missed something.
/// </summary>
[Packet(123)]
public partial class PulseResponsePacket : IMatchNews {
  public uint Stamp;
  /// <summary>The match that the question was about.</summary>
  public ulong GameId { get; set; }
  /// <summary>Whether whoever asks is told what happens there.</summary>
  public bool IsThere;
  /// <summary>The turn, or 0 for those who only watch: they may see an older one.</summary>
  public uint Turn;
  public uint CurrentPlayer;
}
