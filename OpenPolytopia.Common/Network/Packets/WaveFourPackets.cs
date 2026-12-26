namespace OpenPolytopia.Common.Network.Packets;

using System.Collections.Generic;
using Gameplay;

/// <summary>A single entry in a competitive leaderboard response.</summary>
public class LeaderboardEntry : INetworkSerializable {
  public uint AccountId;
  public string Name = "";
  public int Elo;
  public uint Wins;
  public uint Losses;
  public int HighestScore;
  public uint FavoriteTribe;

  public void Serialize(List<byte> bytes) {
    AccountId.Serialize(bytes);
    Name.Serialize(bytes);
    Elo.Serialize(bytes);
    Wins.Serialize(bytes);
    Losses.Serialize(bytes);
    HighestScore.Serialize(bytes);
    FavoriteTribe.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    AccountId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Elo.Deserialize(bytes, ref index);
    Wins.Deserialize(bytes, ref index);
    Losses.Deserialize(bytes, ref index);
    HighestScore.Deserialize(bytes, ref index);
    FavoriteTribe.Deserialize(bytes, ref index);
  }
}

/// <summary>Summary of a completed match in a player's match history.</summary>
public class MatchHistoryEntry : INetworkSerializable {
  public ulong GameId;
  /// <summary>Empty when it was played before matches had one.</summary>
  public string Name = "";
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

  public void Serialize(List<byte> bytes) {
    GameId.Serialize(bytes);
    GameMode.Serialize(bytes);
    MapType.Serialize(bytes);
    WorldSize.Serialize(bytes);
    IsRanked.Serialize(bytes);
    PlayerCount.Serialize(bytes);
    Turns.Serialize(bytes);
    WinnerPlayerId.Serialize(bytes);
    WinnerTeamId.Serialize(bytes);
    MyEloDelta.Serialize(bytes);
    FinishedAtUnixMs.Serialize(bytes);
    HasReplay.Serialize(bytes);
    Summary.Serialize(bytes);
    Name.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    GameId.Deserialize(bytes, ref index);
    GameMode.Deserialize(bytes, ref index);
    MapType.Deserialize(bytes, ref index);
    WorldSize.Deserialize(bytes, ref index);
    IsRanked.Deserialize(bytes, ref index);
    PlayerCount.Deserialize(bytes, ref index);
    Turns.Deserialize(bytes, ref index);
    WinnerPlayerId.Deserialize(bytes, ref index);
    WinnerTeamId.Deserialize(bytes, ref index);
    MyEloDelta.Deserialize(bytes, ref index);
    FinishedAtUnixMs.Deserialize(bytes, ref index);
    HasReplay.Deserialize(bytes, ref index);
    Summary = StringSerialization.Read(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
  }
}

/// <summary>Player metadata stored alongside a match replay.</summary>
public class ReplayPlayerMeta : INetworkSerializable {
  public uint PlayerId;
  public string Name = "";
  public uint Tribe;
  public byte TeamId;
  public byte Paint;
  public Kit Kit;

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    TeamId.Serialize(bytes);
    Paint.Serialize(bytes);
    Kit.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    PlayerId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Tribe.Deserialize(bytes, ref index);
    TeamId.Deserialize(bytes, ref index);
    Paint.Deserialize(bytes, ref index);
    Kit.Deserialize(bytes, ref index);
  }
}

[GeneratedPacket]
public partial class AddBotPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public byte Difficulty;
  [PacketField] public uint Tribe = uint.MaxValue;
  [PacketField] public byte TeamId;
}

[GeneratedPacket]
public partial class RemoveBotPacket : IPacket {
  [PacketField] public ulong LobbyId;
  [PacketField] public uint BotSlotId;
}

[GeneratedPacket]
public partial class BotActionResponsePacket : IPacket {
  [PacketField] public LobbyActionResult Result;
  [PacketField] public ulong LobbyId;
  [PacketField] public uint BotSlotId;
}

[GeneratedPacket]
public partial class GetLeaderboardPacket : IPacket {
  [PacketField] public byte Bracket;
  [PacketField] public uint Limit;
}

[GeneratedPacket]
public partial class LeaderboardPacket : IPacket {
  [PacketField] public byte Bracket;
  [PacketField] public List<LeaderboardEntry> Entries { get; set; } = [];
}

[GeneratedPacket]
public partial class GetMatchHistoryPacket : IPacket {
  [PacketField] public uint AccountId;
  [PacketField] public uint Limit;
}

[GeneratedPacket]
public partial class MatchHistoryPacket : IPacket {
  [PacketField] public uint AccountId;
  [PacketField] public int Elo1v1;
  [PacketField] public int EloFfa; // cspell:ignore Ffa
  [PacketField] public int EloTeam;
  [PacketField] public uint Wins;
  [PacketField] public uint Losses;
  [PacketField] public int HighestScore;
  [PacketField] public List<MatchHistoryEntry> Matches { get; set; } = [];
}

[GeneratedPacket]
public partial class GetMatchReplayPacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Compressed match replay payload with static terrain and player metadata.</summary>
public class MatchReplayPacket : IPacket {
  public GameActionResult Result;
  public ulong GameId;
  public uint GridSize;
  public byte[] StaticTerrain = [];
  public List<ReplayPlayerMeta> Players = [];
  public byte[] CompressedFrames = [];

  public void Serialize(List<byte> bytes) {
    ((byte)Result).Serialize(bytes);
    GameId.Serialize(bytes);
    GridSize.Serialize(bytes);
    StaticTerrain.Serialize(bytes);
    Players.Serialize(bytes);
    CompressedFrames.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Result = (GameActionResult)ByteSerialization.Read(bytes, ref index);
    GameId.Deserialize(bytes, ref index);
    GridSize.Deserialize(bytes, ref index);
    StaticTerrain = ByteArraySerialization.Read(bytes, ref index);
    Players.Clear();
    Players.Deserialize(bytes, ref index);
    CompressedFrames = ByteArraySerialization.Read(bytes, ref index);
  }
}

internal static class WaveFourPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<AddBotPacket>(73);
    PacketRegistrar.RegisterPacket<RemoveBotPacket>(74);
    PacketRegistrar.RegisterPacket<BotActionResponsePacket>(75);
    PacketRegistrar.RegisterPacket<GetLeaderboardPacket>(76);
    PacketRegistrar.RegisterPacket<LeaderboardPacket>(77);
    PacketRegistrar.RegisterPacket<GetMatchHistoryPacket>(78);
    PacketRegistrar.RegisterPacket<MatchHistoryPacket>(79);
    PacketRegistrar.RegisterPacket<GetMatchReplayPacket>(80);
    PacketRegistrar.RegisterPacket<MatchReplayPacket>(81);
  }
}
