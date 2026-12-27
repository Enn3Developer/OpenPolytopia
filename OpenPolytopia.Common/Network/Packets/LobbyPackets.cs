namespace OpenPolytopia.Common.Network.Packets;

[Packet(5)]
public partial class GetLobbiesPacket : IPacket;

[Packet(6)]
public partial class GetLobbiesResponsePacket : IPacket {
  public List<LobbyData> Lobbies { get; set; } = [];
}

[Packet(7)]
public partial class CreateLobbyPacket : IPacket {
  /// <summary>Turn timer: 0 for Live, 1 for 24-hour turns.</summary>
  public uint TimerMode = 1;
  public uint MaxPlayers;
  public uint WorldSize;
  public uint Tribe;
  /// <summary>Game mode: 0 for Might, 1 for Perfection, 2 for Glory.</summary>
  public uint GameMode;
  /// <summary>Map type: 0 for Continents, 1 for Dryland, 2 for Lakes, 3 for Archipelago, 4 for Pangea, 5 for Water World.</summary>
  public uint MapType;
  public int MapSeed;
  public byte TribeDraftMode;
  public bool FogEnabled = true;
  public bool AllowSpectators = true;
  public bool SpectatorDelay;
  public byte TeamId;
  /// <summary>How many teams there are, 0 when everybody plays alone.</summary>
  public byte Teams;
  /// <summary>The <see cref="HouseRules"/> of the table.</summary>
  public uint House;
}

[Packet(8)]
public partial class CreateLobbyResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

[Packet(9)]
public partial class JoinLobbyPacket : IPacket {
  public ulong LobbyId;
  public uint Tribe;
  public byte TeamId;
}

[Packet(10)]
public partial class JoinLobbyResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

[Packet(11)]
public partial class LeaveLobbyPacket : IPacket {
  public ulong LobbyId;
}

[Packet(12)]
public partial class LeaveLobbyResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

[Packet(13)]
public partial class SetReadyPacket : IPacket {
  public ulong LobbyId;
  public bool Ready;
}

[Packet(14)]
public partial class SetReadyResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

/// <summary>Asks for another tribe without leaving the lobby.</summary>
[Packet(82)]
public partial class SetTribePacket : IPacket {
  public ulong LobbyId;
  public uint Tribe;
}

[Packet(83)]
public partial class SetTribeResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

[Packet(67)]
public partial class SetTeamPacket : IPacket {
  public ulong LobbyId;
  public byte TeamId;
}

[Packet(68)]
public partial class SetTeamResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

/// <summary>Asks for another pot of paint, for this table only: for one's own pieces, or for the ones of a bot.</summary>
[Packet(118)]
public partial class SetPaintPacket : IPacket {
  public ulong LobbyId;
  public uint PlayerId;
  public byte Paint;
}

[Packet(15)]
public partial class LobbyUpdatedPacket : IPacket {
  public LobbyData Lobby { get; set; } = new();
}

[Packet(16)]
public partial class LobbyDeletedPacket : IPacket {
  public ulong LobbyId;
}

[Packet(17)]
public partial class GameStartedPacket : IPacket {
  public ulong LobbyId;
  public List<LobbyPlayerData> Players = [];
}
