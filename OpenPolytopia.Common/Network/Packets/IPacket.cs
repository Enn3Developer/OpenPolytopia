namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

/// <summary>
/// What clients and servers say to each other: <c>[uint length][uint number][everything in it]</c>, where the length counts the number and
/// everything in it. The number is on its <see cref="PacketAttribute"/>.
/// </summary>
public interface IPacket : INetworkSerializable {
  /// <summary>The number on the wire.</summary>
  public uint Id { get; }
}

/// <summary>What somebody wants to do in a match when it's their turn.</summary>
public interface IOrder : IPacket {
  /// <summary>The turn that they have in front of them: by the time it arrives it can be over. 0 if it doesn't matter.</summary>
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
}

/// <summary>What the server says to an order: yes, or why not. What has happened because of a yes comes right behind it.</summary>
public interface IAnswer : IPacket {
  public GameActionResult Result { get; set; }
}

/// <summary>What somebody wants at a table where the match hasn't begun yet.</summary>
public interface ITableWish : IPacket {
  public ulong LobbyId { get; set; }
}

/// <summary>
/// What the server says to a wish: yes, or why not. What the table looks like after a yes comes right behind it, to everybody.
/// </summary>
public interface ITableAnswer : IPacket {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

/// <summary>What the server says about one match. Whoever has another one in front of them has no use for it.</summary>
public interface IMatchNews : IPacket {
  public ulong GameId { get; }
}
