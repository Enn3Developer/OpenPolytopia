namespace OpenPolytopia.Common.Network.Packets;

/// <summary>Creates a persistent account with a unique username.</summary>
[Packet(43)]
public partial class RegisterAccountPacket : IPacket {
  public string Username = "";
  public string Password = "";
}

/// <summary>Authenticates an existing account.</summary>
[Packet(44)]
public partial class LoginPacket : IPacket {
  public string Username = "";
  public string Password = "";
}

/// <summary>Resumes an unexpired session after reconnecting.</summary>
[Packet(45)]
public partial class ResumeSessionPacket : IPacket {
  public string Token = "";
}

/// <summary>Revokes the current session and detaches from all game views.</summary>
[Packet(46)]
public partial class LogoutPacket : IPacket;

/// <summary>Authentication result; PlayerId is the persistent account id.</summary>
[Packet(47)]
public partial class AuthenticationPacket : IPacket {
  /// <summary>Temporary admission failure; keep any saved session token and retry.</summary>
  public bool Retryable;
  public bool Ok;
  public uint PlayerId;
  public string Name = "";
  public string Token = "";
  /// <summary>The pieces that the server knows, and since when; 0 if nobody has ever painted them.</summary>
  public Kit Kit;
  public long KitChangedAt;
}

/// <summary>The same account has come in from somewhere else, and there is only one chair: this connection is about to end.</summary>
[Packet(103)]
public partial class ElsewherePacket : IPacket;

[Packet(3)]
public partial class SetNamePacket : IPacket {
  public string Name = "";
}

[Packet(4)]
public partial class SetNameResponsePacket : IPacket {
  public bool Ok;
}

/// <summary>Tells the server what the pieces of whoever sends it look like now. Everybody at their tables gets to see it.</summary>
[Packet(117)]
public partial class SetKitPacket : IPacket {
  public Kit Kit;
  /// <summary>When it was painted. On another computer, or on another server, the newest one counts.</summary>
  public long ChangedAt;
}
