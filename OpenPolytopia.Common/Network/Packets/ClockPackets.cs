namespace OpenPolytopia.Common.Network.Packets;

/// <summary>Authoritative UTC clock for the current turn; daily overdue clocks wait for a member to act.</summary>
[Packet(54)]
public partial class GameClockPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint TimerMode;
  public uint PlayerId;
  public long DeadlineUnixMilliseconds;
  public long ServerUnixMilliseconds;
}

/// <summary>Skips or kicks the current player of an overdue daily game.</summary>
[Packet(55)]
public partial class ResolveOverdueTurnPacket : IPacket {
  public ulong GameId;
  public bool Kick;
  public uint ExpectedTurn;
  public uint ExpectedPlayer;
}

/// <summary>The only person in a match doesn't want to wait: until it's their turn again, the bots play as fast as they can.</summary>
[Packet(99)]
public partial class HurryPacket : IPacket {
  public ulong GameId;
}
