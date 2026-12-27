namespace OpenPolytopia.Common.Network.Packets;

[Packet(71)]
public partial class GetActiveGamesPacket : IPacket;

[Packet(72)]
public partial class ActiveGamesPacket : IPacket {
  public List<ActiveGameInfo> Games { get; set; } = [];
}

/// <summary>Summary of an active game available for spectating.</summary>
[Wire]
public partial class ActiveGameInfo {
  public ulong GameId;
  public uint Turn;
  public uint WorldSize;
  public uint GameMode;
  public uint MapType;
  public uint PlayerCount;
  public uint AliveCount;
  public bool FogEnabled = true;
  public bool SpectatorDelayed;
  public string Name = "";
}

[Packet(69)]
public partial class SpectateGamePacket : IPacket {
  public ulong GameId;
}

[Packet(70)]
public partial class StopSpectatePacket : IPacket {
  public ulong GameId;
}
