namespace OpenPolytopia.Common.Network.Packets;

/// <summary>The host changes the rules of the match: all of them at once, the way they have to be from now on.</summary>
[Packet(84)]
public partial class ChangeLobbyPacket : IPacket {
  public ulong LobbyId;
  public uint MaxPlayers;
  public uint WorldSize;
  public uint TimerMode;
  public uint GameMode;
  public uint MapType;
  public int MapSeed;
  public byte TribeDraftMode;
  public bool FogEnabled = true;
  public bool AllowSpectators = true;
  public byte Teams;
  /// <summary>The <see cref="HouseRules"/> of the table.</summary>
  public uint House;
}

/// <summary>The host changes a seat: the team of whoever is there, and everything else if it is a bot.</summary>
[Packet(85)]
public partial class ChangeSeatPacket : IPacket {
  public ulong LobbyId;
  public uint PlayerId;
  public byte TeamId;
  /// <summary>Only for bots.</summary>
  public uint Tribe;
  /// <summary>Only for bots.</summary>
  public byte BotDifficulty;
}

/// <summary>The host sends away a person or a bot.</summary>
[Packet(86)]
public partial class EmptySeatPacket : IPacket {
  public ulong LobbyId;
  public uint PlayerId;
}

/// <summary>The host starts the match with whoever is there: the free seats go away.</summary>
[Packet(87)]
public partial class StartLobbyPacket : IPacket {
  public ulong LobbyId;
}

/// <summary>The host doesn't like the name of the table: the server draws another one.</summary>
[Packet(89)]
public partial class RollNamePacket : IPacket {
  public ulong LobbyId;
}

/// <summary>Answer to anything that only the host can ask for.</summary>
[Packet(88)]
public partial class HostActionResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
}

[Packet(73)]
public partial class AddBotPacket : IPacket {
  public ulong LobbyId;
  public byte Difficulty;
  public uint Tribe = uint.MaxValue;
  public byte TeamId;
}

[Packet(74)]
public partial class RemoveBotPacket : IPacket {
  public ulong LobbyId;
  public uint BotSlotId;
}

[Packet(75)]
public partial class BotActionResponsePacket : IPacket {
  public LobbyActionResult Result;
  public ulong LobbyId;
  public uint BotSlotId;
}
