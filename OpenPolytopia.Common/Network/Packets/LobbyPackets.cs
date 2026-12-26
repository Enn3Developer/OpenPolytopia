namespace OpenPolytopia.Common.Network.Packets;

[GeneratedPacket]
public partial class GetLobbiesPacket : IPacket { }

[GeneratedPacket]
public partial class GetLobbiesResponsePacket : IPacket {
  [PacketField] public List<LobbyData> Lobbies { get; set; } = [];
}

[GeneratedPacket]
public partial class CreateLobbyPacket : IPacket {
  /// <summary>Turn timer: 0 for Live, 1 for 24-hour turns.</summary>
  [PacketField] public uint TimerMode = 1;
  [PacketField] public uint MaxPlayers;
  [PacketField] public uint WorldSize;
  [PacketField] public uint Tribe;
  /// <summary>Game mode: 0 for Might, 1 for Perfection, 2 for Glory.</summary>
  [PacketField] public uint GameMode;
  /// <summary>Map type: 0 for Continents, 1 for Dryland, 2 for Lakes, 3 for Archipelago, 4 for Pangea, 5 for Water World.</summary>
  [PacketField] public uint MapType;
  [PacketField] public int MapSeed;
  [PacketField] public byte TribeDraftMode;
  [PacketField] public bool FogEnabled = true;
  [PacketField] public bool AllowSpectators = true;
  [PacketField] public bool SpectatorDelay;
  [PacketField] public byte TeamId;
  /// <summary>How many teams there are, 0 when everybody plays alone.</summary>
  [PacketField] public byte Teams;
  /// <summary>The <see cref="HouseRules"/> of the table.</summary>
  [PacketField] public uint House;
}

[GeneratedPacket]
public partial class CreateLobbyResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

[GeneratedPacket]
public partial class JoinLobbyPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint Tribe;
  [PacketField] public byte TeamId;
}

[GeneratedPacket]
public partial class JoinLobbyResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

[GeneratedPacket]
public partial class LeaveLobbyPacket : IPacket {
  [PacketField] public ulong LobbyId;
}

[GeneratedPacket]
public partial class LeaveLobbyResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

[GeneratedPacket]
public partial class SetReadyPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public bool Ready;
}

[GeneratedPacket]
public partial class SetReadyResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

/// <summary>Asks for another tribe without leaving the lobby.</summary>
[GeneratedPacket]
public partial class SetTribePacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint Tribe;
}

[GeneratedPacket]
public partial class SetTribeResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

/// <summary>Asks for another pot of paint, for this table only: for one's own pieces, or for the ones of a bot.</summary>
[GeneratedPacket]
public partial class SetPaintPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint PlayerId;
  [PacketField] public byte Paint;
}

[GeneratedPacket]
public partial class LobbyUpdatedPacket : IPacket {
  [PacketField] public LobbyData Lobby { get; set; } = new();
}

[GeneratedPacket]
public partial class LobbyDeletedPacket : IPacket {
  [PacketField] public ulong LobbyId;
}

[GeneratedPacket]
public partial class GameStartedPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public List<LobbyPlayerData> Players = [];
}

internal static class TribeChangePacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<SetTribePacket>(82);
    PacketRegistrar.RegisterPacket<SetTribeResponsePacket>(83);
  }
}
