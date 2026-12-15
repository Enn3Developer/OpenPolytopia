namespace OpenPolytopia.Common.Network.Packets;

/// <summary>Snapshot of a single player's public game state.</summary>
public class GamePlayerData : INetworkSerializable {
  public uint PlayerId;
  public uint AccountId;
  public string Name = "";
  public uint Tribe;
  public int Stars;
  public int Score;
  public bool Alive;
  public List<string> ResearchedTechs = [];

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    AccountId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    Stars.Serialize(bytes);
    Score.Serialize(bytes);
    Alive.Serialize(bytes);
    ResearchedTechs.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    PlayerId.Deserialize(bytes, ref index);
    AccountId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Tribe.Deserialize(bytes, ref index);
    Stars.Deserialize(bytes, ref index);
    Score.Deserialize(bytes, ref index);
    Alive.Deserialize(bytes, ref index);
    ResearchedTechs.Deserialize(bytes, ref index);
  }
}

/// <summary>A single grid tile that changed since the previous <see cref="GameUpdate"/>.</summary>
public class TileUpdate : INetworkSerializable {
  public uint Index;
  public ulong Tile;
  public uint Troop;

  public void Serialize(List<byte> bytes) {
    Index.Serialize(bytes);
    Tile.Serialize(bytes);
    Troop.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Index.Deserialize(bytes, ref index);
    Tile.Deserialize(bytes, ref index);
    Troop.Deserialize(bytes, ref index);
  }
}

/// <summary>Incremental game state update carried by gameplay broadcast packets.</summary>
public class GameUpdate : INetworkSerializable {
  public List<TileUpdate> Tiles = [];
  public List<GamePlayerData> Players = [];

  public void Serialize(List<byte> bytes) {
    Tiles.Serialize(bytes);
    Players.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Tiles.Deserialize(bytes, ref index);
    Players.Deserialize(bytes, ref index);
  }
}
