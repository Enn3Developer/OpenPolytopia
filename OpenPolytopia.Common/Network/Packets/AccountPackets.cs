namespace OpenPolytopia.Common.Network.Packets;

/// <summary>Creates a persistent account with a unique username.</summary>
[GeneratedPacket]
public partial class RegisterAccountPacket : IPacket {
  [PacketField] public string Username = "";
  [PacketField] public string Password = "";
}

/// <summary>Authenticates an existing account.</summary>
[GeneratedPacket]
public partial class LoginPacket : IPacket {
  [PacketField] public string Username = "";
  [PacketField] public string Password = "";
}

/// <summary>Resumes an unexpired session after reconnecting.</summary>
[GeneratedPacket]
public partial class ResumeSessionPacket : IPacket {
  [PacketField] public string Token = "";
}

/// <summary>Revokes the current session and detaches from all game views.</summary>
[GeneratedPacket]
public partial class LogoutPacket : IPacket { }

/// <summary>Authentication result; PlayerId is the persistent account id.</summary>
[GeneratedPacket]
public partial class AuthenticationPacket : IPacket {
  /// <summary>Temporary admission failure; keep any saved session token and retry.</summary>
  [PacketField] public bool Retryable;
  [PacketField] public bool Ok;
  [PacketField] public uint PlayerId;
  [PacketField] public string Name = "";
  [PacketField] public string Token = "";
  /// <summary>The pieces that the server knows, and since when; 0 if nobody has ever painted them.</summary>
  [PacketField] public Kit Kit;
  [PacketField] public long KitChangedAt;
}

/// <summary>Tells the server what the pieces of whoever sends it look like now. Everybody at their tables gets to see it.</summary>
[GeneratedPacket]
public partial class SetKitPacket : IPacket {
  [PacketField] public Kit Kit;
  /// <summary>When it was painted. On another computer, or on another server, the newest one counts.</summary>
  [PacketField] public long ChangedAt;
}

/// <summary>Lists games belonging to the authenticated account.</summary>
[GeneratedPacket]
public partial class GetMyGamesPacket : IPacket { }

/// <summary>Ids of the account's active and completed games.</summary>
[GeneratedPacket]
public partial class MyGamesPacket : IPacket {
  [PacketField] public ulong[] GameIds = [];
  /// <summary>What is going on in the ones that are not over.</summary>
  [PacketField] public List<MyGameInfo> Games { get; set; } = [];
  [PacketField] public long ServerUnixMilliseconds;
}

/// <summary>Somebody in a match, as they are told to the others before opening it.</summary>
public class GamePlayerInfo : INetworkSerializable {
  public uint PlayerId;
  public uint AccountId;
  public string Name = "";
  public uint Tribe;
  public byte TeamId;
  public bool Alive;
  public bool IsBot;
  public byte Paint;
  /// <summary>What there is to see of their set besides the paint.</summary>
  public Kit Kit;

  public void Serialize(List<byte> bytes) {
    PlayerId.Serialize(bytes);
    AccountId.Serialize(bytes);
    Name.Serialize(bytes);
    Tribe.Serialize(bytes);
    TeamId.Serialize(bytes);
    Alive.Serialize(bytes);
    IsBot.Serialize(bytes);
    Paint.Serialize(bytes);
    Kit.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    PlayerId.Deserialize(bytes, ref index);
    AccountId.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
    Tribe.Deserialize(bytes, ref index);
    TeamId.Deserialize(bytes, ref index);
    Alive.Deserialize(bytes, ref index);
    IsBot.Deserialize(bytes, ref index);
    Paint.Deserialize(bytes, ref index);
    Kit.Deserialize(bytes, ref index);
  }
}

/// <summary>A match of the account that is still being played.</summary>
public class MyGameInfo : INetworkSerializable {
  public ulong GameId;
  public string Name = "";
  public uint Turn;
  public uint WorldSize;
  public uint GameMode;
  public uint MapType;
  /// <summary>Turn timer: 0 for Live, 1 for 24-hour turns.</summary>
  public uint TimerMode;
  /// <summary>Whose turn it is.</summary>
  public uint CurrentPlayer;
  /// <summary>When the turn runs out, 0 if it doesn't.</summary>
  public long DeadlineUnixMilliseconds;
  public List<GamePlayerInfo> Players = [];

  public void Serialize(List<byte> bytes) {
    GameId.Serialize(bytes);
    Turn.Serialize(bytes);
    WorldSize.Serialize(bytes);
    GameMode.Serialize(bytes);
    MapType.Serialize(bytes);
    TimerMode.Serialize(bytes);
    CurrentPlayer.Serialize(bytes);
    DeadlineUnixMilliseconds.Serialize(bytes);
    Players.Serialize(bytes);
    Name.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    GameId.Deserialize(bytes, ref index);
    Turn.Deserialize(bytes, ref index);
    WorldSize.Deserialize(bytes, ref index);
    GameMode.Deserialize(bytes, ref index);
    MapType.Deserialize(bytes, ref index);
    TimerMode.Deserialize(bytes, ref index);
    CurrentPlayer.Deserialize(bytes, ref index);
    DeadlineUnixMilliseconds.Deserialize(bytes, ref index);
    Players.Deserialize(bytes, ref index);
    Name = StringSerialization.Read(bytes, ref index);
  }
}

/// <summary>Opens an existing game membership and subscribes to updates.</summary>
[GeneratedPacket]
public partial class JoinGamePacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Closes a game view without resigning.</summary>
[GeneratedPacket]
public partial class LeaveGamePacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Explicitly resigns a member from a game.</summary>
[GeneratedPacket]
public partial class ResignGamePacket : IPacket {
  [PacketField] public ulong GameId;
}

/// <summary>Result of leaving or resigning from a game.</summary>
[GeneratedPacket]
public partial class MembershipResultPacket : IPacket {
  [PacketField] public ulong GameId;
  [PacketField] public Gameplay.GameActionResult Result;
}

internal static class PersonalPacketRegistration {
  [System.Runtime.CompilerServices.ModuleInitializer]
  internal static void Register() {
    PacketRegistrar.RegisterAllPackets();
    PacketRegistrar.RegisterPacket<SetKitPacket>(117);
    PacketRegistrar.RegisterPacket<SetPaintPacket>(118);
    PacketRegistrar.RegisterPacket<RenameCityPacket>(119);
    PacketRegistrar.RegisterPacket<CityRenamedPacket>(120);
  }
}
