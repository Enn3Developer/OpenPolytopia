namespace OpenPolytopia.Common.Network.Packets;

using Godot;

[Packet(62)]
public partial class ChatMessagePacket : IMatchNews {
  /// <summary>Match that it is for, or 0.</summary>
  public ulong GameId { get; set; }
  /// <summary>Lobby that it is for, or 0. With neither of the two it is for everybody.</summary>
  public ulong LobbyId;
  public uint SenderId;
  public string SenderName = "";
  public string Text = "";
}

[Packet(63)]
public partial class MapPingPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint SenderId;
  public Vector2I Tile;
  public uint PingKind;
}

/// <summary>What a player can throw on the table instead of words.</summary>
public enum Reaction : byte { Laugh, Cry, Angry, Wow, Heart, Trophy, Hourglass, Duck }

/// <summary>
/// Somebody at the table throws a token that everybody sees. The server says who it was, and takes away the ones that come too
/// close to each other.
/// </summary>
[Packet(90)]
public partial class ReactionPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Reaction Reaction;
}
