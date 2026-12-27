namespace OpenPolytopia.Server;

using System.Diagnostics;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Something that a bot could do.</summary>
internal readonly record struct Attempt {
  private enum Kind : byte { Gift, Capture, Act, Build, Learn, Attack, Move, Train, Talk }

  private Kind What { get; init; }
  private Vector2I At { get; init; }
  private Vector2I To { get; init; }
  private int Which { get; init; }
  private string? Tech { get; init; }

  public static Attempt Gift(Vector2I city, uint choice) => new() { What = Kind.Gift, At = city, Which = (int)choice };
  public static Attempt Capture(Vector2I city) => new() { What = Kind.Capture, At = city };
  public static Attempt Act(Vector2I at, TileActionKind action) => new() { What = Kind.Act, At = at, Which = (int)action };
  public static Attempt Build(Vector2I at, BuildingType type) => new() { What = Kind.Build, At = at, Which = (int)type };
  public static Attempt Learn(string tech) => new() { What = Kind.Learn, Tech = tech };
  public static Attempt Attack(Vector2I from, Vector2I target) => new() { What = Kind.Attack, At = from, To = target };
  public static Attempt Move(Vector2I from, Vector2I to) => new() { What = Kind.Move, At = from, To = to };
  public static Attempt Train(Vector2I city, TroopType type) => new() { What = Kind.Train, At = city, Which = (int)type };
  public static Attempt Talk(int player, DiplomacyAction action) => new() { What = Kind.Talk, To = new(player, 0), Which = (int)action };

  /// <summary>Somebody does it.</summary>
  public Outcome By(GameSession match, int player) => What switch {
    Kind.Gift => Herald.ChooseGift(match, player, At, (uint)Which),
    Kind.Capture => Herald.Capture(match, player, At),
    Kind.Act => Herald.Act(match, player, At, (TileActionKind)Which),
    Kind.Build => Herald.Build(match, player, At, (BuildingType)Which),
    Kind.Learn => Herald.Learn(match, player, Tech!),
    Kind.Attack => Herald.Attack(match, player, At, To),
    Kind.Move => Herald.Move(match, player, At, To),
    Kind.Train => Herald.Train(match, player, At, (TroopType)Which),
    Kind.Talk => Herald.Negotiate(match, player, To.X, (DiplomacyAction)Which),
    _ => throw new UnreachableException()
  };
}
