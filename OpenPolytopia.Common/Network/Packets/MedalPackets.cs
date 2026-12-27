namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;

/// <summary>Asks what is on the shelf of whoever is asking.</summary>
[Packet(110)]
public partial class GetMedalsPacket : IPacket {
  /// <summary>Whether the shelf is in front of them: from now on nothing on it is new any more.</summary>
  public bool Looking;
}

[Packet(111)]
public partial class MedalsPacket : IPacket {
  /// <summary>The ones that have been earned, from the first to the last.</summary>
  public List<MedalEntry> Medals = [];
  /// <summary>Only the tribes with at least a victory.</summary>
  public List<TribeWins> Tribes = [];
  /// <summary>Matches played to the end or not, but over.</summary>
  public uint Matches;
  /// <summary>Matches of the day in a row, up to today or to yesterday.</summary>
  public uint Streak;
}

/// <summary>A medal, and the match that it comes from.</summary>
[Wire]
public partial class MedalEntry {
  public Medal Medal;
  /// <summary>Whose it is.</summary>
  public uint AccountId;
  public ulong GameId;
  public string Match = "";
  public long EarnedAtUnixMs;
  /// <summary>Whether it has never been on the shelf while its owner was looking.</summary>
  public bool IsNew;
}

/// <summary>How many times somebody has won with a tribe.</summary>
[Wire]
public partial class TribeWins {
  public uint Tribe;
  public uint Wins;
}

/// <summary>Somebody turns the key in the lock of a box: from now on the edition in it isn't new any more.</summary>
[Packet(121)]
public partial class OpenBoxPacket : IPacket {
  public uint Tribe;
}
