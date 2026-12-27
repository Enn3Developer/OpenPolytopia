namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;
using Godot;

[Packet(40)]
public partial class TurnStartedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint Turn;
  public uint PlayerId;
  public GameUpdate Update = new();
}

[Packet(22)]
public partial class TroopMovedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I From;
  public Vector2I To;
  public GameUpdate Update = new();
}

[Packet(25)]
public partial class CombatPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I From;
  public Vector2I Target;
  public uint AttackerHp;
  public uint DefenderHp;
  public bool AttackerKilled;
  public bool DefenderKilled;
  public Vector2I AttackerPosition;
  /// <summary>What it said on the die, 0 where nobody rolls one.</summary>
  public byte Roll;
  public GameUpdate Update = new();
}

[Packet(28)]
public partial class TroopTrainedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I Position;
  public uint TroopType;
  public GameUpdate Update = new();
}

[Packet(31)]
public partial class TechResearchedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public string TechId = "";
  public GameUpdate Update = new();
}

[Packet(34)]
public partial class BuildingBuiltPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I Position;
  public uint Building;
  public GameUpdate Update = new();
}

[Packet(37)]
public partial class CityCapturedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I Position;
  public uint PreviousOwner;
  public uint EliminatedPlayer;
  public GameUpdate Update = new();
}

[Packet(58)]
public partial class CityRewardChosenPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I Position;
  public uint Level;
  public uint Choice;
  public GameUpdate Update = new();
}

[Packet(61)]
public partial class TileActionAppliedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I Position;
  public uint Action;
  /// <summary>What came out of it: a <see cref="RuinReward"/> when a ruin was examined.</summary>
  public uint Detail;
  public GameUpdate Update = new();
}

[Packet(65)]
public partial class DiplomacyActionSuccessPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public uint TargetPlayerId;
  public byte Action;
  public byte NewState;
  public GameUpdate Update = new();
}

/// <summary>
/// Something looks different on tiles that a player knows, because of something that they can't see: there is a village below the
/// clouds that belongs to somebody now, and the land around it does too. What it was is nobody's business.
/// </summary>
[Packet(116)]
public partial class LandChangedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public GameUpdate Update = new();
}

[Packet(41)]
public partial class PlayerEliminatedPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint PlayerId;
  public GameUpdate Update = new();
}

[Packet(42)]
public partial class GameOverPacket : IMatchNews {
  public ulong GameId { get; set; }
  public uint Winner;
  public List<GamePlayerData> Players = [];
}
