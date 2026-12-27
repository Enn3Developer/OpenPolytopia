namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Whatever grows or swims on a tile, and the works that somebody has put up between it.</summary>
internal sealed class Nature(BoardRenderer board) : BoardPart(board) {
  /// <summary>What algae carry: the fruit that grows in the land of Cymanti.</summary>
  private const string NECTAR = "fruit/cymanti";

  /// <summary>Places around the unit, or on an empty tile, where trees grow: x, z and size.</summary>
  private static readonly Vector3[] _openGrove = [new(-0.26f, 1.00f, -0.24f), new(0.20f, 1.06f, -0.29f), new(-0.29f, 0.90f, 0.20f), new(0.17f, 0.96f, 0.14f)];

  private static readonly Vector3[] _backGrove = [new(-0.32f, 0.94f, -0.32f), new(0.08f, 1.00f, -0.36f), new(-0.36f, 0.92f, 0.08f), new(0.36f, 0.66f, -0.24f), new(-0.24f, 0.64f, 0.36f)];

  public void BuildField(in Site site) {
    var tile = site.Tile;
    if (Construction.TypeAt(site.State, site.Pos) is { } work && tile.Wonder == Wonder.None) {
      Buildings.BuildWork(site, work, site.BuildingSpot, site.BuildingSize);
      return;
    }

    var resource = tile.GetTileModifier<FieldTileModifier>();
    var spot = site.Occupied ? new Vector3(-0.22f, 0f, -0.22f) : tile.Roads ? new Vector3(-0.20f, 0f, 0.20f) : Vector3.Zero;
    var size = site.Occupied || tile.Roads ? 0.86f : 1.22f;
    switch (resource) {
      case FieldTileModifier.Fruit:
        Placer.Stand(site, "fruit/" + site.Biome, spot, 25f + (Chance(site.Hash, 11) * 40f), size);
        break;
      case FieldTileModifier.Crop when Works.IsUnder(Job.Plant, site):
        var (field, corner, width) = (site, spot, size);
        Placer.LayRising(site, spot, size, () => Placer.Stand(field, "crops/" + field.Biome, corner, (field.Hash % 4) * 90f, width));
        break;
      case FieldTileModifier.Crop:
        Placer.Stand(site, "crops/" + site.Biome, spot, (site.Hash % 4) * 90f, size, shadow: true);
        break;
      default:
        if (!site.Occupied && !tile.Roads && !tile.Ruin && Chance(site.Hash, 12) < 0.62f) {
          spot = new Vector3((Chance(site.Hash, 13) - 0.5f) * 0.36f, 0f, (Chance(site.Hash, 14) - 0.5f) * 0.36f);
          Placer.Stand(site, "ground/" + site.Biome, spot, Chance(site.Hash, 15) * 360f, 1.0f + (Chance(site.Hash, 16) * 0.35f));
        }
        break;
    }
  }

  public void BuildForest(in Site site) {
    var work = Construction.TypeAt(site.State, site.Pos);
    var animal = work == null && site.Tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal;
    var crowded = site.Occupied || work != null || animal || site.Tile.Ruin || site.Tile.Roads;

    var grove = crowded ? _backGrove : _openGrove;
    var count = work != null || site.Tile.Ruin ? 2 : site.Tile.Roads ? 3 : grove.Length;
    if (work != null || !Works.IsUnder(Job.Plant, site)) LayTrees(site, grove, count);
    else {
      var (forest, trees, many) = (site, grove, count);
      Placer.LayRising(site, default, 1f, () => LayTrees(forest, trees, many));
    }

    if (work == BuildingType.LumberHut) Buildings.BuildWork(site, work.Value, site.Occupied ? new Vector3(-0.12f, 0f, -0.12f) : new Vector3(0.09f, 0f, 0.09f), site.Occupied ? 0.70f : 0.90f);
    else if (work is { } building) Buildings.BuildWork(site, building, site.BuildingSpot, site.BuildingSize);
    else if (animal) Placer.Stand(site, "animals/" + site.Biome, site.Occupied ? new Vector3(-0.17f, 0f, -0.12f) : new Vector3(0.13f, 0f, 0.13f), 18f + (Chance(site.Hash, 9) * 54f), site.Occupied ? 0.90f : 1.18f);
  }

