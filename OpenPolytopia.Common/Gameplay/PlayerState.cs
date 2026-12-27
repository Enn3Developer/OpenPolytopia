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
  /// <summary>What the player has is worth this much, see <see cref="Points"/>.</summary>
  public int Score { get; internal set; }
  public bool Alive { get; set; } = true;
  /// <summary>The city they have started from, whoever has it now.</summary>
  public uint Capital { get; internal set; }
  public HashSet<uint> ExploredTiles { get; } = [];
  public HashSet<int> MetPlayers { get; } = [];

  /// <summary>Enemy units taken down over the whole match.</summary>
  public uint Kills { get; internal set; }
  /// <summary>Turns in a row without attacking anybody.</summary>
  public uint PeacefulTurns { get; internal set; }
  /// <summary>Enemy units that have been talked into changing sides.</summary>
  public uint Converts { get; internal set; }
  /// <summary>How many of its units have become veterans, whatever happened to them.</summary>
  public uint Veterans { get; internal set; }
  /// <summary>The last turn with an attack; 0 when there was none.</summary>
  public uint LastAttackTurn { get; internal set; }
  /// <summary>Corners of the map whose lighthouse was found, one bit each.</summary>
  public uint Lighthouses { get; internal set; }
  /// <summary>Monuments whose task is done, one bit for each <see cref="Wonder"/>.</summary>
  public uint MonumentsReady { get; internal set; }
  public uint MonumentsBuilt { get; internal set; }

  /// <summary>Whether two of them are on the same side.</summary>
  public bool IsTeammateOf(PlayerState other) => other != this && TeamId > 0 && TeamId == other.TeamId;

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
