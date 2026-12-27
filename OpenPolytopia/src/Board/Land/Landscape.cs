namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>The board itself: the tray, the tiles and whatever lies on them, and the sea. What stands there is up to others.</summary>
internal sealed class Landscape(BoardRenderer board) : BoardPart(board) {
  public const string ICE = "terrain/ice";
  /// <summary>How far from a tile the pollen gets.</summary>
  private const float POLLEN_HEIGHT = 0.7f;
  private static readonly Color _fogColor = Color.FromHtml("#4A6A80");

  /// <summary>Lays everything again that stays where it is.</summary>
  public void Rebuild(ClientGameState state) {
    Placer.Scenery.Begin();
    var size = state.WorldSize;
    if (size > 0) {
      LayTray(size);
      // The closest tiles come first: what they cover doesn't have to be painted.
      for (var i = size * size; i-- > 0;) {
        // Somebody else is taking care of the ones that are moving.
        if (Board.IsMoving(i)) continue;
        var site = SiteAt(state, state.Grid.IndexToGridPosition(i));
        if (Sight.IsShown(state, site.Pos)) BuildTile(site);
        else LayCover(site);
      }
      Trade.Lay(state);
    }
    Placer.CommitScenery(size);
  }

  private void LayTray(uint worldSize) {
    var span = worldSize * TILE_SIZE;
    var middle = (span - TILE_SIZE) * 0.5f;
    var center = new Vector3(middle, 0f, middle);
    var wood = ModelBatcher.Dye(Colors.White, QuietSeed(0));
    for (var side = 0; side < 4; side++) {
      var turn = new Basis(Vector3.Up, side * Mathf.Pi * 0.5f);
      Placer.Scenery.Add(Models["table/tray_edge"], new Transform3D(turn * Basis.FromScale(new Vector3(span, 1f, 1f)), center + (turn * new Vector3(0f, 0f, span * 0.5f))), wood);
      Placer.Scenery.Add(Models["table/tray_corner"], new Transform3D(turn, center + (turn * new Vector3(span * 0.5f, 0f, span * 0.5f))), wood);
    }
    Board.SetTheTable(worldSize);
  }

  public Site SiteAt(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    // The frost isn't there yet.
    if (Frost.BiomeBefore(state.Grid.GridPositionToIndex(pos)) is { } warm) tile.Biome = warm;
    return new(state, pos, tile, HashTile(pos.X, pos.Y), state.Troops[pos].IsValid()) { IsWet = Sight.IsWet(state, pos), Cover = Sight.CoverAt(state, pos) };
  }

  public void BuildTile(in Site site) {
    var tile = site.Tile;
    LayGround(site);
    if (!IsSea(tile.Kind) && !site.IsWet) LayBeaches(site);
    LayOverlay(site);

    if (Construction.IsLighthouse(tile)) {
      Buildings.BuildLighthouse(site);
    }
    else if (tile.Kind == TileKind.Village) {
      if (TroopMovement.IsRoad(tile)) Roads.LayArms(site, "terrain/way_arm", LAND_TOP_Y, out _);
      Buildings.BuildCity(site);
    }
    else {
      if (tile.Roads) {
        var road = site;
        Placer.LayRising(site, default, 1f, () => Roads.Lay(road), isFlat: true);
      }
      if (tile.Wonder != Wonder.None) Buildings.BuildWork(site, Monuments.BuildingOf(tile.Wonder), site.BuildingSpot, site.BuildingSize);
      if (tile.Ruin) Buildings.BuildRuin(site);
      switch (tile.Kind) {
        case TileKind.Field: Nature.BuildField(site); break;
        case TileKind.Forest: Nature.BuildForest(site); break;
        case TileKind.Mountain: Nature.BuildMountain(site); break;
        default: Nature.BuildSea(site); break;
      }
    }
    // What the microbes are eating bubbles until the end of the turn.
    if (Construction.IsDecaying(tile)) Placer.Put(site, "fx/poisoned", site.BuildingSpot, size: 1.6f, shadow: false, material: Materials.Marker("bubbles"));
    if (tile.Owner > 0) Roads.LayBorder(site);
    // In matches from before 0.5.0 they have to share their corner with whatever is there.
    if (!Construction.IsLighthouse(tile) && Monuments.LighthouseAt(site.State, site.Pos) != 0) Buildings.BuildLighthouse(site);
  }

  /// <summary>The back of a tile that nobody has turned over yet.</summary>
  public void LayCover(in Site site) {
    var hash = site.Hash;
    var shade = ((site.Pos.X + site.Pos.Y) & 1) == 0 ? _fogColor : _fogColor.Darkened(0.05f);
    var place = new Transform3D(new Basis(Vector3.Up, (hash % 4) * Mathf.Pi * 0.5f), TileOrigin(site.Pos) + new Vector3(0f, LAND_TOP_Y, 0f));
    Placer.Lay(Models[FogModel(hash)], place, ModelBatcher.Dye(shade, QuietSeed(hash)), shadow: false, Materials.Ground, isGround: true);
    Smoke.LayOver(site);
    if (!site.State.SensesRuinAt(site.Pos)) return;
    var (around, dye) = (new Transform3D(Basis.Identity, place.Origin), ModelBatcher.Dye(Colors.White, QuietSeed(0)));
    Placer.Lay(Models["fx/pollen"], around, dye, shadow: false, Materials.Pollen, roam: POLLEN_HEIGHT);
    // While the flowers grow or swing, somebody else takes care of them.
    if (Bells.Holds(site.State.Grid.GridPositionToIndex(site.Pos))) return;
    Placer.Lay(Models["fx/bell_light"], around, dye, shadow: false, Materials.Gaps);
    Placer.Lay(Models["terrain/ruin_bells"], around, dye, material: Materials.Bells);
  }

