namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

[Packet(18)]
public partial class GetGameStatePacket : IPacket {
  public ulong GameId;
}

/// <summary>Full game state; Tiles[i] and Troops[i] are packed Tile.Raw and TroopData.Raw (0 = none).</summary>
[Packet(19)]
public partial class GameStatePacket : IMatchNews {
  public GameActionResult Result;
  public ulong GameId { get; set; }
  public uint WorldSize;
  public uint Turn;
  public uint CurrentPlayer;
  public uint MaxTurns;
  public bool Over;
  public uint Winner;
  public List<GamePlayerData> Players = [];
  public ulong[] Tiles = [];
  public uint[] Troops = [];
  public byte[] FogMask = [];
  public bool FogEnabled = true;
  public bool IsSpectator;
  public bool SpectatorDelayed;
  public byte[] TileOverlays = [];
  public byte[] TroopStatuses = [];
  /// <summary>A packed <see cref="TroopNote"/> for every tile.</summary>
  public uint[] TroopNotes = [];
  /// <summary>The turn each building went up.</summary>
  public uint[] BuiltTurns = [];
  /// <summary>Ruins in the fog that the receiver can feel.</summary>
  public uint[] SensedRuins = [];
  /// <summary>The same as in a <see cref="GameUpdate"/>.</summary>
  public uint[] Smoke = [], HeldTiles = [], UnseenUnits = [];
  public HouseRules House;
  /// <summary>The cities that somebody has given a name.</summary>
  public List<CityName> CityNames = [];

  public bool IsTileExplored(uint index) =>
    FogMask.Length == 0 || ((int)(index >> 3) < FogMask.Length && (FogMask[index >> 3] & (1 << (int)(index & 7))) != 0);
}

/// <summary>Incremental game state update carried by gameplay broadcast packets.</summary>
[Wire]
public partial class GameUpdate {
  public List<TileUpdate> Tiles = [];
  public List<GamePlayerData> Players = [];
  /// <summary>The tiles an explorer has walked on, from the one it came out of; none when there was no explorer.</summary>
  public uint[] ExplorerTrail = [];
  /// <summary>Ruins in the fog that the receiver can feel, all of them every time.</summary>
  public uint[] SensedRuins = [];
  /// <summary>
  /// Cities in the fog that somebody is about to take, all of them every time, see <see cref="Common.Gameplay.Sight.SmokeInTheFog"/>.
  /// </summary>
  public uint[] Smoke = [];
  /// <summary>
  /// Tiles where the units of the receiver have to stop because of somebody in the fog, see <see
  /// cref="Common.Gameplay.Sight.TilesHeldFromFog"/>.
  /// </summary>
  public uint[] HeldTiles = [];
  /// <summary>
  /// Units of the receiver on land that whoever is in front of them doesn't know, see <see cref="Common.Gameplay.Sight.UnseenUnits"/>.
  /// </summary>
  public uint[] UnseenUnits = [];
  /// <summary>Where pieces have gone off, one after the other, see <see cref="HouseRules.Fireworks"/>.</summary>
  public uint[] Bangs = [];
  /// <summary>What people call the cities among the tiles: whoever has just found one reads its sign.</summary>
  public List<CityName> CityNames = [];
}

/// <summary>A single grid tile that changed since the previous <see cref="GameUpdate"/>.</summary>
[Wire]
public partial class TileUpdate {
  public uint Index;
  public ulong Tile;
  public uint Troop;
  public byte Overlay;
  public byte TroopStatus;
  /// <summary>A packed <see cref="Common.TroopNote"/>.</summary>
  public uint TroopNote;
  /// <summary>The turn the building on the tile went up.</summary>
  public uint BuiltTurn;
}

/// <summary>Snapshot of a single player's public game state.</summary>
[Wire]
public partial class GamePlayerData {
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

  /// <summary>The same player in the eyes of an opponent: what somebody has researched is their own business.</summary>
  public GamePlayerData WithoutSecrets() {
    var seen = (GamePlayerData)MemberwiseClone();
    seen.ResearchedTechs = [];
    return seen;
  }
}

/// <summary>A city that has a name of its own, and not the one that it was given when the map was made.</summary>
[Wire]
public partial class CityName {
  /// <summary>Its tile.</summary>
  public uint Index;
  public string Name = "";
}
