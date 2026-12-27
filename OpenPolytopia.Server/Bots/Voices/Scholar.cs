namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that knows what is worth learning.</summary>
internal static class Scholar {
  /// <summary>What an army likes to know, the best things first.</summary>
  private static readonly string[] _forTheArmy = [
    TechIds.RIDING, TechIds.ARCHERY, TechIds.SMITHERY, TechIds.CHIVALRY, TechIds.STRATEGY, TechIds.MATHEMATICS, TechIds.RAMMING, TechIds.NAVIGATION,
    TechIds.AQUATISM, TechIds.SAILING, TechIds.PHILOSOPHY, TechIds.TRADE, TechIds.DIPLOMACY, TechIds.CONSTRUCTION, TechIds.CLIMBING
  ];

  public static Outcome? Learn(BotTurn turn) {
    if (turn.Forgets("learning")) return null;
    var (tree, cities) = (turn.Bot.TechTree, turn.Game.OwnedCities(turn.Id));
    var land = new Land(turn);
    var (best, most) = (default(string), double.NegativeInfinity);
    foreach (var branch in Enum.GetValues<BranchType>()) {
      foreach (var node in tree[branch].Nodes) {
        if (!tree.CanResearch(node.Id) || turn.HasFailed(Attempt.Learn(node.Id))) continue;
        if (tree.ComputeCost(node.Id, cities) is not { } cost || cost > (uint)turn.Bot.Stars) continue;
        // A tribe's own technologies are worth what they stand in for, and what only they give.
        var worth = WorthOf(turn, land, tree.Definition.OriginalOf(node.Id)) + (1.0 / Math.Max(1.0, cost));
        if (worth > most) (best, most) = (node.Id, worth);
      }
    }
    return best != null ? turn.Do(Attempt.Learn(best)) : null;
  }

  private static double WorthOf(BotTurn turn, Land land, string tech) {
    var (tribe, thrift) = (turn.Bot.Tribe, turn.Nature.Thrift);
    var worth = tech switch {
      TechIds.ORGANIZATION => land.Fruit * 4.0 * thrift,
      TechIds.HUNTING => land.Animals * 4.0 * thrift,
      TechIds.FISHING => (land.Fish * 4.0 * thrift) + (land.Water > 0 ? 1.0 : 0.0),
      TechIds.FARMING => land.Crops * 4.5 * thrift,
      TechIds.MINING => land.Ore * 4.5 * thrift,
      TechIds.FORESTRY => land.Forest * 2.2 * thrift,
      TechIds.RAMMING when tribe.BringsFrost() => land.Fish * 4.0 * thrift,
      TechIds.RAMMING => 1.5 + (land.Kelp * 4.5 * thrift),
      TechIds.CONSTRUCTION when tribe.GrowsFungi() => land.Fungi * 2.5 * thrift,
      TechIds.TRADE when tribe.BringsFrost() => Economy.IceBankStars(turn.Game) * 1.5 * thrift,
      TechIds.AQUATISM when tribe.BringsFrost() => land.Water * 0.5,
      TechIds.ROADS when tribe.LivesInWater() => 5.0,
      TechIds.DIPLOMACY => turn.Nature.Trust * 6.0,
      TechIds.SAILING => land.Water > 0 ? 3.0 + (land.Water * 0.5) : 0.5,
      TechIds.CLIMBING => land.Mountains > 0 ? 3.5 : 1.0,
      TechIds.PHILOSOPHY => turn.Game.OwnedCities(turn.Id) * 1.2,
      _ => 1.5
    };
    var place = Array.IndexOf(_forTheArmy, tech);
    return place < 0 ? worth : worth + ((20 - place) * 0.25 * turn.Nature.Drill);
  }

  /// <summary>What the land of a bot still has to offer. Mountains count wherever they are: one can climb all of them.</summary>
  private sealed class Land {
    public int Fruit { get; }
    public int Crops { get; }
    public int Animals { get; }
    public int Fish { get; }
    public int Kelp { get; }
    public int Ore { get; }
    public int Fungi { get; }
    public int Forest { get; }
    public int Water { get; }
    public int Mountains { get; }

    public Land(BotTurn turn) {
      foreach (var index in turn.Visible) {
        var tile = turn.Game.Grid[index];
        if (tile.Kind == TileKind.Mountain) Mountains++;
        if (tile.Owner != turn.Id) continue;
        var at = turn.Game.Grid.IndexToGridPosition(index);
        if (tile.Building != 0) {
          if (Construction.TypeAt(turn.Game, at) == BuildingType.Fungi) Fungi++;
          continue;
        }
        if (Construction.HasNectar(turn.Game, at)) Fruit++;
        if (tile.Kind == TileKind.Forest) Forest++;
        if (tile.Kind == TileKind.Water) Water++;
        switch (tile.Kind, tile.Modifier) {
          case (TileKind.Field, (int)FieldTileModifier.Fruit): Fruit++; break;
          case (TileKind.Field, (int)FieldTileModifier.Crop): Crops++; break;
          case (TileKind.Forest, (int)ForestTileModifier.Animal): Animals++; break;
          case (TileKind.Water, (int)WaterTileModifier.Fish): Fish++; break;
          case (TileKind.Ocean, (int)OceanTileModifier.Kelp): Kelp++; break;
          case (TileKind.Mountain, (int)MountainTileModifier.Ore): Ore++; break;
          default: break;
        }
      }
    }
  }
}
