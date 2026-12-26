namespace OpenPolytopia.Common.Gameplay;

using System.Collections.Generic;

/// <summary>Lossless capture of mutable <see cref="Game"/> state.</summary>
public sealed class GameSnapshot {
  public const int CURRENT_VERSION = 4;
  /// <summary>The oldest version that can still be restored.</summary>
  public const int OLDEST_VERSION = 1;

  public required int Version { get; init; }
  public required uint GridSize { get; init; }
  public required ulong[] Tiles { get; init; }
  public required uint[] Troops { get; init; }
  public required uint[] CityIndexes { get; init; }
  public required IReadOnlyList<PlayerSnapshot> Players { get; init; }
  public required uint MaxTurns { get; init; }
  public required uint Turn { get; init; }
  public required int CurrentPlayer { get; init; }
  public required bool Started { get; init; }
  public required bool Over { get; init; }
  public required int Winner { get; init; }
  /// <summary>Passengers as version 1 saved them; <see cref="TroopNotes"/> took over.</summary>
  public byte[]? CarriedTypes { get; init; }
  /// <summary><see cref="TroopNote.Raw"/> of the tiles whose troop has one.</summary>
  public Dictionary<uint, uint>? TroopNotes { get; init; }
  /// <summary>The turn each building went up.</summary>
  public Dictionary<uint, uint>? BuiltTurns { get; init; }
  public Dictionary<uint, int[]>? PendingRewards { get; init; }
  public GameMode Mode { get; init; }
  public MapType MapType { get; init; }
  public int GloryScoreTarget { get; init; }
  public int MapSeed { get; init; }
  public byte TribeDraftMode { get; init; }
  public bool? FogEnabled { get; init; }
  public HouseRules House { get; init; }
  public bool? AllowSpectators { get; init; }
  public bool SpectatorDelay { get; init; }
  public IReadOnlyList<DiplomacyPairSnapshot>? DiplomacyPairs { get; init; }
  public IReadOnlyList<EmbassySnapshot>? Embassies { get; init; }
  public Dictionary<int, int[]>? AttackLocks { get; init; }
  public byte[]? TileOverlays { get; init; }
  public byte[]? TroopStatuses { get; init; }
  public Dictionary<uint, uint[]>? CentipedeChains { get; init; }
}

public sealed record DiplomacyPairSnapshot(int PlayerA, int PlayerB, DiplomacyState State, int PeaceOffererId,
  uint PeaceOfferedTurn, uint WarBrokenTurn);

public sealed record EmbassySnapshot(int FromPlayerId, int ToPlayerId);

public sealed class PlayerSnapshot {
  public required int Id { get; init; }
  public required TribeType Tribe { get; init; }
  public byte TeamId { get; init; }
  public byte BotDifficulty { get; set; }
  public required int Stars { get; init; }
  public required int Score { get; init; }
  public required bool Alive { get; init; }
  public required IReadOnlyList<string> ResearchedTechs { get; init; }
  public IReadOnlyList<uint>? ExploredTiles { get; init; }
  public IReadOnlyList<int>? MetPlayers { get; init; }
  /// <summary>The city the player started from, whoever has it now; 0 when nobody wrote it down.</summary>
  public uint Capital { get; init; }
  public uint Kills { get; init; }
  public uint PeacefulTurns { get; init; }
  public uint Converts { get; init; }
  public uint Veterans { get; init; }
  public uint LastAttackTurn { get; init; }
  /// <summary>Null in matches saved before lighthouses.</summary>
  public uint? Lighthouses { get; init; }
  public uint MonumentsReady { get; init; }
  public uint MonumentsBuilt { get; init; }
}
