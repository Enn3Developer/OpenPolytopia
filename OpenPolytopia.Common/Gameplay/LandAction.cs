namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Something that people do to their land, without sending a unit there.</summary>
/// <param name="Tech">What they have to know for it.</param>
/// <param name="Cost">What it costs.</param>
/// <param name="IsFor">Whether a tribe does this at all.</param>
/// <param name="Suits">Whether there is something to do on a tile, with whatever lies on top of it.</param>
internal sealed record LandAction(string Tech, uint Cost, Func<TribeType, bool> IsFor, Func<Tile, TileOverlay, bool> Suits) {
  private static readonly Dictionary<TileActionKind, LandAction> _all = new() {
    [TileActionKind.GrowForest] = new(TechIds.SPIRITUALISM, 5, _ => true,
      (tile, _) => IsBare(tile) && tile is { Kind: TileKind.Field, Modifier: 0 }),
    [TileActionKind.ClearForest] = new(TechIds.FORESTRY, 0, tribe => !tribe.FeelsMagic(),
      (tile, _) => IsBare(tile) && tile is { Kind: TileKind.Forest, Modifier: 0 }),
    [TileActionKind.EnchantAnimal] = new(TechIds.HUNTING, 3, tribe => tribe.FeelsMagic(),
      (tile, _) => IsBare(tile) && tile is { Kind: TileKind.Forest, Modifier: (int)ForestTileModifier.Animal }),
    [TileActionKind.BurnForest] = new(TechIds.CONSTRUCTION, 3,
      tribe => !tribe.FeelsMagic() && !tribe.LivesInWater() && !tribe.GrowsFungi(),
      (tile, _) => IsBare(tile) && tile.Kind == TileKind.Forest),
    [TileActionKind.Fertilize] = new(TechIds.CONSTRUCTION, 3, tribe => tribe.LivesInWater(),
      (tile, overlay) => IsBare(tile) && tile is { Kind: TileKind.Field, Modifier: 0 } && overlay == TileOverlay.Flooded),
    [TileActionKind.Decompose] = new(TechIds.CONSTRUCTION, 0, tribe => tribe.GrowsFungi(), (tile, _) => CanGo(tile)),
    [TileActionKind.DestroyBuilding] = new(TechIds.CHIVALRY, 0, tribe => !tribe.GrowsFungi(), (tile, _) => CanGo(tile)),
  };

  /// <summary>Null for everything that is up to a unit.</summary>
  public static LandAction? Of(TileActionKind kind) => _all.GetValueOrDefault(kind);

  /// <summary>Whether a player can do it to a tile, and if not, why.</summary>
  public GameActionResult Check(IMatch match, int player, Vector2I at) {
    if (!IsFor(match.TribeOf(player)) || !match.Unlocks(player, Tech)) return GameActionResult.TechLocked;
    if (match.Grid[at].Owner != player) return GameActionResult.TileNotOwned;
    if (match.IsHeldByEnemy(player, at)) return GameActionResult.TileOccupied;
    return Suits(match.Grid[at], match.GetOverlay(at)) ? GameActionResult.Ok : GameActionResult.WrongTile;
  }

  private static bool IsBare(Tile tile) => tile is { Building: 0, Wonder: Wonder.None, Ruin: false };

  /// <summary>Whoever destroys something may just as well do it with a ruin that is in the way.</summary>
  private static bool CanGo(Tile tile) =>
    (tile.Building != 0 || tile.Ruin) && tile is { Wonder: Wonder.None, Kind: not TileKind.Village } &&
    !Construction.IsDecaying(tile) && !Construction.IsLighthouse(tile);
}
