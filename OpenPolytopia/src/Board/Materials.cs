namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>What everything on a board is painted with. They are only loaded when somebody needs them.</summary>
internal sealed class Materials {
  /// <summary>For dials that are on no board.</summary>
  public const string DIAL = "res://assets/materials/dial.tres";

  private readonly Dictionary<string, Material> _loaded = [];

  /// <summary>The usual paint, for everything that doesn't move by itself.</summary>
  public Material Scenery => Load("paint_scenery");
  /// <summary>
  /// The same paint as the scenery, for the flat ground: it waits for what stands on it to be drawn, and the table waits for
  /// both, so that nobody works on pixels that end up covered.
  /// </summary>
  public Material Ground => Load("paint_ground");
  /// <summary>For the sails of a windmill.</summary>
  public Material Turning => Load("paint_turning");
  public Material Figurine => Load("paint_figurine");
  /// <summary>For whoever hides from the others.</summary>
  public Material Stealth => Load("paint_stealth");
  /// <summary>The line around a piece that matters now.</summary>
  public Material Mark => Load("mark");
  public Material Dial => Load("dial");
  public Material Bubble => Load("bubble");
  public Material Water => Load("water");
  public Material Flood => Load("flood");
  public Material Cotton => Load("cotton");
  public Material Embers => Load("embers");
  public Material Beam => Load("beam");
  public Material Bells => Load("bells");
  /// <summary>Light that comes through the gaps around a tile.</summary>
  public Material Gaps => Load("gaps");
  public Material Pollen => Load("pollen");

  /// <param name="motion">How it moves, see <c>assets/materials/marker_*.tres</c>.</param>
  public Material Marker(string motion) => Load($"marker_{motion}");

  public void Clear() => _loaded.Clear();

  private Material Load(string name) {
    if (!_loaded.TryGetValue(name, out var material)) _loaded[name] = material = GD.Load<Material>($"res://assets/materials/{name}.tres");
    return material;
  }
}
