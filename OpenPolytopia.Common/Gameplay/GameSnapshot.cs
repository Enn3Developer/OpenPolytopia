namespace OpenPolytopia.Common.Gameplay;

using System.Collections.Generic;

/// <summary>Lossless capture of mutable <see cref="Game"/> state.</summary>
public sealed class GameSnapshot {
  public const int CURRENT_VERSION = 1;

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
  public byte[]? CarriedTypes { get; init; }
  public Dictionary<uint, int[]>? PendingRewards { get; init; }
}

public sealed class PlayerSnapshot {
  public required int Id { get; init; }
  public required TribeType Tribe { get; init; }
  public required int Stars { get; init; }
  public required int Score { get; init; }
  public required bool Alive { get; init; }
  public required IReadOnlyList<string> ResearchedTechs { get; init; }
  public IReadOnlyList<uint>? ExploredTiles { get; init; }
  public IReadOnlyList<int>? MetPlayers { get; init; }
}
