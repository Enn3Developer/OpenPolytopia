namespace OpenPolytopia.Common;

using Network;

public class LobbyPlayerData : INetworkSerializable {
  public uint PlayerId;
  public string Name = "";
  public uint Tribe;
  public bool Ready;

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    Ready.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    PlayerId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Tribe.Deserialize(bytes, ref index);
    Ready.Deserialize(bytes, ref index);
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
  }
}
