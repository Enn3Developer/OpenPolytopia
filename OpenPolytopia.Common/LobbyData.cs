namespace OpenPolytopia.Common;

using System.Text.Json.Serialization;
using Network;

public class LobbyPlayerData : INetworkSerializable {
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

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    Ready.Serialize(bytes);
    TeamId.Serialize(bytes);
    IsBot.Serialize(bytes);
    BotDifficulty.Serialize(bytes);
    Online.Serialize(bytes);
    Paint.Serialize(bytes);
    Kit.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    PlayerId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Tribe.Deserialize(bytes, ref index);
    Ready.Deserialize(bytes, ref index);
    TeamId.Deserialize(bytes, ref index);
    IsBot.Deserialize(bytes, ref index);
    BotDifficulty.Deserialize(bytes, ref index);
    Online.Deserialize(bytes, ref index);
    Paint.Deserialize(bytes, ref index);
    Kit.Deserialize(bytes, ref index);
  }
}

public class LobbyData : INetworkSerializable {
  public ulong Id;
  /// <summary>What everybody calls the table, and the match after it.</summary>
  public string Name = "";
  public uint MaxPlayers;
  public uint WorldSize;
  public bool Started;
  /// <summary>Turn timer: 0 for Live, 1 for 24-hour turns, 2 for no clock at all.</summary>
  public uint TimerMode = 1;
  public bool Starting;
  /// <summary>Game mode: 0 for Might, 1 for Perfection, 2 for Glory.</summary>
  public uint GameMode;
  /// <summary>One of the six kinds of map, see <c>MapType</c>.</summary>
  public uint MapType;
  /// <summary>Map generation seed: 0 for random.</summary>
  public int MapSeed;
  /// <summary>Tribe draft mode: 0 for FreePick, 1 for UniqueOnly, 2 for MirrorMatch.</summary>
  public byte TribeDraftMode;
  public bool FogEnabled = true;
  public bool AllowSpectators = true;
  public bool SpectatorDelay;
  /// <summary>How many teams there are, 0 when everybody plays alone.</summary>
  public byte Teams;
  public HouseRules House;
  public List<LobbyPlayerData> Players = [];
  /// <summary>
  /// Since when nobody from this table is there, null while somebody is. The server writes it down for itself, and tells nobody.
  /// </summary>
  public DateTimeOffset? EmptySince;

  public uint PlayersCount => (uint)Players.Count;
  public uint ReadyCount => (uint)Players.Count(player => player.Ready);
  public LobbyPlayerData? this[uint playerId] => Players.FirstOrDefault(player => player.PlayerId == playerId);

  /// <summary>Who decides about the match: the first who sat down, or the next one while they are away. Never a bot.</summary>
  [JsonIgnore]
  public LobbyPlayerData? Host => Players.FirstOrDefault(player => !player.IsBot && player.Online) ?? Players.FirstOrDefault(player => !player.IsBot);
  /// <summary>Whether they are all on the same side: there would be nobody to play against.</summary>
  [JsonIgnore] public bool IsOneTeam => Players.Count > 0 && Players[0].TeamId > 0 && Players.All(player => player.TeamId == Players[0].TeamId);

  public void Serialize(List<byte> bytes) {
    Id.Serialize(bytes);
    MaxPlayers.Serialize(bytes);
    WorldSize.Serialize(bytes);
    Started.Serialize(bytes);
    TimerMode.Serialize(bytes);
    Starting.Serialize(bytes);
    Players.Serialize(bytes);
    GameMode.Serialize(bytes);
    MapType.Serialize(bytes);
    MapSeed.Serialize(bytes);
    TribeDraftMode.Serialize(bytes);
    FogEnabled.Serialize(bytes);
    AllowSpectators.Serialize(bytes);
    SpectatorDelay.Serialize(bytes);
    Teams.Serialize(bytes);
    Name.Serialize(bytes);
    ((uint)House).Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Id.Deserialize(bytes, ref index);
    MaxPlayers.Deserialize(bytes, ref index);
    WorldSize.Deserialize(bytes, ref index);
    Started.Deserialize(bytes, ref index);
    TimerMode.Deserialize(bytes, ref index);
    Starting.Deserialize(bytes, ref index);
    Players.Deserialize(bytes, ref index);
    GameMode.Deserialize(bytes, ref index);
    MapType.Deserialize(bytes, ref index);
    MapSeed.Deserialize(bytes, ref index);
    TribeDraftMode.Deserialize(bytes, ref index);
    FogEnabled.Deserialize(bytes, ref index);
    AllowSpectators.Deserialize(bytes, ref index);
    SpectatorDelay.Deserialize(bytes, ref index);
    Teams.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    House = (HouseRules)UIntSerialization.Read(bytes, ref index);
  }
}
