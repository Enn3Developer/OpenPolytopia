namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// Which file has the model of what: <c>units/ice_archer</c>, <c>buildings/forge_3</c>… They are called like the things in the rules, so that a new unit
/// needs nothing but a file with the right name.
/// </summary>
public static class ModelFiles {
  public const string ROOT = "res://assets/models/";
  private const string UNITS = "units/", BUILDINGS = "buildings/";
  /// <summary>From this level on a mill has large sails of its own, and not only the same ones blown up.</summary>
  private const int BIG_MILL = 5;

  private static readonly Dictionary<TroopType, string> _units = Named<TroopType>(UNITS);
  private static readonly Dictionary<BuildingType, string> _buildings = Named<BuildingType>(BUILDINGS);
  private static readonly Dictionary<TribeType, string> _tribes = Enum.GetValues<TribeType>().ToDictionary(tribe => tribe, tribe => tribe.ToString().ToLowerInvariant());
  /// <summary>Which bodies a special edition has of its own: asked once for each.</summary>
  private static readonly Dictionary<(string Body, TribeType Tribe), string> _ownBodies = [];

  private static Dictionary<TKind, string> Named<TKind>(string folder) where TKind : struct, Enum =>
    Enum.GetValues<TKind>().ToDictionary(kind => kind, kind => folder + kind.ToString().ToSnakeCase());

  /// <summary>File name used by everything that comes in one version per tribe.</summary>
  public static string OfTribe(TribeType tribe) => _tribes.GetValueOrDefault(tribe, "imperius");

  public static string HeadOf(Edition edition) => "heads/" + edition.File;

  public static string OfUnit(TroopType type, Edition edition = default) => OfBody(_units.GetValueOrDefault(type, UNITS + "warrior"), edition);

  /// <summary>
  /// A body the way an edition has it, for example <c>units/explorer</c>. A special one has bodies for everybody its tribe can have. Whoever has been
  /// talked into changing sides stays who they were, under another head.
  /// </summary>
  public static string OfBody(string body, Edition edition) {
    if (!edition.IsSpecial) return body;
    if (_ownBodies.TryGetValue((body, edition.Tribe), out var file)) return file;
    file = body.Insert(UNITS.Length, edition.File + "/");
    return _ownBodies[(body, edition.Tribe)] = ResourceLoader.Exists($"{ROOT}{file}.glb") ? file : body;
  }

  /// <summary>File of a building.</summary>
  /// <param name="type">What it is.</param>
  /// <param name="size">How large, for whatever grows: there is a model for every size. Everything else has only one.</param>
  /// <param name="atSea">Whether there is nothing but the ocean around it.</param>
  public static string OfBuilding(BuildingType type, int size = 1, bool atSea = false) {
    var name = type switch {
      BuildingType.Temple => BUILDINGS + "field_temple",
      BuildingType.WaterTemple when atSea => BUILDINGS + "ocean_temple",
      _ => _buildings[type],
    };
    return SizesOf(type) is > 1 and var sizes ? $"{name}_{Math.Clamp(size, 1, sizes)}" : name;
  }

  /// <summary>In how many sizes a building comes: the largest workshops have work from all sides, and temples are done after some years.</summary>
  private static int SizesOf(BuildingType type) => type switch {
    BuildingType.Sawmill or BuildingType.Windmill or BuildingType.Forge or BuildingType.Market or BuildingType.Sanctuary or BuildingType.Clathrus => 8,
    BuildingType.Temple or BuildingType.ForestTemple or BuildingType.MountainTemple or BuildingType.WaterTemple or BuildingType.IceTemple or BuildingType.IceBank => 5,
    BuildingType.Fungi => 3,
    _ => 1,
  };

  /// <summary>Which size of an ice bank belongs to a level.</summary>
  public static int BankSize(int level) => level switch { < 2 => 1, < 4 => 2, < 7 => 3, < 11 => 4, _ => 5 };

  /// <summary>The sails that go on a hub.</summary>
  internal static string SailsFor(string hub, int level) => BUILDINGS + (hub == "sails" && level >= BIG_MILL ? "windmill_sails_big" : "windmill_sails");
}
