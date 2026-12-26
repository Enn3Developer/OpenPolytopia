namespace OpenPolytopia.Common.Network.Packets;

using System.Collections.Generic;
using Gameplay;

/// <summary>A medal, and the match that it comes from.</summary>
public class MedalEntry : INetworkSerializable {
  public Medal Medal;
  /// <summary>Whose it is.</summary>
  public uint AccountId;
  public ulong GameId;
  public string Match = "";
  public long EarnedAtUnixMs;
  /// <summary>Whether it has never been on the shelf while its owner was looking.</summary>
  public bool IsNew;

  public void Serialize(List<byte> bytes) {
    ((byte)Medal).Serialize(bytes);
    AccountId.Serialize(bytes);
    GameId.Serialize(bytes);
    Match.Serialize(bytes);
    EarnedAtUnixMs.Serialize(bytes);
    IsNew.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Medal = (Medal)ByteSerialization.Read(bytes, ref index);
    AccountId.Deserialize(bytes, ref index);
    GameId.Deserialize(bytes, ref index);
    Match = StringSerialization.Read(bytes, ref index);
    EarnedAtUnixMs.Deserialize(bytes, ref index);
    IsNew.Deserialize(bytes, ref index);
  }
}

/// <summary>How many times somebody has won with a tribe.</summary>
public class TribeWins : INetworkSerializable {
  public uint Tribe;
  public uint Wins;

  public void Serialize(List<byte> bytes) {
    Tribe.Serialize(bytes);
    Wins.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Tribe.Deserialize(bytes, ref index);
    Wins.Deserialize(bytes, ref index);
  }
}

/// <summary>How the matches with somebody else have gone, as far as one of the two has won them.</summary>
public class HeadToHead : INetworkSerializable {
  public uint AccountId;
  /// <summary>Won by whoever is asking.</summary>
  public uint Won;
  /// <summary>Won by the other one.</summary>
  public uint Lost;

  public void Serialize(List<byte> bytes) {
    AccountId.Serialize(bytes);
    Won.Serialize(bytes);
    Lost.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    AccountId.Deserialize(bytes, ref index);
    Won.Deserialize(bytes, ref index);
    Lost.Deserialize(bytes, ref index);
  }
}

/// <summary>Asks what is on the shelf of whoever is asking.</summary>
[GeneratedPacket]
public partial class GetMedalsPacket : IPacket {
  /// <summary>Whether the shelf is in front of them: from now on nothing on it is new any more.</summary>
  [PacketField] public bool Looking;
}

/// <summary>Somebody turns the key in the lock of a box: from now on the edition in it isn't new any more.</summary>
[GeneratedPacket]
public partial class OpenBoxPacket : IPacket {
  [PacketField] public uint Tribe;
}

[GeneratedPacket]
public partial class MedalsPacket : IPacket {
  /// <summary>The ones that have been earned, from the first to the last.</summary>
  [PacketField] public List<MedalEntry> Medals = [];
  /// <summary>Only the tribes with at least a victory.</summary>
  [PacketField] public List<TribeWins> Tribes = [];
  /// <summary>Matches played to the end or not, but over.</summary>
  [PacketField] public uint Matches;
  /// <summary>Matches of the day in a row, up to today or to yesterday.</summary>
  [PacketField] public uint Streak;
}

/// <summary>Asks how a match that is over went.</summary>
[GeneratedPacket]
public partial class GetEndingPacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>What there is to say about a match that is over, besides who won it.</summary>
[GeneratedPacket]
public partial class EndingPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public MatchTale Tale = new();
  /// <summary>The ones that this match has given to whoever is asking or, at home, to everybody at the computer.</summary>
  [PacketField] public List<MedalEntry> Medals = [];
  /// <summary>Whoever is asking against each of the other people in the match, this one included.</summary>
  [PacketField] public List<HeadToHead> Versus = [];
}

/// <summary>Asks how the matches with some other people have gone.</summary>
[GeneratedPacket]
public partial class GetHeadToHeadPacket : IPacket {
  [PacketField] public uint[] AccountIds = [];
}

[GeneratedPacket]
public partial class HeadToHeadPacket : IPacket {
  [PacketField] public List<HeadToHead> Versus = [];
}

internal static class MedalPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<GetMedalsPacket>(110);
    PacketRegistrar.RegisterPacket<MedalsPacket>(111);
    PacketRegistrar.RegisterPacket<GetEndingPacket>(112);
    PacketRegistrar.RegisterPacket<EndingPacket>(113);
    PacketRegistrar.RegisterPacket<GetHeadToHeadPacket>(114);
    PacketRegistrar.RegisterPacket<HeadToHeadPacket>(115);
    PacketRegistrar.RegisterPacket<OpenBoxPacket>(121);
  }
}