  private static string FogModel(uint hash) => (hash / 7 % 3) switch { 0 => "terrain/fog_a", 1 => "terrain/fog_b", _ => "terrain/fog_c" };

  /// <summary>The tile itself, bare.</summary>
  public void LayGround(in Site site) {
    if (IsSea(site.Tile.Kind)) {
      LaySea(site);
      return;
    }
    var ground = Frost.GroundAt(site);
    if (((site.Pos.X + site.Pos.Y) & 1) == 0) ground = ground.Darkened(0.045f);
    if (site.IsWet) {
      LayFlood(site, ground);
      return;
    }
    var variant = (site.Hash / 5 % 3) switch { 0 => "terrain/land_a", 1 => "terrain/land_b", _ => "terrain/land_c" };
    Placer.Lay(Models[variant], new Transform3D(new Basis(Vector3.Up, (site.Hash % 4) * Mathf.Pi * 0.5f), site.Top), ModelBatcher.Dye(ground, QuietSeed(site.Hash)), shadow: false, Materials.Ground, isGround: true);
  }

  /// <summary>Beaches where the land meets the sea.</summary>
  private void LayBeaches(in Site site) {
    var sand = TechCatalog.BiomeShoreColor(site.Tile.Biome);
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (CARDINALS[i], CARDINALS[(i + 1) % 4]);
      if (Sight.SeaLevel(site.State, site.Pos + dir) is not { } level) continue;
      Placer.Put(site, "terrain/shore", new Vector3(0f, level - site.Top.Y, 0f), i * 90f, tint: sand, seed: QuietSeed(site.Hash), shadow: false, material: Materials.Ground);
      if (Sight.SeaLevel(site.State, site.Pos + side) != null && Sight.SeaLevel(site.State, site.Pos + dir + side) is { } corner) {
        Placer.Put(site, "terrain/shore_corner", new Vector3(0f, corner - site.Top.Y, 0f), i * 90f, tint: sand, seed: QuietSeed(site.Hash), shadow: false, material: Materials.Ground);
      }
    }
  }

  private void LaySea(in Site site) {
    var (coast, shelf, ocean) = (0, 0, site.Tile.Kind == TileKind.Ocean);
    for (var i = 0; i < AROUND.Length; i++) {
      var next = site.Pos + AROUND[i];
      if (!site.State.IsInside(next) || !Sight.IsShown(site.State, next)) continue;
      // Where the land is flooded the water goes on, and it's never deep.
      var kind = Sight.IsWet(site.State, next) ? TileKind.Water : site.State.Grid[next].Kind;
      if (!IsSea(kind)) coast |= 1 << i;
      else if (kind != site.Tile.Kind) shelf |= 1 << i;
    }
    var frozen = site.Cover == TileOverlay.Ice;
    var info = new Color(coast / 255f, ocean ? 1f : 0f, frozen ? 1f : 0f, shelf / 255f);
    Placer.Lay(Models["terrain/water"], new Transform3D(Basis.Identity, site.Top), info, shadow: false, Materials.Water, isGround: true);
  }

  /// <summary>Land below the sea: the same water as next to it, and the ground shines through.</summary>
  private void LayFlood(in Site site, Color ground) {
    var (dry, sea) = (0, 0);
    for (var i = 0; i < AROUND.Length; i++) {
      var next = site.Pos + AROUND[i];
      if (!site.State.IsInside(next) || !Sight.IsShown(site.State, next) || Sight.IsWet(site.State, next)) continue;
      if (IsSea(site.State.Grid[next].Kind)) sea |= 1 << i;
      else dry |= 1 << i;
    }
    Placer.Lay(Models["terrain/water"], new Transform3D(Basis.Identity, site.Top), Shallows(ground, dry, sea, site.Fill), shadow: false, Materials.Flood, isGround: true);
  }

  /// <summary>What <c>flood.gdshader</c> has to know about a tile, packed into the four numbers that there is room for.</summary>
  /// <param name="ground">Color of the land.</param>
  /// <param name="dry">The neighbors that are dry land, one bit for each.</param>
  /// <param name="sea">The ones that are open sea.</param>
  /// <param name="fill">How far the water has closed over it.</param>
  public static Color Shallows(Color ground, int dry, int sea, float fill = 1f) {
    const float most = 0.98f;
    var color = ground.SrgbToLinear();
    return new Color((sea & 7) + Mathf.Min(color.R, most), ((sea >> 3) & 7) + Mathf.Min(color.G, most), (sea >> 6) + Mathf.Min(color.B, most), dry + ((1f - fill) * most));
  }

  private void LayOverlay(in Site site) {
    var overlay = site.Cover;
    var model = overlay switch {
      TileOverlay.Ice => ICE,
      TileOverlay.Algae => "terrain/algae",
      TileOverlay.Spores => "terrain/spores",
      _ => null,
    };
    if (model == null) return;
    var yaw = overlay == TileOverlay.Spores ? 0f : (site.Hash % 4) * 90f;
    if (!Works.IsUnder(Job.Spread, site)) {
      Placer.Put(site, model, yaw: yaw);
      return;
    }
    var (place, way) = (site, yaw);
    Placer.LayRising(site, default, 1f, () => Placer.Put(place, "terrain/algae", yaw: way), isFlat: true);
  }
}
