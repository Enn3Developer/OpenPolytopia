namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

/// <summary>Lists games belonging to the authenticated account.</summary>
[Packet(48)]
public partial class GetMyGamesPacket : IPacket;

/// <summary>Ids of the account's active and completed games.</summary>
[Packet(49)]
public partial class MyGamesPacket : IPacket {
  public ulong[] GameIds = [];
  /// <summary>What is going on in the ones that are not over.</summary>
  public List<MyGameInfo> Games { get; set; } = [];
  public long ServerUnixMilliseconds;
}

/// <summary>A match of the account that is still being played.</summary>
[Wire]
public partial class MyGameInfo {
  public ulong GameId;
  public uint Turn;
  public uint WorldSize;
  public uint GameMode;
  public uint MapType;
  /// <summary>Turn timer: 0 for Live, 1 for 24-hour turns.</summary>
  public uint TimerMode;
  /// <summary>Whose turn it is.</summary>
  public uint CurrentPlayer;
  /// <summary>When the turn runs out, 0 if it doesn't.</summary>
  public long DeadlineUnixMilliseconds;
  public List<GamePlayerInfo> Players = [];
  public string Name = "";
}

/// <summary>Somebody in a match, as they are told to the others before opening it.</summary>
[Wire]
public partial class GamePlayerInfo {
  public uint PlayerId;
  public uint AccountId;
  public string Name = "";
  public uint Tribe;
  public byte TeamId;
  public bool Alive;
  public bool IsBot;
  public byte Paint;
  /// <summary>What there is to see of their set besides the paint.</summary>
  public Kit Kit;
}

/// <summary>Opens an existing game membership and subscribes to updates.</summary>
[Packet(50)]
public partial class JoinGamePacket : IPacket {
  public ulong GameId;
}

/// <summary>
/// Somebody comes back to a match where something has happened. After this one comes the match as they left it, then as much
/// news as it says, and then the match as it is now.
/// </summary>
[Packet(95)]
public partial class MissedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint Count;
}

/// <summary>Closes a game view without resigning.</summary>
[Packet(51)]
public partial class LeaveGamePacket : IPacket {
  public ulong GameId;
}

/// <summary>Explicitly resigns a member from a game.</summary>
[Packet(52)]
public partial class ResignGamePacket : IPacket {
  public ulong GameId;
}

/// <summary>Result of leaving or resigning from a game.</summary>
[Packet(53)]
public partial class MembershipResultPacket : IMatchNews {
  public ulong GameId { get; set; }
  public GameActionResult Result;
}

/// <summary>It's the turn of somebody who is doing something else: in the lobby, or in another match.</summary>
[Packet(102)]
public partial class YourTurnPacket : IMatchNews {
  public ulong GameId { get; set; }
  public string GameName = "";
  /// <summary>Whose turn it is: who shares a computer hears about all of them.</summary>
  public string PlayerName = "";
}
