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
  public byte TeamId;
  public List<uint> Embassies = [];
  public List<uint> PeaceAllies = [];
  public List<uint> PendingPeaceFrom = [];
  public List<uint> AttackLockedTargets = [];
  public bool IsBot;
  public byte BotDifficulty;
  public uint Kills;
  public uint PeacefulTurns;
  public uint Converts;
  /// <summary>Lighthouses found, one bit for each corner of the map.</summary>
  public uint Lighthouses;
  /// <summary>Monuments earned and built, one bit for each <see cref="Wonder"/>.</summary>
  public uint MonumentsReady;
  public uint MonumentsBuilt;
  /// <summary>The paint of the pieces in this match; 0 in the ones that began before 0.5.0, where it depends on the seat.</summary>
  public byte Paint;
  public Kit Kit;

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    AccountId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    Stars.Serialize(bytes);
    Score.Serialize(bytes);
    Alive.Serialize(bytes);
    ResearchedTechs.Serialize(bytes);
    TeamId.Serialize(bytes);
    SerializeUIntList(Embassies, bytes);
    SerializeUIntList(PeaceAllies, bytes);
    SerializeUIntList(PendingPeaceFrom, bytes);
    SerializeUIntList(AttackLockedTargets, bytes);
    IsBot.Serialize(bytes);
    BotDifficulty.Serialize(bytes);
    Kills.Serialize(bytes);
    PeacefulTurns.Serialize(bytes);
    Converts.Serialize(bytes);
    Lighthouses.Serialize(bytes);
    MonumentsReady.Serialize(bytes);
    MonumentsBuilt.Serialize(bytes);
    Paint.Serialize(bytes);
    Kit.Serialize(bytes);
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
    TeamId.Deserialize(bytes, ref index);
    DeserializeUIntList(Embassies, bytes, ref index);
    DeserializeUIntList(PeaceAllies, bytes, ref index);
    DeserializeUIntList(PendingPeaceFrom, bytes, ref index);
    DeserializeUIntList(AttackLockedTargets, bytes, ref index);
    IsBot.Deserialize(bytes, ref index);
    BotDifficulty.Deserialize(bytes, ref index);
    Kills.Deserialize(bytes, ref index);
    PeacefulTurns.Deserialize(bytes, ref index);
    Converts.Deserialize(bytes, ref index);
    Lighthouses.Deserialize(bytes, ref index);
    MonumentsReady.Deserialize(bytes, ref index);
    MonumentsBuilt.Deserialize(bytes, ref index);
    Paint.Deserialize(bytes, ref index);
    Kit.Deserialize(bytes, ref index);
  }

  /// <summary>The same player in the eyes of an opponent: what somebody has researched is their own business.</summary>
  public GamePlayerData WithoutSecrets() {
    var seen = (GamePlayerData)MemberwiseClone();
    seen.ResearchedTechs = [];
    return seen;
  }

  private static void SerializeUIntList(List<uint> list, List<byte> bytes) {
    ((uint)list.Count).Serialize(bytes);
    foreach (var value in list) value.Serialize(bytes);
  }

  private static void DeserializeUIntList(List<uint> list, byte[] bytes, ref uint index) {
    var length = UIntSerialization.Read(bytes, ref index);
    if (length > (bytes.Length - index) / sizeof(uint))
      throw new ArgumentOutOfRangeException(nameof(bytes), length, "the list length exceeds the remaining bytes");
    list.Clear();
    for (var i = 0; i < length; i++) list.Add(UIntSerialization.Read(bytes, ref index));
  }
}

/// <summary>A single grid tile that changed since the previous <see cref="GameUpdate"/>.</summary>
public class TileUpdate : INetworkSerializable {
  public uint Index;
  public ulong Tile;
  public uint Troop;
  public byte Overlay;
  public byte TroopStatus;
  /// <summary>A packed <see cref="Common.TroopNote"/>.</summary>
  public uint TroopNote;
  /// <summary>The turn the building on the tile went up.</summary>
  public uint BuiltTurn;

  public void Serialize(List<byte> bytes) {
    Index.Serialize(bytes);
    Tile.Serialize(bytes);
    Troop.Serialize(bytes);
    Overlay.Serialize(bytes);
    TroopStatus.Serialize(bytes);
    TroopNote.Serialize(bytes);
    BuiltTurn.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Index.Deserialize(bytes, ref index);
    Tile.Deserialize(bytes, ref index);
    Troop.Deserialize(bytes, ref index);
    Overlay.Deserialize(bytes, ref index);
    TroopStatus.Deserialize(bytes, ref index);
    TroopNote.Deserialize(bytes, ref index);
    BuiltTurn.Deserialize(bytes, ref index);
  }
}

/// <summary>Incremental game state update carried by gameplay broadcast packets.</summary>
public class GameUpdate : INetworkSerializable {
  public List<TileUpdate> Tiles = [];
  public List<GamePlayerData> Players = [];
  /// <summary>The tiles an explorer has walked on, from the one it came out of; none when there was no explorer.</summary>
  public uint[] ExplorerTrail = [];
  /// <summary>Ruins in the fog that the receiver can feel, all of them every time.</summary>
  public uint[] SensedRuins = [];
  /// <summary>Cities in the fog that somebody is about to take, all of them every time, see <see cref="Gameplay.Game.SmokeInTheFog"/>.</summary>
  public uint[] Smoke = [];
  /// <summary>Tiles where the units of the receiver have to stop because of somebody in the fog, see <see cref="Gameplay.Game.TilesHeldFromFog"/>.</summary>
  public uint[] HeldTiles = [];
  /// <summary>Units of the receiver on land that whoever is in front of them doesn't know, see <see cref="Gameplay.Game.UnseenUnits"/>.</summary>
  public uint[] UnseenUnits = [];
  /// <summary>Where pieces have gone off, one after the other, see <see cref="HouseRules.Fireworks"/>.</summary>
  public uint[] Bangs = [];
  /// <summary>What people call the cities among the tiles: whoever has just found one reads its sign.</summary>
  public List<CityName> CityNames = [];

  public void Serialize(List<byte> bytes) {
    Tiles.Serialize(bytes);
    Players.Serialize(bytes);
    ExplorerTrail.Serialize(bytes);
    SensedRuins.Serialize(bytes);
    Smoke.Serialize(bytes);
    HeldTiles.Serialize(bytes);
    UnseenUnits.Serialize(bytes);
    Bangs.Serialize(bytes);
    CityNames.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Tiles.Deserialize(bytes, ref index);
    Players.Deserialize(bytes, ref index);
    ExplorerTrail = UIntArraySerialization.Read(bytes, ref index);
    SensedRuins = UIntArraySerialization.Read(bytes, ref index);
    Smoke = UIntArraySerialization.Read(bytes, ref index);
    HeldTiles = UIntArraySerialization.Read(bytes, ref index);
    UnseenUnits = UIntArraySerialization.Read(bytes, ref index);
    Bangs = UIntArraySerialization.Read(bytes, ref index);
    CityNames.Deserialize(bytes, ref index);
  }
}
