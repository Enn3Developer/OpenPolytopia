namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

/// <summary>The host changes the rules of the match: all of them at once, the way they have to be from now on.</summary>
[Packet(84)]
public partial class ChangeLobbyPacket : ITableWish {
  public ulong LobbyId { get; set; }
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

  /// <summary>
  /// All of it together. Whether spectators see everything late isn't in here, because nobody can change that: the table keeps what it has.
  /// </summary>
  [NotOnTheWire]
  public TableRules Rules {
    get => new() {
      MaxPlayers = MaxPlayers, WorldSize = WorldSize, Timer = (TurnTimerMode)TimerMode, Mode = (GameMode)GameMode, Map = (MapType)MapType,
      MapSeed = MapSeed, Draft = (TribeDraft)TribeDraftMode, HasFog = FogEnabled, AllowsSpectators = AllowSpectators,
      Teams = Teams, House = (HouseRules)House
    };
    set {
      (MaxPlayers, WorldSize, TimerMode, GameMode) = (value.MaxPlayers, value.WorldSize, (uint)value.Timer, (uint)value.Mode);
      (MapType, MapSeed, TribeDraftMode, Teams) = ((uint)value.Map, value.MapSeed, (byte)value.Draft, value.Teams);
      (FogEnabled, AllowSpectators, House) = (value.HasFog, value.AllowsSpectators, (uint)value.House);
    }
  }
}

/// <summary>The host changes a seat: the team of whoever is there, and everything else if it is a bot.</summary>
[Packet(85)]
public partial class ChangeSeatPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public uint PlayerId;
  public byte TeamId;
  /// <summary>Only for bots.</summary>
  public uint Tribe;
  /// <summary>Only for bots.</summary>
  public byte BotDifficulty;
}

/// <summary>The host sends away a person or a bot.</summary>
[Packet(86)]
public partial class EmptySeatPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public uint PlayerId;
}

/// <summary>The host starts the match with whoever is there: the free seats go away.</summary>
[Packet(87)]
public partial class StartLobbyPacket : ITableWish {
  public ulong LobbyId { get; set; }
}

/// <summary>The host doesn't like the name of the table: the server draws another one.</summary>
[Packet(89)]
public partial class RollNamePacket : ITableWish {
  public ulong LobbyId { get; set; }
}

/// <summary>Answer to anything that only the host can ask for.</summary>
[Packet(88)]
public partial class HostActionResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
}

[Packet(73)]
public partial class AddBotPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public byte Difficulty;
  public uint Tribe = uint.MaxValue;
  public byte TeamId;
}

[Packet(74)]
public partial class RemoveBotPacket : ITableWish {
  public ulong LobbyId { get; set; }
  public uint BotSlotId;
}

[Packet(75)]
public partial class BotActionResponsePacket : ITableAnswer {
  public LobbyActionResult Result { get; set; }
  public ulong LobbyId { get; set; }
  public uint BotSlotId;
}
