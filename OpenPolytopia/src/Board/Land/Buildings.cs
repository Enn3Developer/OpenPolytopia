namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Everything that players put up: works, temples, monuments and cities. And what was there before them: ruins, and the lighthouses in the corners.</summary>
internal sealed class Buildings(BoardRenderer board) : BoardPart(board) {
  /// <summary>House lots of a city: x, z and size. Cities fill them in this order while they grow.</summary>
  private static readonly Vector3[] _lots = [new(0.17f, 0.92f, -0.31f), new(-0.31f, 0.92f, 0.17f), new(0.36f, 0.78f, -0.10f), new(-0.10f, 0.78f, 0.36f)];

  /// <summary>How large a parcel is on a tile, compared with the one that somebody finds on their doormat.</summary>
  private const float PARCEL = 0.32f;

  /// <summary>However many have found a lighthouse, it doesn't get any taller than with this many floors: they get lower instead.</summary>
  private const float TALLEST = 4.5f;

  /// <summary>How large it is where it has to share its tile: in matches from before it had one of its own.</summary>
  private const float SQUEEZED = 0.62f, SQUEEZED_CORNER = 0.30f;

  private const float BEAM_LIGHT = 0.55f;

  /// <summary>Puts up a building, with whatever belongs to it and whatever holds it up.</summary>
  public void BuildWork(in Site site, BuildingType type, Vector3 spot, float size) {
    if (Construction.IsAfloat(site.Tile, type)) {
      Placer.Put(site, "terrain/reef", spot, (site.Hash % 5) * 72f, size);
      spot.Y += REEF_Y * size;
    }
    var place = site;
    Placer.LayRising(site, spot, size, () => LayBuilding(place, type, spot, size));
  }

  private void LayBuilding(in Site site, BuildingType type, Vector3 spot, float size) {
    switch (type) {
      case BuildingType.Fungi:
        Placer.Stand(site, $"buildings/fungi_{Math.Clamp(LooksOf(site), 1, 3)}", spot, size: size);
        break;
      case BuildingType.Farm:
        Placer.Stand(site, "buildings/farm");
        foreach (var (x, z) in ((float, float)[])[(0.21f, -0.21f), (-0.21f, 0.21f), (0.21f, 0.21f), (-0.17f, -0.17f)]) {
          if (site.Occupied && x > 0f && z > 0f) continue;
          Placer.Stand(site, "crops/" + site.Biome, new Vector3(x, FARM_Y, z), size: 1.05f, seed: Chance(site.Hash, (int)((x + (3f * z)) * 100f)), shadow: false);
        }
        break;
      case BuildingType.Windmill:
        var mill = ModelLibrary.BuildingFile(type, LooksOf(site));
        Placer.Stand(site, mill, spot, size: size);
        foreach (var (name, hub) in Models[mill].Sockets) {
          if (name.StartsWith("sails", StringComparison.Ordinal)) Placer.Stand(site, ModelLibrary.SailsFor(name, LooksOf(site)), spot + (hub.Origin * size), 45f, size * ModelLibrary.SailSize(hub), material: Materials.Turning);
        }
        break;
      case BuildingType.Mine:
        Placer.Put(site, "buildings/mine", spot, site.Occupied ? 30f : 0f, size);
        break;
      case BuildingType.Port:
        Placer.Put(site, "buildings/port", yaw: PortYaw(site.State, site.Pos));
        break;
      case BuildingType.WaterTemple when site.Tile.Kind == TileKind.Ocean:
        Placer.Stand(site, $"buildings/ocean_temple_{Math.Clamp(LooksOf(site), 1, ModelLibrary.TEMPLE_LEVELS)}", spot, size: size);
        break;
      case BuildingType.Temple or BuildingType.ForestTemple or BuildingType.MountainTemple or BuildingType.WaterTemple or BuildingType.IceTemple:
        Placer.Stand(site, $"{ModelLibrary.BuildingFile(type)}_{Math.Clamp(LooksOf(site), 1, ModelLibrary.TEMPLE_LEVELS)}", spot, size: size);
        break;
      case var _ when Portraits.MonumentFile(type) is { } monument:
        Placer.Stand(site, monument, spot, size: size);
        break;
      default:
        Placer.Stand(site, ModelLibrary.BuildingFile(type, LooksOf(site)), spot, size: size);
        break;
    }
  }

