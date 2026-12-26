namespace OpenPolytopia.Common.Network.Packets;

/// <summary>The host changes the rules of the match: all of them at once, the way they have to be from now on.</summary>
[GeneratedPacket]
public partial class ChangeLobbyPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint MaxPlayers;
  [PacketField] public uint WorldSize;
  [PacketField] public uint TimerMode;
  [PacketField] public uint GameMode;
  [PacketField] public uint MapType;
  [PacketField] public int MapSeed;
  [PacketField] public byte TribeDraftMode;
  [PacketField] public bool FogEnabled = true;
  [PacketField] public bool AllowSpectators = true;
  [PacketField] public byte Teams;
  /// <summary>The <see cref="HouseRules"/> of the table.</summary>
  [PacketField] public uint House;
}

/// <summary>The host changes a seat: the team of whoever is there, and everything else if it is a bot.</summary>
[GeneratedPacket]
public partial class ChangeSeatPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint PlayerId;
  [PacketField] public byte TeamId;
  /// <summary>Only for bots.</summary>
  [PacketField] public uint Tribe;
  /// <summary>Only for bots.</summary>
  [PacketField] public byte BotDifficulty;
}

/// <summary>The host sends away a person or a bot.</summary>
[GeneratedPacket]
public partial class EmptySeatPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint PlayerId;
}

/// <summary>The host starts the match with whoever is there: the free seats go away.</summary>
[GeneratedPacket]
public partial class StartLobbyPacket : IPacket {
  [PacketField] public ulong LobbyId;
}

/// <summary>The host doesn't like the name of the table: the server draws another one.</summary>
[GeneratedPacket]
public partial class RollNamePacket : IPacket {
  [PacketField] public ulong LobbyId;
}

/// <summary>Answer to anything that only the host can ask for.</summary>
[GeneratedPacket]
public partial class HostActionResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
}

internal static class HostPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<ChangeLobbyPacket>(84);
    PacketRegistrar.RegisterPacket<ChangeSeatPacket>(85);
    PacketRegistrar.RegisterPacket<EmptySeatPacket>(86);
    PacketRegistrar.RegisterPacket<StartLobbyPacket>(87);
    PacketRegistrar.RegisterPacket<HostActionResponsePacket>(88);
    PacketRegistrar.RegisterPacket<RollNamePacket>(89);
  }
}
