namespace OpenPolytopia.Common;

public static class LobbyRules {
  public const uint MIN_WORLD_SIZE = 11;
  public const uint MAX_WORLD_SIZE = 30;
  public const uint MIN_PLAYERS = 2;

  private const uint BIG_WORLD_SIZE = 14;
  private const uint MAX_PLAYERS_SMALL_WORLD = 9;
  private const uint MAX_PLAYERS_BIG_WORLD = 16;

  public static uint MaxPlayersFor(uint worldSize) =>
    worldSize < BIG_WORLD_SIZE ? MAX_PLAYERS_SMALL_WORLD : MAX_PLAYERS_BIG_WORLD;

  public static bool IsValidWorldSize(uint worldSize) => worldSize is >= MIN_WORLD_SIZE and <= MAX_WORLD_SIZE;

  public static bool IsValidLobby(uint maxPlayers, uint worldSize) =>
    IsValidWorldSize(worldSize) && maxPlayers >= MIN_PLAYERS && maxPlayers <= MaxPlayersFor(worldSize);
}
