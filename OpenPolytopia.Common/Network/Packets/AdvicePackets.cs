namespace OpenPolytopia.Common.Network.Packets;

using Godot;

/// <summary>What somebody could do next.</summary>
public enum Advice : byte { EndTurn, Move, Attack, Train, Build, Capture, Research, Reward, Act, Diplomacy }

/// <summary>Asks one of the bots at the table what it would do. There is no answer when that would not be fair to somebody.</summary>
[Packet(100)]
public partial class AskAdvicePacket : IPacket {
  public ulong GameId;
}

[Packet(101)]
public partial class AdvicePacket : IMatchNews {
  public ulong GameId { get; set; }
  /// <summary>The player who gives it.</summary>
  public uint Adviser;
  public Advice Advice;
  /// <summary>Who should do something, and where. They are the same when nobody has to go anywhere.</summary>
  public Vector2I From;
  public Vector2I To;
  /// <summary>What to train or build, the action on a tile, the gift of a city, or what to say to somebody.</summary>
  public uint Subject;
  /// <summary>Who the advice is about, when it's about a player.</summary>
  public uint Target;
  public string Tech = "";
}
