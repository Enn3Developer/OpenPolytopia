namespace OpenPolytopia.Common.Gameplay;

using System.Collections.Generic;

public class PlayerState {
  private int _stars;

  public int Id { get; }
  public TribeType Tribe { get; }
  public byte TeamId { get; }
  public byte BotDifficulty { get; }
  public int Stars { get => _stars; set => _stars = value < 0 ? 0 : value; }
  public TechTree TechTree { get; }
  public Score Score { get; } = new();
  public bool Alive { get; set; } = true;
  public HashSet<uint> ExploredTiles { get; } = [];
  public HashSet<int> MetPlayers { get; } = [];

  internal PlayerState(int id, TribeType tribe, int startingStars, TechTree techTree, byte teamId = 0,
    byte botDifficulty = 0) {
    Id = id;
    Tribe = tribe;
    TeamId = teamId;
    BotDifficulty = botDifficulty;
    Stars = startingStars;
    TechTree = techTree;
  }
}
