namespace OpenPolytopia.Common.Network.Packets;

using Godot;
using Gameplay;

[GeneratedPacket]
public partial class GetGameStatePacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Full game state; Tiles[i] and Troops[i] are packed Tile.Raw and TroopData.Raw (0 = none).</summary>
[GeneratedPacket]
public partial class GameStatePacket : IPacket {
  [PacketField] public GameActionResult Result;
  [PacketField] public ulong GameId;
  [PacketField] public uint WorldSize;
  [PacketField] public uint Turn;
  [PacketField] public uint CurrentPlayer;
  [PacketField] public uint MaxTurns;
  [PacketField] public bool Over;
  [PacketField] public uint Winner;
  [PacketField] public List<GamePlayerData> Players = [];
  [PacketField] public ulong[] Tiles = [];
  [PacketField] public uint[] Troops = [];
}

[GeneratedPacket]
public partial class MoveTroopPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I From;
  [PacketField] public Vector2I To;
}

[GeneratedPacket]
public partial class MoveTroopResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class TroopMovedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I From;
  [PacketField] public Vector2I To;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class AttackPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I From;
  [PacketField] public Vector2I Target;
}

[GeneratedPacket]
public partial class AttackResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class CombatPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I From;
  [PacketField] public Vector2I Target;
  [PacketField] public uint AttackerHp;
  [PacketField] public uint DefenderHp;
  [PacketField] public bool AttackerKilled;
  [PacketField] public bool DefenderKilled;
  [PacketField] public Vector2I AttackerPosition;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class TrainTroopPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I City;
  [PacketField] public uint TroopType;
}

[GeneratedPacket]
public partial class TrainTroopResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class TroopTrainedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint TroopType;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class ResearchTechPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public string TechId = "";
}

[GeneratedPacket]
public partial class ResearchTechResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class TechResearchedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public string TechId = "";
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class BuildPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint Building;
}

[GeneratedPacket]
public partial class BuildResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class BuildingBuiltPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint Building;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class CapturePacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I Position;
}

[GeneratedPacket]
public partial class CaptureResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class CityCapturedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint PreviousOwner;
  [PacketField] public uint EliminatedPlayer;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class EndTurnPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
}

[GeneratedPacket]
public partial class EndTurnResponsePacket : IPacket {
  [PacketField] public GameActionResult Result;
}

[GeneratedPacket]
public partial class TurnStartedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint Turn;
  [PacketField] public uint PlayerId;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class PlayerEliminatedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class GameOverPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint Winner;
  [PacketField] public List<GamePlayerData> Players = [];
}
