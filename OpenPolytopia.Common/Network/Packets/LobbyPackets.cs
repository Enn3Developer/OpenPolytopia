namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

[Packet(5)]
public partial class GetLobbiesPacket : IPacket;

[Packet(6)]
public partial class GetLobbiesResponsePacket : IPacket {
  public List<LobbyData> Lobbies { get; set; } = [];
}

[Packet(7)]
public partial class CreateLobbyPacket : IPacket {
  /// <summary>One of <see cref="TurnTimerMode"/>.</summary>
  public uint TimerMode = 1;
  public uint MaxPlayers;
  public uint WorldSize;
  public uint Tribe;
  /// <summary>One of <see cref="Gameplay.GameMode"/>.</summary>
  public uint GameMode;
  /// <summary>One of <see cref="Gameplay.MapType"/>.</summary>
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

  /// <summary>All of it together.</summary>
  [NotOnTheWire]
  public TableRules Rules {
    get => new() {
      MaxPlayers = MaxPlayers, WorldSize = WorldSize, Timer = (TurnTimerMode)TimerMode, Mode = (GameMode)GameMode, Map = (MapType)MapType,
      MapSeed = MapSeed, Draft = (TribeDraft)TribeDraftMode, HasFog = FogEnabled, AllowsSpectators = AllowSpectators,
      DelaysSpectators = SpectatorDelay, Teams = Teams, House = (HouseRules)House
    };
    set {
      (MaxPlayers, WorldSize, TimerMode, GameMode) = (value.MaxPlayers, value.WorldSize, (uint)value.Timer, (uint)value.Mode);
      (MapType, MapSeed, TribeDraftMode, Teams) = ((uint)value.Map, value.MapSeed, (byte)value.Draft, value.Teams);
      (FogEnabled, AllowSpectators) = (value.HasFog, value.AllowsSpectators);
      (SpectatorDelay, House) = (value.DelaysSpectators, (uint)value.House);
    }
  }
}

[Packet(8)]
public partial class CreateLobbyResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

[Packet(9)]
public partial class JoinLobbyPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public uint Tribe;
  public byte TeamId;
}

[Packet(10)]
public partial class JoinLobbyResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

[Packet(11)]
public partial class LeaveLobbyPacket : ITableWish {
  public ulong LobbyId { get; set; }
}

[Packet(12)]
public partial class LeaveLobbyResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

[Packet(13)]
public partial class SetReadyPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public bool Ready;
}

[Packet(14)]
public partial class SetReadyResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

/// <summary>Asks for another tribe without leaving the lobby.</summary>
[Packet(82)]
public partial class SetTribePacket : ITableWish {
  public ulong LobbyId { get; set; }
  public uint Tribe;
}

[Packet(83)]
public partial class SetTribeResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

[Packet(67)]
public partial class SetTeamPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public byte TeamId;
}

[Packet(68)]
public partial class SetTeamResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

/// <summary>Asks for another pot of paint, for this table only: for one's own pieces, or for the ones of a bot.</summary>
[Packet(118)]
public partial class SetPaintPacket : ITableWish {
  public ulong LobbyId { get; set; }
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
