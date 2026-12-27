namespace OpenPolytopia.Common.Network.Packets;

using System;
using System.Collections.Generic;
using Godot;
using Gameplay;

[GeneratedPacket]
public partial class GetGameStatePacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Full game state; Tiles[i] and Troops[i] are packed Tile.Raw and TroopData.Raw (0 = none).</summary>
public partial class GameStatePacket : IPacket {
  public GameActionResult Result;
  public ulong GameId;
  public uint WorldSize;
  public uint Turn;
  public uint CurrentPlayer;
  public uint MaxTurns;
  public bool Over;
  public uint Winner;
  public List<GamePlayerData> Players = [];
  public ulong[] Tiles = [];
  public uint[] Troops = [];
  public byte[] FogMask = [];
  public bool FogEnabled = true;
  public bool IsSpectator;
  public bool SpectatorDelayed;
  public byte[] TileOverlays = [];
  public byte[] TroopStatuses = [];
  /// <summary>A packed <see cref="TroopNote"/> for every tile.</summary>
  public uint[] TroopNotes = [];
  /// <summary>The turn each building went up.</summary>
  public uint[] BuiltTurns = [];
  /// <summary>Ruins in the fog that the receiver can feel.</summary>
  public uint[] SensedRuins = [];
  /// <summary>The same as in a <see cref="GameUpdate"/>.</summary>
  public uint[] Smoke = [], HeldTiles = [], UnseenUnits = [];
  public HouseRules House;
  /// <summary>The cities that somebody has given a name.</summary>
  public List<CityName> CityNames = [];

  public bool IsTileExplored(uint index) =>
    FogMask.Length == 0 || ((int)(index >> 3) < FogMask.Length && (FogMask[index >> 3] & (1 << (int)(index & 7))) != 0);

  public void Serialize(List<byte> bytes) {
    ((byte)Result).Serialize(bytes);
    GameId.Serialize(bytes);
    WorldSize.Serialize(bytes);
    Turn.Serialize(bytes);
    CurrentPlayer.Serialize(bytes);
    MaxTurns.Serialize(bytes);
    Over.Serialize(bytes);
    Winner.Serialize(bytes);
    Players.Serialize(bytes);
    Tiles.Serialize(bytes);
    Troops.Serialize(bytes);
    FogMask.Serialize(bytes);
    FogEnabled.Serialize(bytes);
    IsSpectator.Serialize(bytes);
    SpectatorDelayed.Serialize(bytes);
    TileOverlays.Serialize(bytes);
    TroopStatuses.Serialize(bytes);
    TroopNotes.Serialize(bytes);
    BuiltTurns.Serialize(bytes);
    SensedRuins.Serialize(bytes);
    Smoke.Serialize(bytes);
    HeldTiles.Serialize(bytes);
    UnseenUnits.Serialize(bytes);
    ((uint)House).Serialize(bytes);
    CityNames.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Result = (GameActionResult)ByteSerialization.Read(bytes, ref index);
    GameId.Deserialize(bytes, ref index);
    WorldSize.Deserialize(bytes, ref index);
    Turn.Deserialize(bytes, ref index);
    CurrentPlayer.Deserialize(bytes, ref index);
    MaxTurns.Deserialize(bytes, ref index);
    Over.Deserialize(bytes, ref index);
    Winner.Deserialize(bytes, ref index);
    Players.Clear();
    Players.Deserialize(bytes, ref index);
    Tiles = ULongArraySerialization.Read(bytes, ref index);
    Troops = UIntArraySerialization.Read(bytes, ref index);
    FogMask = ByteArraySerialization.Read(bytes, ref index);
    FogEnabled.Deserialize(bytes, ref index);
    IsSpectator.Deserialize(bytes, ref index);
    SpectatorDelayed.Deserialize(bytes, ref index);
    TileOverlays = ByteArraySerialization.Read(bytes, ref index);
    TroopStatuses = ByteArraySerialization.Read(bytes, ref index);
    TroopNotes = UIntArraySerialization.Read(bytes, ref index);
    BuiltTurns = UIntArraySerialization.Read(bytes, ref index);
    SensedRuins = UIntArraySerialization.Read(bytes, ref index);
    Smoke = UIntArraySerialization.Read(bytes, ref index);
    HeldTiles = UIntArraySerialization.Read(bytes, ref index);
    UnseenUnits = UIntArraySerialization.Read(bytes, ref index);
    House = (HouseRules)UIntSerialization.Read(bytes, ref index);
    CityNames.Deserialize(bytes, ref index);
  }
}