  private void LayTrees(in Site site, Vector3[] grove, int count) {
    for (var i = 0; i < count; i++) {
      var (x, size, z) = grove[i];
      var salt = 20 + (i * 5);
      var spot = new Vector3(x + ((Chance(site.Hash, salt) - 0.5f) * 0.07f), 0f, z + ((Chance(site.Hash, salt + 1) - 0.5f) * 0.07f));
      var tree = Chance(site.Hash, salt + 2) < 0.62f ? "_a" : "_b";
      Placer.Stand(site, $"trees/{site.Biome}{tree}", spot, Chance(site.Hash, salt + 3) * 360f, size * (0.92f + (0.18f * Chance(site.Hash, salt + 4))), seed: Chance(site.Hash, salt + 4));
    }
  }

  public void BuildMountain(in Site site) {
    Placer.Put(site, $"mountains/{site.Biome}{(site.Hash / 3 % 2 == 0 ? "_a" : "_b")}", size: 0.95f);
    switch (Construction.TypeAt(site.State, site.Pos)) {
      case BuildingType.Mine:
        Buildings.BuildWork(site, BuildingType.Mine, site.Occupied ? new Vector3(0.24f, 0f, -0.18f) : new Vector3(0.06f, 0f, 0.06f), site.Occupied ? 0.62f : 1.0f);
        break;
      // Everything else stands on the ledge, or behind whoever needs it.
      case { } work:
        Buildings.BuildWork(site, work, site.Occupied ? new Vector3(0.30f, 0f, -0.16f) : new Vector3(0.14f, LEDGE_Y * 0.93f, 0.14f), site.Occupied ? 0.60f : 0.92f);
        break;
      default:
        if (site.Tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore) {
          Placer.Put(site, "ore/" + site.Biome, site.Occupied ? new Vector3(0.35f, 0f, -0.08f) : new Vector3(0.14f, LEDGE_Y * 0.93f, 0.14f), 45f, site.Occupied ? 0.80f : 1.15f);
        }
        break;
    }
  }

  public void BuildSea(in Site site) {
    var tile = site.Tile;
    // A clathrus only lives in the water in the replays of old matches.
    var work = Construction.TypeAt(site.State, site.Pos) ?? (tile.Building == (int)WaterTileBuilding.Clathrus ? BuildingType.Clathrus : null);
    if (work is { } building && tile.Wonder == Wonder.None) {
      Buildings.BuildWork(site, building, site.BuildingSpot, site.BuildingSize);
      return;
    }

    var spot = site.Occupied ? new Vector3(-0.24f, 0f, -0.20f) : Vector3.Zero;
    var size = site.Occupied ? 0.80f : 1.15f;
    if (site.Cover == TileOverlay.Algae && tile is { Roads: false, Ruin: false, Wonder: Wonder.None }) {
      var (place, corner, width) = (site, spot, size);
      Placer.LayRising(site, default, 1f, () => {
        if (Construction.HasNectar(place.State, place.Pos)) Placer.Put(place, NECTAR, corner + new Vector3(0f, ALGAE_Y, 0f), 25f + (Chance(place.Hash, 11) * 40f), width);
        else Placer.Put(place, "buildings/algae", place.BuildingSpot, Chance(place.Hash, 11) * 360f, place.BuildingSize);
      }, isFlat: true);
    }
    if (Construction.HasKelp(tile)) {
      Placer.Put(site, "resources/kelp", spot, Chance(site.Hash, 9) * 360f, size);
      return;
    }
    // Water and ocean number the others in the same way.
    switch (tile.GetTileModifier<WaterTileModifier>()) {
      case WaterTileModifier.Fish: Placer.Put(site, "resources/fish", spot, Chance(site.Hash, 9) * 60f, size); break;
      case WaterTileModifier.Star: Placer.Put(site, "resources/starfish", spot, Chance(site.Hash, 9) * 72f, size); break;
    }
  }
}
