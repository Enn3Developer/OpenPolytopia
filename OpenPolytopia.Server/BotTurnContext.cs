namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What a bot keeps in mind from one step to the next, as long as its turn lasts.</summary>
public sealed class BotTurnContext {
  public const int MAX_ACTIONS_PER_TURN = 64;

  public int ActionsTaken { get; set; }
  public bool CheckedEasyBuildSkip;
  public bool SkipBuild;
  public bool CheckedEasyTechSkip;
  public bool SkipTech;
  /// <summary>What the bot could have thought of this turn, and whether it has.</summary>
  internal Dictionary<string, bool> Thoughts { get; } = [];
  /// <summary>What the rules have refused, not to be tried again.</summary>
  internal HashSet<Attempt> Refused { get; } = [];
  public Random Rng { get; }

  public BotTurnContext(int? seed = null) => Rng = seed.HasValue ? new Random(seed.Value) : new Random();
}

/// <summary>Something that a bot has tried to do.</summary>
internal readonly record struct Attempt {
  private enum Kind : byte { Reward, Capture, Act, Build, Learn, Attack, Move, Train, Talk }

  private Kind What { get; init; }
  private Vector2I At { get; init; }
  private Vector2I To { get; init; }
  private int Which { get; init; }
  private string? Tech { get; init; }

  public static Attempt Reward(Vector2I city, int level) => new() { What = Kind.Reward, At = city, Which = level };
  public static Attempt Capture(Vector2I city) => new() { What = Kind.Capture, At = city };
  public static Attempt Act(Vector2I at, TileActionKind action) => new() { What = Kind.Act, At = at, Which = (int)action };
  public static Attempt Build(Vector2I at, BuildingType type) => new() { What = Kind.Build, At = at, Which = (int)type };
  public static Attempt Learn(string tech) => new() { What = Kind.Learn, Tech = tech };
  public static Attempt Attack(Vector2I from, Vector2I target) => new() { What = Kind.Attack, At = from, To = target };
  public static Attempt Move(Vector2I from, Vector2I to) => new() { What = Kind.Move, At = from, To = to };
  public static Attempt Train(Vector2I city, TroopType type) => new() { What = Kind.Train, At = city, Which = (int)type };
  public static Attempt Talk(int player, DiplomacyAction action) => new() { What = Kind.Talk, At = new(player, 0), Which = (int)action };
}