  /// <summary>How large a building looks: until it has let go of its breath, as large as it was before.</summary>
  private int LooksOf(in Site site) => Works.LevelBefore(site) ?? LevelAt(site.State, site.Pos);

  /// <summary>
  /// How large whatever has been built on a tile is: workshops grow with what they have to do, markets with what they sell, temples with the
  /// years, and fungi on their own. 0 for everything that always looks the same.
  /// </summary>
  public static int LevelAt(IMatch match, Vector2I pos) => Construction.TypeAt(match, pos) switch {
    BuildingType.Market or BuildingType.Clathrus or BuildingType.Sanctuary => Math.Max(1, Construction.StarsAt(match, pos)),
    BuildingType.IceBank => ModelLibrary.BankSize(Economy.IceBankLevel((int)match.Grid[pos].GetCustomData<SiteData>().Frozen)),
    _ when Construction.IsTemple(match, pos) => (int)Construction.TempleLevel(match, pos),
    _ => Construction.LevelOf(match, pos),
  };

  public void BuildCity(in Site site) {
    if (site.Tile.City == 0 || site.Tile.GetCustomData<CityData>() is not { Level: > 0 } city) {
      Placer.Put(site, "buildings/village", site.Occupied ? new Vector3(-0.10f, 0f, -0.10f) : default, size: site.Occupied ? 0.80f : 0.96f);
      return;
    }

    var color = site.State.ColorOf((uint)city.Owner);
    var floor = new Vector3(0f, PLAZA_Y, 0f);
    Placer.Put(site, "cities/plaza", tint: color, seed: QuietSeed(site.Hash), shadow: false);
    var hall = Mathf.Min(0.90f + (city.Level * 0.045f), 1.16f);
    var edition = site.State.EditionOf(site.Tile);
    Placer.Put(site, $"cities/{edition.File}_hall", floor + new Vector3(-0.17f, 0f, -0.17f), size: hall, tint: color);
    var houses = Math.Min(city.Level, _lots.Length);
    for (var i = 0; i < houses; i++) {
      var (x, size, z) = _lots[i];
      Placer.Put(site, $"cities/{edition.File}_house", floor + new Vector3(x, 0f, z), size: size, tint: color, seed: Chance(site.Hash, 40 + i));
    }

    if (city.Wall) Placer.Put(site, "cities/wall", tint: color);
    if (city.Capital) RaiseCrest(site, floor + Crests.BESIDE_THE_HALL, site.State.KitOf((uint)city.Owner), color);
    // Rewards take the front corners, next to the piece that guards the city.
    if (city.Forge) Placer.Put(site, "cities/workshop", floor + new Vector3(-0.32f, 0f, 0.37f), size: 0.72f, tint: color);
    if (city.Parks > 0) Placer.Put(site, "cities/park", floor + new Vector3(0.37f, 0f, -0.32f), size: 0.72f, tint: color);
    if (city.Capital && VisitingEmbassy(site.State, (uint)city.Owner) is { } guest) {
      Placer.Put(site, "buildings/embassy", floor + new Vector3(0.36f, 0f, 0.36f), size: 0.72f, tint: guest);
    }
    Smoke.LayOver(site);
  }

  /// <summary>Over every capital there is the coat of arms of whoever rules there.</summary>
  private void RaiseCrest(in Site site, Vector3 spot, Kit kit, Color color) {
    const string pole = "cities/capital_pole";
    Placer.Put(site, pole, spot, tint: color);
    var place = new Transform3D(Basis.Identity, site.Top + spot) * Crests.On(Models[pole].Sockets["crest"]);
    var wood = Models.SceneryOf(Crests.StandOf(kit));
    foreach (var (model, paint) in Crests.PartsOf(kit, color)) Placer.Lay(Models[model], place, ModelBatcher.Dye(paint, QuietSeed(site.Hash)), material: wood);
  }

  /// <summary>Color of the first player who has an embassy with the owner of a capital.</summary>
  private static Color? VisitingEmbassy(ClientGameState state, uint ownerId) {
    if (state.GetPlayer(ownerId)?.Embassies is { Count: > 0 } own) return state.ColorOf(own[0]);
    foreach (var player in state.Players) {
      if (player.PlayerId != ownerId && player.Embassies != null && player.Embassies.Contains(ownerId)) return state.ColorOf(player.PlayerId);
    }
    return null;
  }

