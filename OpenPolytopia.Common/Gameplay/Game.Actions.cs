namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Everything that people do on a tile besides moving, fighting and building.</summary>
public partial class Game {
  public GameActionResult PerformTileAction(int playerId, Vector2I position, TileActionKind action) =>
    PerformTileAction(playerId, position, action, out _);

  /// <summary>Takes an action on a tile; <paramref name="detail"/> says what was in a ruin.</summary>
  public GameActionResult PerformTileAction(int playerId, Vector2I position, TileActionKind action, out uint detail) {
    detail = 0;
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    var check = TileActions.Check(this, playerId, position, action);
    if (check != GameActionResult.Ok) return check;

    player.Stars -= (int)TileActions.CostOf(this, action);
    switch (action) {
      case TileActionKind.Disband:
        player.Stars += (int)TileActions.RefundOf(this, position);
        Board.Remove(position);
        break;
      case TileActionKind.GrowForest:
        Grid.ModifyTile(position, (ref Tile t) => t.Kind = TileKind.Forest);
        break;
      case TileActionKind.ClearForest:
        Grid.ModifyTile(position, (ref Tile t) => t.Kind = TileKind.Field);
        player.Stars++;
        break;
      case TileActionKind.BurnForest:
        Grid.ModifyTile(position, (ref Tile t) => {
          t.Kind = TileKind.Field;
          t.Modifier = (int)FieldTileModifier.Crop;
        });
        break;
      case TileActionKind.EnchantAnimal:
        EnchantAnimal(player, position);
        break;
      case TileActionKind.DestroyBuilding:
        if (Grid[position].Ruin) Grid.ModifyTile(position, (ref Tile t) => t.Ruin = false);
        else DestroyBuilding(position);
        break;
      case TileActionKind.Decompose:
        ModifySite(position, (ref SiteData site) => site.IsDecaying = true);
        break;
      case TileActionKind.Fertilize:
        Grid.ModifyTile(position, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
        break;
      case TileActionKind.Flood:
        Flood(position);
        SpendTurn(position);
        break;
      case TileActionKind.Drain:
        Board.SetOverlay(position, TileOverlay.None);
        if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Carry)) {
          Disembark(player, position);
          RevealAround(player, position, VisionRadiusAt(position, Troops[position].Type));
        }
        SpendTurn(position);
        break;
      case TileActionKind.Disembark:
        Disembark(player, position);
        RevealAround(player, position, VisionRadiusAt(position, Troops[position].Type));
        break;
      case TileActionKind.BreakIce:
        BreakIceAround(position);
        SpendTurn(position);
        break;
      case TileActionKind.Explode:
        Explode(player, position);
        break;
      case TileActionKind.Recover:
        Rest(position);
        SpendTurn(position);
        break;
      case TileActionKind.Promote:
        Promote(position);
        break;
      case TileActionKind.HealOthers:
        HealAround(position);
        SpendTurn(position);
        break;
      case TileActionKind.Swarm:
        foreach (var neighbor in this.NeighborsOf(position)) {
          if (TileActions.IsComrade(this, position, neighbor)) Board.AddTroopStatus(neighbor, TroopStatusFlags.Boosted);
        }
        SpendTurn(position);
        break;
      case TileActionKind.FreezeArea:
        FreezeAround(player, position);
        SpendTurn(position);
        break;
      case TileActionKind.ExamineRuin:
        detail = (uint)ExamineRuin(player, position);
        break;
      case TileActionKind.HarvestStarfish:
        Grid.ModifyTile(position, (ref Tile t) => t.Modifier = 0);
        player.Stars += (int)TileActions.STARFISH_STARS;
        SpendTurn(position);
        break;
      case TileActionKind.UpgradeScout:
      case TileActionKind.UpgradeRammer:
      case TileActionKind.UpgradeBomber:
        var ship = TileActions.UpgradeOf(action);
        Troops.ModifyTroop(position, (ref TroopData data) => data.Type = ship);
        RevealAround(player, position, VisionRadiusAt(position, ship));
        break;
      default:
        return GameActionResult.InvalidParameters;
    }
    Settle();
    return GameActionResult.Ok;
  }

  private void EnchantAnimal(PlayerState player, Vector2I position) {
    PushAside(position, player);
    Grid.ModifyTile(position, (ref Tile t) => t.Modifier = 0);
    SpawnSpent(player, position, TroopType.Polytaur);
  }
}
