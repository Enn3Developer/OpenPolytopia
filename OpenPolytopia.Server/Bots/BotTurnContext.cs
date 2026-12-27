namespace OpenPolytopia.Server;

/// <summary>What a bot keeps in mind from one step to the next, as long as its turn lasts.</summary>
public sealed class BotTurnContext(int? seed = null) {
  public const int MAX_ACTIONS_PER_TURN = 64;

  public int ActionsTaken { get; set; }
  /// <summary>What the bot could have thought of this turn, and whether it has.</summary>
  internal Dictionary<string, bool> Thoughts { get; } = [];
  /// <summary>What the rules have refused, not to be tried again.</summary>
  internal HashSet<Attempt> Refused { get; } = [];
  internal Random Rng { get; } = seed is { } number ? new Random(number) : new Random();
}