  /// <summary>In the mountains a ruin lies on the ledge in front of the rock, or beside it when a piece needs the ledge.</summary>
  public void BuildRuin(in Site site) {
    var yaw = Chance(site.Hash, 1) < 0.5f ? 0f : 90f;
    if (Construction.IsParcel(site.State, site.Pos)) {
      Placer.Stand(site, "table/delivery", site.BuildingSpot, 20f + (Chance(site.Hash, 2) * 50f), site.BuildingSize * PARCEL);
      return;
    }
    if (site.Tile.Kind != TileKind.Mountain) Placer.Stand(site, "buildings/ruin", site.BuildingSpot, yaw, site.BuildingSize);
    else if (site.Occupied) Placer.Put(site, "buildings/ruin", new Vector3(0.31f, 0.01f, -0.17f), 0f, 0.44f);
    else Placer.Put(site, "buildings/ruin", new Vector3(0.15f, LEDGE_Y * 0.93f, 0.15f), 0f, 0.74f);
  }

  /// <summary>
  /// A lighthouse, with a floor in the color of everybody who has found it. It has a tile of its own; in old matches it keeps to the corner
  /// of the map, next to whatever else is there.
  /// </summary>
  public void BuildLighthouse(in Site site) {
    var bit = Monuments.LighthouseAt(site.State, site.Pos);
    var state = site.State;
    var finders = state.Players.Where(player => (player.Lighthouses & bit) != 0).Select(player => state.ColorOf(player.PlayerId)).ToList();
    var (foot, size) = (new Vector3(0f, site.Rise, 0f), 1f);
    if (Construction.IsLighthouse(site.Tile)) {
      var ground = IsSea(site.Tile.Kind) ? "terrain/lighthouse_rock" : "terrain/lighthouse_green";
      Placer.Stand(site, ground, foot);
      foot += Models[ground].Sockets["tower"].Origin;
      if (site.IsWet) foot.Y -= WADE;
    }
    else {
      size = SQUEEZED;
      foot += new Vector3(site.Pos.X == 0 ? -SQUEEZED_CORNER : SQUEEZED_CORNER, 0f, site.Pos.Y == 0 ? -SQUEEZED_CORNER : SQUEEZED_CORNER);
    }
    var place = site;
    Placer.LayRising(site, foot, size, () => LayTower(place, foot, size, finders));
  }

  private void LayTower(in Site site, Vector3 foot, float size, List<Color> finders) {
    Placer.Put(site, "buildings/lighthouse_foot", foot, size: size, tint: UiTheme.Cream);
    foot += Models["buildings/lighthouse_foot"].Sockets["next"].Origin * size;
    var (floor, tall) = (Models["buildings/lighthouse_floor"], Mathf.Min(1f, TALLEST / Mathf.Max(1, finders.Count)));
    foreach (var color in finders) {
      Placer.Lay(floor, new Transform3D(Basis.FromScale(new Vector3(size, size * tall, size)), site.Top + foot), ModelBatcher.Dye(color, QuietSeed(site.Hash)));
      foot += floor.Sockets["next"].Origin * size * tall;
    }
    Placer.Put(site, "buildings/lighthouse_top", foot, size: size, tint: UiTheme.Cream);
    if (!RoomLight.IsDark) return;
    // Each of them has a turn of its own.
    var yaw = 90f * System.Numerics.BitOperations.TrailingZeroCount(Monuments.LighthouseAt(site.State, site.Pos));
    Placer.Put(site, "fx/lighthouse_beam", foot + (Models["buildings/lighthouse_top"].Sockets["beam"].Origin * size), yaw, size, shadow: false, material: Materials.Beam);
  }

  private bool _lampsAreLit;

  /// <summary>When it gets dark the lamps are lit, and the light gets stronger little by little. After that the light in the room can turn as it likes.</summary>
  public void LightTheLamps() {
    if (_lampsAreLit == RoomLight.IsDark) return;
    _lampsAreLit = RoomLight.IsDark;
    if (!_lampsAreLit) return;
    var beam = Materials.Beam;
    Board.CreateTween().TweenMethod(Callable.From<float>(light => beam.Set("shader_parameter/strength", light)), 0f, BEAM_LIGHT, 1.6f);
  }
}
