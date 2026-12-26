namespace OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Result of a lobby-related request
/// </summary>
public enum LobbyActionResult : byte {
  Ok = 0,
  NotRegistered = 1,
  LobbyNotFound = 2,
  LobbyAlreadyStarted = 3,
  LobbyFull = 4,
  AlreadyJoinedLobby = 5,
  NotInLobby = 6,
  InvalidParameters = 7,
  TooManyLobbies = 8,
  TribeTaken = 9,
  /// <summary>There are more players at the table than the new rules have room for.</summary>
  NoRoom = 10,
  NotEnoughPlayers = 11,
  NotEverybodyReady = 12,
  /// <summary>Everybody is on the same side.</summary>
  OneTeam = 13,
  NotHost = 14,
  /// <summary>Somebody at the table has that paint, or one that looks the same.</summary>
  PaintTaken = 15,
}
