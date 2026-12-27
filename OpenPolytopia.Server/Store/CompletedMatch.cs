namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Somebody who has played a match that is over.</summary>
public sealed record CompletedMatchPlayer(int PlayerId, uint AccountId, string Name, uint Tribe, byte TeamId, int Score, bool IsBot) {
  public byte Paint { get; init; }
  public Kit Kit { get; init; }
}

/// <summary>All that there is to know about a match when it's over.</summary>
public sealed record CompletedMatchRecord(ulong GameId, uint GameMode, uint MapType, uint WorldSize, bool FogEnabled, uint Turns,
  int WinnerPlayerId, byte WinnerTeamId, long FinishedAtUnixMs, uint GridSize, byte[] StaticTerrain, byte[] CompressedFrames,
  IReadOnlyList<CompletedMatchPlayer> Players) {
  /// <summary>Shorter ones say nothing about how good anybody is.</summary>
  private const uint SHORTEST_RANKED = 4;

  public string Name { get; init; } = "";
  /// <summary>The day it was the match of, if it was one of those.</summary>
  public int? Day { get; init; }
  public MatchTale Tale { get; init; } = new();
  /// <summary>What the people who played it have done, by player.</summary>
  public IReadOnlyDictionary<int, Feats> Feats { get; init; } = new Dictionary<int, Feats>();
  /// <summary>What the table had agreed on: rankings and medals are for matches by the book.</summary>
  public HouseRules House { get; init; }

  public Bracket Bracket => Brackets.Of(Players.Any(player => player.TeamId > 0), Players.Count);
  public bool HasReplay => StaticTerrain.Length > 0 && CompressedFrames.Length > 0;
  /// <summary>Whether it counts for the rankings: people against people, by the book, and long enough.</summary>
  public bool IsRanked => FogEnabled && Turns >= SHORTEST_RANKED && House == HouseRules.None && !Players.Any(player => player.IsBot);

  /// <summary>A team wins together.</summary>
  public bool HasWon(CompletedMatchPlayer player) =>
    player.PlayerId == WinnerPlayerId || (WinnerTeamId > 0 && player.TeamId == WinnerTeamId);
}
