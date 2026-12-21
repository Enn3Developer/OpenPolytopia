namespace OpenPolytopia.Common;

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

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    Ready.Serialize(bytes);
    TeamId.Serialize(bytes);
    IsBot.Serialize(bytes);
    BotDifficulty.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    PlayerId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Tribe.Deserialize(bytes, ref index);
    Ready.Deserialize(bytes, ref index);
    TeamId.Deserialize(bytes, ref index);
    IsBot.Deserialize(bytes, ref index);
    BotDifficulty.Deserialize(bytes, ref index);
  }
}

public class LobbyData : INetworkSerializable {
  public ulong Id;
  public uint MaxPlayers;
  public uint WorldSize;
  public bool Started;
  /// <summary>Turn timer: 0 for Live, 1 for 24-hour turns.</summary>
  public uint TimerMode = 1;
  public bool Starting;
  /// <summary>Game mode: 0 for Might, 1 for Perfection, 2 for Glory.</summary>
  public uint GameMode;
  /// <summary>Map type: 0 for Continents, 1 for Dryland, 2 for Lakes, 3 for Archipelago.</summary>
  public uint MapType;
  /// <summary>Map generation seed: 0 for random.</summary>
  public int MapSeed;
  /// <summary>Tribe draft mode: 0 for FreePick, 1 for UniqueOnly, 2 for MirrorMatch.</summary>
  public byte TribeDraftMode;
  public bool FogEnabled = true;
  public bool AllowSpectators = true;
  public bool SpectatorDelay;
  public List<LobbyPlayerData> Players = [];

  public uint PlayersCount => (uint)Players.Count;
  public uint ReadyCount => (uint)Players.Count(player => player.Ready);
  public LobbyPlayerData? this[uint playerId] => Players.FirstOrDefault(player => player.PlayerId == playerId);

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
  }
}
