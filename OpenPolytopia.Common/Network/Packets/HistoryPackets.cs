namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

[Packet(76)]
public partial class GetLeaderboardPacket : IPacket {
  public byte Bracket;
  public uint Limit;
}

[Packet(77)]
public partial class LeaderboardPacket : IPacket {
  public byte Bracket;
  public List<LeaderboardEntry> Entries { get; set; } = [];
}

/// <summary>A single entry in a competitive leaderboard response.</summary>
[Wire]
public partial class LeaderboardEntry {
  public uint AccountId;
  public string Name = "";
  public int Elo;
  public uint Wins;
  public uint Losses;
  public int HighestScore;
  public uint FavoriteTribe;
}

[Packet(78)]
public partial class GetMatchHistoryPacket : IPacket {
  public uint AccountId;
  public uint Limit;
}

[Packet(79)]
public partial class MatchHistoryPacket : IPacket {
  public uint AccountId;
  public int Elo1v1;
  public int EloFfa; // cspell:ignore Ffa
  public int EloTeam;
  public uint Wins;
  public uint Losses;
  public int HighestScore;
  public List<MatchHistoryEntry> Matches { get; set; } = [];
}

/// <summary>Summary of a completed match in a player's match history.</summary>
[Wire]
public partial class MatchHistoryEntry {
  public ulong GameId;
  public uint GameMode;
  public uint MapType;
  public uint WorldSize;
  public bool IsRanked;
  public uint PlayerCount;
  public uint Turns;
  public uint WinnerPlayerId;
  public byte WinnerTeamId;
  public int MyEloDelta;
  public long FinishedAtUnixMs;
  public bool HasReplay;
  public string Summary = "";
  /// <summary>Empty when it was played before matches had one.</summary>
  public string Name = "";
}

[Packet(80)]
public partial class GetMatchReplayPacket : IPacket {
  public ulong GameId;
}

/// <summary>Compressed match replay payload with static terrain and player metadata.</summary>
[Packet(81)]
public partial class MatchReplayPacket : IMatchNews {
  public GameActionResult Result;
  public ulong GameId { get; set; }
  public uint GridSize;
  public byte[] StaticTerrain = [];
  public List<ReplayPlayerMeta> Players = [];
  public byte[] CompressedFrames = [];
}

/// <summary>Player metadata stored alongside a match replay.</summary>
[Wire]
public partial class ReplayPlayerMeta {
  public uint PlayerId;
  public string Name = "";
  public uint Tribe;
  public byte TeamId;
  public byte Paint;
  public Kit Kit;
}

/// <summary>Asks how a match that is over went.</summary>
[Packet(112)]
public partial class GetEndingPacket : IPacket {
  public ulong GameId;
}

/// <summary>What there is to say about a match that is over, besides who won it.</summary>
[Packet(113)]
public partial class EndingPacket : IMatchNews {
  public ulong GameId { get; set; }
  public MatchTale Tale = new();
  /// <summary>The ones that this match has given to whoever is asking or, at home, to everybody at the computer.</summary>
  public List<MedalEntry> Medals = [];
  /// <summary>Whoever is asking against each of the other people in the match, this one included.</summary>
  public List<HeadToHead> Versus = [];
}

/// <summary>Asks how the matches with some other people have gone.</summary>
[Packet(114)]
public partial class GetHeadToHeadPacket : IPacket {
  public uint[] AccountIds = [];
}

[Packet(115)]
public partial class HeadToHeadPacket : IPacket {
  public List<HeadToHead> Versus = [];
}

/// <summary>How the matches with somebody else have gone, as far as one of the two has won them.</summary>
[Wire]
public partial class HeadToHead {
  public uint AccountId;
  /// <summary>Won by whoever is asking.</summary>
  public uint Won;
  /// <summary>Won by the other one.</summary>
  public uint Lost;
}
