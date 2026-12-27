namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What happens to the land: ice, water and algae, and everything that grows on it or rots.</summary>
public partial class Game {
  /// <summary>Wherever Aquarion are at home the land is under water, except for the mountains and the cities.</summary>
  private void PrepareLand() {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (Grid[index] is { Kind: TileKind.Field or TileKind.Forest } tile && tile.Biome.LivesInWater())
        Board.SetOverlay(Grid.IndexToGridPosition(index), TileOverlay.Flooded);
    }
  }

  /// <summary>Temples gather followers, fungi spread and sanctuaries call animals out of the woods.</summary>
  private void GrowLand(PlayerState player) {
    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var tile = Grid[index];
      if (tile.Owner != player.Id || tile.Building == 0 || Board.GetBuiltTurn(index) == 0 || Turn <= Board.GetBuiltTurn(index))
        continue;
      var age = Turn - Board.GetBuiltTurn(index);
      var position = Grid.IndexToGridPosition(index);
      switch (Construction.TypeAt(this, position)) {
        case BuildingType.Sanctuary when age % Construction.SANCTUARY_PERIOD == 0:
          CallAnimal(position);
          break;
        case BuildingType.Fungi when Construction.FungiLevel(this, position) is var level && level < Construction.MaxFungiLevel(this, player.Id):
          ModifySite(position, (ref SiteData site) => site.Level = level + 1);
          AddPopulation((uint)tile.City, 1);
          break;
      }
    }
  }

  /// <summary>What was left to the microbes is gone in the morning, and everything it was made of can be used again.</summary>
  private void ClearDecay(PlayerState player) {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (Grid[index].Owner != player.Id || !Construction.IsDecaying(Grid[index])) continue;
      var position = Grid.IndexToGridPosition(index);
      if (Construction.TypeAt(this, position) is { } type) {
        player.Stars += (int)(Buildings[type]?.Cost ?? 0);
        DestroyBuilding(position);
      }
      Grid.ModifyTile(position, (ref Tile t) => t.Ruin = false);
      ModifySite(position, (ref SiteData site) => site.IsDecaying = false);
    }
  }

  private void CallAnimal(Vector2I sanctuary) {
    var forests = this.NeighborsOf(sanctuary)
      .Where(p => Grid[p] is { Kind: TileKind.Forest, Building: 0, Modifier: 0, Ruin: false })
      .ToList();
    if (forests.Count == 0) return;
    Grid.ModifyTile(forests[Random.Next(forests.Count)], (ref Tile t) => t.Modifier = (int)ForestTileModifier.Animal);
  }

  /// <summary>Every ice bank writes down how much is frozen: it earns on that, wherever it is.</summary>
  private void KeepBooks() {
    uint? frozen = null;
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (!Construction.IsIceBank(Grid[index])) continue;
      frozen ??= (uint)Construction.CountFrozen(this);
      ModifySite(Grid.IndexToGridPosition(index), (ref SiteData site) => site.Frozen = frozen.Value);
    }
  }

  /// <summary>
  /// What was a farm goes on as fungi. They are as tall as the people that the farm has already brought: those don't come twice.
  /// </summary>
  internal void TakeOverFarm(uint index) {
    if (Grid[index] is not { Kind: TileKind.Field, Building: (int)FieldTileBuilding.Farm } tile || tile.GetCustomData<SiteData>() is not { Level: 0 } site) return;
    site.Level = Buildings[BuildingType.Farm]?.Population ?? 1;
    Grid.ModifyTile(index, (ref Tile t) => t.SetCustomData(site));
  }

  /// <summary>Changes what is written on a tile that isn't a city.</summary>
  private void ModifySite(Vector2I position, ActionRef<SiteData> change) => Grid.ModifyTile(position, (ref Tile tile) => {
    var site = tile.GetCustomData<SiteData>();
    change(ref site);
    tile.SetCustomData(site);
  });

  // Ice, water and algae -------------------------------------------------------------------------------------------------

  /// <summary>Ice, water and algae that some units bring along wherever they go.</summary>
  private void ShapeSurroundings(PlayerState player, Vector2I position) {
    var skills = Troops[Troops[position].Type].Skills;
    if (skills.HasSkill(Skill.AutoFreeze)) FreezeAround(player, position);
    if (skills.HasSkill(Skill.AutoFlood)) Flood(position);
    if (skills.HasSkill(Skill.Algae)) GrowAlgae(position);
  }

  /// <summary>
  /// Freezes a tile and whatever is around it: water, land and enemies. On land the cold stops at the borders of an enemy. Whoever does
  /// this to somebody hasn't been peaceful, so it only happens to those who could be attacked just as well.
  /// </summary>
  private void FreezeAround(PlayerState player, Vector2I center) {
    foreach (var tile in this.NeighborsOf(center).Append(center)) {
      if (Grid[tile].Owner == 0 || this.AreFriends(player.Id, Grid[tile].Owner)) Freeze(tile, player.Tribe);
      else FreezeWater(tile);
    }
    var victims = EnemiesAround(player.Id, center);
    foreach (var victim in victims) Board.AddTroopStatus(victim, TroopStatusFlags.Frozen);
    if (victims.Count > 0) BreakPeacefulStreak(player);
  }

  /// <summary>
  /// Puts a tile under a spell of Polaris: water turns to ice, and land into that of whoever they work for, nearly always themselves.
  /// Whatever is there stays as it is, and nobody rebuilds the houses of a city.
  /// </summary>
  internal void Freeze(Vector2I position, TribeType tribe) {
    FreezeWater(position);
    if (TroopMovement.IsGround(Grid[position]) && this.CityAt(position) is not { Owner: > 0 }) Grid.ModifyTile(position, (ref Tile t) => t.Biome = tribe);
  }

  private void FreezeWater(Vector2I position) {
    if (!TroopMovement.IsWater(Grid[position])) return;
    if (Construction.HasNectar(this, position)) ModifySite(position, (ref SiteData site) => site.HasNectar = false);
    Board.SetOverlay(position, TileOverlay.Ice);
  }

  private void BreakIceAround(Vector2I unit) {
    foreach (var ice in TileActions.IceAround(this, unit).ToList()) {
      Board.SetOverlay(ice, TileOverlay.None);
      // Whatever stood on the ice goes down with it.
      if (Construction.TypeAt(this, ice) is BuildingType.Outpost or BuildingType.IceBank or BuildingType.IceTemple) DestroyBuilding(ice);
    }
  }

  /// <summary>Lets the water in. A road at the bottom of a lake is of no use to anybody.</summary>
  private void Flood(Vector2I position) {
    if (!Combat.CanFlood(this, position)) return;
    Board.SetOverlay(position, TileOverlay.Flooded);
    Grid.ModifyTile(position, (ref Tile t) => t.Roads = false);
  }

  /// <summary>Algae cover a piece of water, with a fruit on top if nothing has been built there.</summary>
  private void GrowAlgae(Vector2I position) {
    if (!TroopMovement.IsWater(Grid[position]) || GetOverlay(position) != TileOverlay.None) return;
    Board.SetOverlay(position, TileOverlay.Algae);
    if (Grid[position] is { Building: 0, Wonder: Wonder.None, Ruin: false })
      ModifySite(position, (ref SiteData site) => site.HasNectar = true);
  }

  /// <summary>Something grows out of whatever died poisoned: algae in the water, spores on land.</summary>
  private void Rot(Vector2I position) {
    if (TroopMovement.IsWater(Grid[position])) GrowAlgae(position);
    else if (Grid[position].Kind != TileKind.Village && GetOverlay(position) == TileOverlay.None)
      Board.SetOverlay(position, TileOverlay.Spores);
  }
}
