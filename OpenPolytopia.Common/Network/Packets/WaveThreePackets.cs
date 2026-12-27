namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

/// <summary>Summary of an active game available for spectating.</summary>
public class ActiveGameInfo : INetworkSerializable {
  public ulong GameId;
  public string Name = "";
  public uint Turn;
  public uint WorldSize;
  public uint GameMode;
  public uint MapType;
  public uint PlayerCount;
  public uint AliveCount;
  public bool FogEnabled = true;
  public bool SpectatorDelayed;

  public void Serialize(List<byte> bytes) {
    GameId.Serialize(bytes);
    Turn.Serialize(bytes);
    WorldSize.Serialize(bytes);
    GameMode.Serialize(bytes);
    MapType.Serialize(bytes);
    PlayerCount.Serialize(bytes);
    AliveCount.Serialize(bytes);
    FogEnabled.Serialize(bytes);
    SpectatorDelayed.Serialize(bytes);
    Name.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    GameId.Deserialize(bytes, ref index);
    Turn.Deserialize(bytes, ref index);
    WorldSize.Deserialize(bytes, ref index);
    GameMode.Deserialize(bytes, ref index);
    MapType.Deserialize(bytes, ref index);
    PlayerCount.Deserialize(bytes, ref index);
    AliveCount.Deserialize(bytes, ref index);
    FogEnabled.Deserialize(bytes, ref index);
    SpectatorDelayed.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
  }
}

[GeneratedPacket]
public partial class DiplomacyActionPacket : IPacket {
  [PacketField] public uint ExpectedTurn;
  [PacketField] public ulong GameId;
  [PacketField] public uint TargetPlayerId;
  [PacketField] public byte Action;
}

[GeneratedPacket]
public partial class DiplomacyActionSuccessPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public uint PlayerId;
  [PacketField] public uint TargetPlayerId;
  [PacketField] public byte Action;
  [PacketField] public byte NewState;
  [PacketField] public GameUpdate Update = new();
}

[GeneratedPacket]
public partial class DiplomacyActionFailurePacket : IAnswer {
  [PacketField] public ulong GameId;
  [PacketField] public GameActionResult Result { get; set; }
}

[GeneratedPacket]
public partial class SetTeamPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public byte TeamId;
}

[GeneratedPacket]
public partial class SetTeamResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

[GeneratedPacket]
public partial class SpectateGamePacket : IPacket {
  [PacketField] public ulong GameId;
}

[GeneratedPacket]
public partial class StopSpectatePacket : IPacket {
  [PacketField] public ulong GameId;
}

[GeneratedPacket]
public partial class GetActiveGamesPacket : IPacket { }

[GeneratedPacket]
public partial class ActiveGamesPacket : IPacket {
  [PacketField] public List<ActiveGameInfo> Games { get; set; } = [];
}

internal static class WaveThreePacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<DiplomacyActionPacket>(64);
    PacketRegistrar.RegisterPacket<DiplomacyActionSuccessPacket>(65);
    PacketRegistrar.RegisterPacket<DiplomacyActionFailurePacket>(66);
    PacketRegistrar.RegisterPacket<SetTeamPacket>(67);
    PacketRegistrar.RegisterPacket<SetTeamResponsePacket>(68);
    PacketRegistrar.RegisterPacket<SpectateGamePacket>(69);
    PacketRegistrar.RegisterPacket<StopSpectatePacket>(70);
    PacketRegistrar.RegisterPacket<GetActiveGamesPacket>(71);
    PacketRegistrar.RegisterPacket<ActiveGamesPacket>(72);
  }
}