[GeneratedPacket]
public partial class MoveTroopPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I From;
  [PacketField] public Vector2I To;
}

[GeneratedPacket]
public partial class MoveTroopResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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
public partial class AttackResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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
  /// <summary>What it said on the die, 0 where nobody rolls one.</summary>
  [PacketField] public byte Roll;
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
public partial class TrainTroopResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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
public partial class ResearchTechResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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
public partial class BuildResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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
public partial class CaptureResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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
public partial class EndTurnResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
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

[GeneratedPacket]
public partial class ChooseCityRewardPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint Choice;
}

[GeneratedPacket]
public partial class ChooseCityRewardResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
}

[GeneratedPacket]
public partial class CityRewardChosenPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint Level;
  [PacketField] public uint Choice;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class TileActionPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint Action;
}

[GeneratedPacket]
public partial class TileActionResponsePacket : IAnswer {
  [PacketField] public GameActionResult Result { get; set; }
}

[GeneratedPacket]
public partial class TileActionAppliedPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I Position;
  [PacketField] public uint Action;
  /// <summary>What came out of it: a <see cref="RuinReward"/> when a ruin was examined.</summary>
  [PacketField] public uint Detail;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class ChatMessagePacket : IPacket {
  /// <summary>Match that it is for, or 0.</summary>
  [PacketField] public ulong GameId;
  /// <summary>Lobby that it is for, or 0. With neither of the two it is for everybody.</summary>
  [PacketField] public ulong LobbyId;
  [PacketField] public uint SenderId;
  [PacketField] public string SenderName = "";
  [PacketField] public string Text = "";
}

[GeneratedPacket]
public partial class MapPingPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint SenderId;
  [PacketField] public Vector2I Tile;
  [PacketField] public uint PingKind;
}

internal static class WaveTwoFivePacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<ChooseCityRewardPacket>(56);
    PacketRegistrar.RegisterPacket<ChooseCityRewardResponsePacket>(57);
    PacketRegistrar.RegisterPacket<CityRewardChosenPacket>(58);
    PacketRegistrar.RegisterPacket<TileActionPacket>(59);
    PacketRegistrar.RegisterPacket<TileActionResponsePacket>(60);
    PacketRegistrar.RegisterPacket<TileActionAppliedPacket>(61);
    PacketRegistrar.RegisterPacket<ChatMessagePacket>(62);
    PacketRegistrar.RegisterPacket<MapPingPacket>(63);
  }
}

/// <summary>A city that has a name of its own, and not the one that it was given when the map was made.</summary>
public class CityName : INetworkSerializable {
  /// <summary>Its tile.</summary>
  public uint Index;
  public string Name = "";

  public void Serialize(List<byte> bytes) {
    Index.Serialize(bytes);
    Name.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Index.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
  }
}

/// <summary>The owner of a city wants to call it something else. Without a name it gets its old one back.</summary>
[GeneratedPacket]
public partial class RenameCityPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public Vector2I Position;
  [PacketField] public string Name = "";
}

/// <summary>A city has another name; without one it's the old one again. The answer to whoever has asked for it is the same.</summary>
[GeneratedPacket]
public partial class CityRenamedPacket : IPacket {
  [PacketField] public GameActionResult Result;
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public Vector2I Position;
  [PacketField] public string Name = "";
}
