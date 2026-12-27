namespace OpenPolytopia.Common;

using System.Text.Json.Serialization;
using Gameplay;
using Network;

/// <summary>Somebody at a table where the match hasn't begun yet.</summary>
[Wire]
public partial class LobbyPlayerData {
  public uint PlayerId;
  public string Name = "";
  public uint Tribe;
  public bool Ready;
  /// <summary>Team assignment: 0 for free-for-all, 1..4 for team.</summary>
  public byte TeamId;
  public bool IsBot;
  /// <summary>Bot difficulty: 0 for human, 1..4 for Easy..Crazy.</summary>
  public byte BotDifficulty;
  /// <summary>Whether they are connected right now: the server finds out whenever it is needed, and never saves it.</summary>
  [JsonIgnore] public bool Online;
  /// <summary>The paint that they play with at this table, which isn't always the one they like best.</summary>
  public byte Paint;
  public Kit Kit;
}

/// <summary>A table where people agree on a match.</summary>
[Wire]
public partial class LobbyData {
  public ulong Id;
  public uint MaxPlayers;
  public uint WorldSize;
  public bool Started;
  /// <summary>One of <see cref="TurnTimerMode"/>.</summary>
  public uint TimerMode = 1;
  public bool Starting;
  public List<LobbyPlayerData> Players = [];
  /// <summary>One of <see cref="Gameplay.GameMode"/>.</summary>
  public uint GameMode;
  /// <summary>One of <see cref="Gameplay.MapType"/>.</summary>
  public uint MapType;
  /// <summary>Map generation seed: 0 for random.</summary>
  public int MapSeed;
  /// <summary>One of <see cref="TribeDraft"/>.</summary>
  public byte TribeDraftMode;
  public bool FogEnabled = true;
  public bool AllowSpectators = true;
  public bool SpectatorDelay;
  /// <summary>How many teams there are, 0 when everybody plays alone.</summary>
  public byte Teams;
  /// <summary>What everybody calls the table, and the match after it.</summary>
  public string Name = "";
  public HouseRules House;
  /// <summary>Since when nobody from this table is there, null while somebody is. The server writes it down for itself.</summary>
  [NotOnTheWire] public DateTimeOffset? EmptySince;

  /// <summary>All of it together.</summary>
  [JsonIgnore, NotOnTheWire]
  public TableRules Rules {
    get => new() {
      MaxPlayers = MaxPlayers, WorldSize = WorldSize, Timer = (TurnTimerMode)TimerMode, Mode = (GameMode)GameMode, Map = (MapType)MapType,
      MapSeed = MapSeed, Draft = (TribeDraft)TribeDraftMode, HasFog = FogEnabled, AllowsSpectators = AllowSpectators,
      DelaysSpectators = SpectatorDelay, Teams = Teams, House = House
    };
    set {
      (MaxPlayers, WorldSize, TimerMode, GameMode) = (value.MaxPlayers, value.WorldSize, (uint)value.Timer, (uint)value.Mode);
      (MapType, MapSeed, TribeDraftMode, Teams) = ((uint)value.Map, value.MapSeed, (byte)value.Draft, value.Teams);
      (FogEnabled, AllowSpectators, SpectatorDelay, House) = (value.HasFog, value.AllowsSpectators, value.DelaysSpectators, value.House);
    }
  }

  public uint PlayersCount => (uint)Players.Count;
  public uint ReadyCount => (uint)Players.Count(player => player.Ready);
  public LobbyPlayerData? this[uint playerId] => Players.FirstOrDefault(player => player.PlayerId == playerId);

  /// <summary>Who decides about the match: the first who sat down, or the next one while they are away. Never a bot.</summary>
  [JsonIgnore]
  public LobbyPlayerData? Host => Players.FirstOrDefault(player => !player.IsBot && player.Online) ?? Players.FirstOrDefault(player => !player.IsBot);
  /// <summary>Whether they are all on the same side: there would be nobody to play against.</summary>
  [JsonIgnore] public bool IsOneTeam => Players.Count > 0 && Players[0].TeamId > 0 && Players.All(player => player.TeamId == Players[0].TeamId);
}
