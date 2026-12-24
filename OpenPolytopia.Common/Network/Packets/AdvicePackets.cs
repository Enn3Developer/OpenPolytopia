namespace OpenPolytopia.Common.Network.Packets;

using Godot;

/// <summary>What somebody could do next.</summary>
public enum Advice : byte { EndTurn, Move, Attack, Train, Build, Capture, Research, Reward, Act, Diplomacy }

/// <summary>Asks one of the bots at the table what it would do. There is no answer when that would not be fair to somebody.</summary>
[GeneratedPacket]
public partial class AskAdvicePacket : IPacket {
  [PacketField] public ulong GameId;
}

[GeneratedPacket]
public partial class AdvicePacket : IPacket {
  [PacketField] public ulong GameId;
  /// <summary>The player who gives it.</summary>
  [PacketField] public uint Adviser;
  [PacketField] public Advice Advice;
  /// <summary>Who should do something, and where. They are the same when nobody has to go anywhere.</summary>
  [PacketField] public Vector2I From;
  [PacketField] public Vector2I To;
  /// <summary>What to train or build, the action on a tile, the gift of a city, or what to say to somebody.</summary>
  [PacketField] public uint Subject;
  /// <summary>Who the advice is about, when it's about a player.</summary>
  [PacketField] public uint Target;
  [PacketField] public string Tech = "";
}

internal static class AdvicePacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<AskAdvicePacket>(100);
    PacketRegistrar.RegisterPacket<AdvicePacket>(101);
  }
}
