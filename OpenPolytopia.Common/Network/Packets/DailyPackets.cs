namespace OpenPolytopia.Common.Network.Packets;

/// <summary>Asks about the match of the day.</summary>
[Packet(91)]
public partial class GetDailyPacket : IPacket;

/// <summary>The match of the day, and how everybody has done so far.</summary>
[Packet(94)]
public partial class DailyPacket : IPacket {
  /// <summary>Days since the first of January of the year 1, as the server counts them.</summary>
  public int Day;
  public string Name = "";
  public uint Tribe;
  public uint MapType;
  public uint WorldSize;
  public uint Turns;
  public byte Difficulty;
  /// <summary>Who sits at the table, separated by commas: no bot has one in its name.</summary>
  public string Rivals = "";
  public uint SecondsLeft;
  /// <summary>The match, if it has been started and isn't over yet.</summary>
  public ulong GameId;
  /// <summary>The place of the player on the board of the day; 0 without a result.</summary>
  public uint MyPlace;
  public int MyScore;
  /// <summary>The match with that result; 0 without one.</summary>
  public ulong MyGame;
  public uint HowMany;
  /// <summary>Days in a row that the player has played, up to today or to yesterday.</summary>
  public uint Streak;
  public List<DailyEntry> Best = [];
  /// <summary>Who won yesterday; empty when nobody played.</summary>
  public string YesterdayName = "";
  public int YesterdayScore;
}

/// <summary>Somebody who has played the match of the day.</summary>
[Wire]
public partial class DailyEntry {
  public uint AccountId;
  public string Name = "";
  public int Score;
  /// <summary>Whether they also beat the bots.</summary>
  public bool Won;
}

/// <summary>Sits down at the match of the day, or goes back to it. Everybody has one try.</summary>
[Packet(92)]
public partial class PlayDailyPacket : IPacket;

/// <summary>Where the match of the day is, ready to be opened; 0 when it has already been played.</summary>
[Packet(93)]
public partial class DailyReadyPacket : IPacket {
  public ulong GameId;
}
