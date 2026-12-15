namespace OpenPolytopia;

using Common;
using Shouldly;

public class LobbyRulesTest {
  [Theory]
  [InlineData(11u, 9u)]
  [InlineData(12u, 9u)]
  [InlineData(13u, 9u)]
  [InlineData(14u, 16u)]
  [InlineData(16u, 16u)]
  [InlineData(18u, 16u)]
  [InlineData(20u, 16u)]
  [InlineData(30u, 16u)]
  public void TestMaxPlayersFor(uint worldSize, uint expected) =>
    LobbyRules.MaxPlayersFor(worldSize).ShouldBe(expected);

  [Fact]
  public void TestMaxPlayersWorldSizeAndLobbyValidation() {
    for (var s = LobbyRules.MIN_WORLD_SIZE; s < LobbyRules.MAX_WORLD_SIZE; s++)
      LobbyRules.MaxPlayersFor(s + 1).ShouldBeGreaterThanOrEqualTo(LobbyRules.MaxPlayersFor(s));

    (uint Size, bool Valid)[] sizes = [
      (LobbyRules.MIN_WORLD_SIZE, true), (LobbyRules.MAX_WORLD_SIZE, true),
      (LobbyRules.MIN_WORLD_SIZE - 1, false), (LobbyRules.MAX_WORLD_SIZE + 1, false), (0, false)
    ];
    foreach (var (s, valid) in sizes) LobbyRules.IsValidWorldSize(s).ShouldBe(valid);

    (uint Players, uint Size, bool Valid)[] lobbies = [
      (2, 11, true), (9, 11, true), (16, 14, true), (0, 16, false), (1, 16, false),
      (LobbyRules.MIN_PLAYERS, 16, true), (10, 13, false), (10, 14, true), (17, 30, false),
      (2, LobbyRules.MIN_WORLD_SIZE - 1, false), (2, LobbyRules.MAX_WORLD_SIZE + 1, false)
    ];
    foreach (var (p, s, valid) in lobbies) LobbyRules.IsValidLobby(p, s).ShouldBe(valid);
  }
}
