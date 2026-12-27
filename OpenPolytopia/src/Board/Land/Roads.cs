namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>What runs from one tile to the next: roads and bridges, and the borders of a territory.</summary>
internal sealed class Roads(BoardRenderer board) : BoardPart(board) {
  /// <summary>Roads run into other roads, cities and piers; the square of a city only opens towards real roads.</summary>
  private static bool RunsInto(Tile from, Tile to) => to.Roads || (from.Kind != TileKind.Village && (TroopMovement.IsRoad(to) || Construction.IsPort(to)));

  public void Lay(in Site site) {
    var kind = IsSea(site.Tile.Kind) ? "terrain/way_bridge" : "terrain/way_arm";
    var arms = LayArms(site, kind, TileTopY(site.Tile.Kind), out var isPaved);
    var finish = isPaved ? "_paved" : "";
    var spot = new Vector3(0f, site.Rise, 0f);
    if (IsSea(site.Tile.Kind)) Placer.Put(site, "terrain/way_bridge_hub" + finish, spot, (site.Hash % 6) * 60f, seed: QuietSeed(site.Hash), tint: GroundOf(site));
    else Placer.Put(site, "terrain/way_hub" + finish, spot, isPaved ? 0f : (site.Hash % 6) * 60f, seed: QuietSeed(site.Hash), tint: GroundOf(site), shadow: false);
    if (arms > 0) return;
    // One that leads nowhere yet still looks like a road, and a bridge like a bridge.
    if (IsSea(site.Tile.Kind)) {
      var across = site.Tile.GetCustomData<BridgeData>().Direction == BridgeDirection.Horizontal ? 90f : 0f;
      foreach (var yaw in (float[])[across, across + 180f]) Placer.Put(site, kind, spot, yaw, seed: QuietSeed(site.Hash));
    }
    else {
      foreach (var yaw in (float[])[45f, 225f]) Placer.Put(site, "terrain/way_end", spot, yaw, seed: QuietSeed(site.Hash), tint: GroundOf(site), shadow: false);
    }
  }

  public int LayArms(in Site site, string kind, float level, out bool isPaved) {
    (var arms, isPaved) = (0, false);
    foreach (var dir in AROUND) {
      var next = site.Pos + dir;
      // Nobody gets on a bridge from the side.
      if (!site.State.IsInside(next) || !Sight.IsShown(site.State, next) || !RunsInto(site.Tile, site.State.Grid[next]) || !TroopMovement.FollowsBridges(site.Tile, site.State.Grid[next], dir)) continue;
      var (diagonal, trades) = (dir.X != 0 && dir.Y != 0, site.State.IsHighway(site.Pos, next));
      var model = $"{kind}{(diagonal ? "_diagonal" : "")}{(trades ? "_paved" : "")}";
      Placer.Put(site, model, new Vector3(0f, level - site.Top.Y, 0f), Mathf.RadToDeg(YawTowards(dir)), seed: QuietSeed(site.Hash + (uint)arms), tint: GroundOf(site), shadow: kind == "terrain/way_bridge");
      isPaved |= trades;
      arms++;
    }
    return arms;
  }

  /// <summary>The color of the ground: the grass at the side of a road is trodden down, but it's still the same grass.</summary>
  private static Color GroundOf(in Site site) {
    var ground = TechCatalog.BiomeGroundColor(site.Tile.Biome);
    return ((site.Pos.X + site.Pos.Y) & 1) == 0 ? ground.Darkened(0.045f) : ground;
  }

  /// <summary>
  /// Whether the land ends on that side, as far as anybody has seen. It ends where the unknown begins, too: a border with a gap in it
  /// says nothing.
  /// </summary>
  private bool IsForeign(in Site site, Vector2I dir) {
    var next = site.Pos + dir;
    return !site.State.IsInside(next) || !Sight.IsShown(site.State, next) || site.State.Grid[next].Owner != site.Tile.Owner;
  }

  public void LayBorder(in Site site) {
    // Nobody anchors buoys in the ice: there are rails on it, as on land.
    var (frozen, sea) = (site.Cover == TileOverlay.Ice, IsSea(site.Tile.Kind) || site.IsWet);
    var (rail, post) = sea && !frozen ? ("terrain/border_buoys", "terrain/border_buoy") : ("terrain/border", "terrain/border_post");
    var (rise, seed) = (new Vector3(0f, site.Rise, 0f), QuietSeed(0));
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (CARDINALS[i], CARDINALS[(i + 1) % 4]);
      var (edge, next) = (IsForeign(site, dir), IsForeign(site, side));
      if (edge) Placer.Put(site, rail, rise, i * 90f, seed: seed, shadow: false);
      // Posts stand on every corner of the territory, outer and inner ones.
      if ((edge && next) || (!edge && !next && IsForeign(site, dir + side)))
        Placer.Put(site, post, rise + new Vector3((dir.X + side.X) * RAIL, 0f, (dir.Y + side.Y) * RAIL), seed: seed, shadow: false);
    }
  }
}
