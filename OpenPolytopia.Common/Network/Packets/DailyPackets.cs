namespace OpenPolytopia.Common.Network.Packets;

/// <summary>Asks about the match of the day.</summary>
[GeneratedPacket]
public partial class GetDailyPacket : IPacket;

/// <summary>Sits down at the match of the day, or goes back to it. Everybody has one try.</summary>
[GeneratedPacket]
public partial class PlayDailyPacket : IPacket;

/// <summary>Where the match of the day is, ready to be opened; 0 when it has already been played.</summary>
[GeneratedPacket]
public partial class DailyReadyPacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Somebody who has played the match of the day.</summary>
public class DailyEntry : INetworkSerializable {
  public uint AccountId;
  public string Name = "";
  public int Score;
  /// <summary>Whether they also beat the bots.</summary>
  public bool Won;

  public void Serialize(List<byte> bytes) {
    AccountId.Serialize(bytes);
    Name.Serialize(bytes);
    Score.Serialize(bytes);
    Won.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    AccountId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Score.Deserialize(bytes, ref index);
    Won.Deserialize(bytes, ref index);
  }
}

/// <summary>The match of the day, and how everybody has done so far.</summary>
[GeneratedPacket]
public partial class DailyPacket : IPacket {
  /// <summary>Days since the first of January of the year 1, as the server counts them.</summary>
  [PacketField] public int Day;
  [PacketField] public string Name = "";
  [PacketField] public uint Tribe;
  [PacketField] public uint MapType;
  [PacketField] public uint WorldSize;
  [PacketField] public uint Turns;
  [PacketField] public byte Difficulty;
  /// <summary>Who sits at the table, separated by commas: no bot has one in its name.</summary>
  [PacketField] public string Rivals = "";
  [PacketField] public uint SecondsLeft;
  /// <summary>The match, if it has been started and isn't over yet.</summary>
  [PacketField] public ulong GameId;
  /// <summary>The place of the player on the board of the day; 0 without a result.</summary>
  [PacketField] public uint MyPlace;
  [PacketField] public int MyScore;
  /// <summary>The match with that result; 0 without one.</summary>
  [PacketField] public ulong MyGame;
  [PacketField] public uint HowMany;
  /// <summary>Days in a row that the player has played, up to today or to yesterday.</summary>
  [PacketField] public uint Streak;
  [PacketField] public List<DailyEntry> Best = [];
  /// <summary>Who won yesterday; empty when nobody played.</summary>
  [PacketField] public string YesterdayName = "";
  [PacketField] public int YesterdayScore;
}

internal static class DailyPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<GetDailyPacket>(91);
    PacketRegistrar.RegisterPacket<PlayDailyPacket>(92);
    PacketRegistrar.RegisterPacket<DailyReadyPacket>(93);
    PacketRegistrar.RegisterPacket<DailyPacket>(94);
  }
}
