namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;
using Godot;

[Packet(20)]
public partial class MoveTroopPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I From;
  public Vector2I To;
}

[Packet(21)]
public partial class MoveTroopResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(23)]
public partial class AttackPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I From;
  public Vector2I Target;
}

[Packet(24)]
public partial class AttackResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(26)]
public partial class TrainTroopPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I City;
  public uint TroopType;
}

[Packet(27)]
public partial class TrainTroopResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(29)]
public partial class ResearchTechPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public string TechId = "";
}

[Packet(30)]
public partial class ResearchTechResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(32)]
public partial class BuildPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I Position;
  public uint Building;
}

[Packet(33)]
public partial class BuildResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(35)]
public partial class CapturePacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I Position;
}

[Packet(36)]
public partial class CaptureResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(38)]
public partial class EndTurnPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
}

[Packet(39)]
public partial class EndTurnResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(56)]
public partial class ChooseCityRewardPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I Position;
  public uint Choice;
}

[Packet(57)]
public partial class ChooseCityRewardResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(59)]
public partial class TileActionPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public Vector2I Position;
  public uint Action;
}

[Packet(60)]
public partial class TileActionResponsePacket : IAnswer {
  public GameActionResult Result { get; set; }
}

[Packet(64)]
public partial class DiplomacyActionPacket : IOrder {
  public uint ExpectedTurn { get; set; }
  public ulong GameId { get; set; }
  public uint TargetPlayerId;
  public byte Action;
}

[Packet(66)]
public partial class DiplomacyActionFailurePacket : IAnswer, IMatchNews {
  public ulong GameId { get; set; }
  public GameActionResult Result { get; set; }
}
