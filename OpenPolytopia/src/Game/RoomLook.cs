// cspell:ignore Slerp
namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// What the room looks like at some time of the day: the lamp, the light of the sky, and how far one can see along the table.
/// The ones that the game goes through are in <c>assets/stage</c>.
/// </summary>
[Tool, GlobalClass]
public partial class RoomLook : Resource {
  /// <summary>Where the light comes from, for who stands in the middle of the board.</summary>
  [Export] public Vector3 From { get; set; } = Vector3.Up;
  [Export] public Color Lamp { get; set; } = Colors.White;
  [Export(PropertyHint.Range, "0,3,0.01")] public float Energy { get; set; } = 1f;
  /// <summary>How dark the shadows are.</summary>
  [Export(PropertyHint.Range, "0,1,0.01")] public float Shade { get; set; } = 1f;
  /// <summary>How soft their edges are.</summary>
  [Export(PropertyHint.Range, "0,5,0.1")] public float Blur { get; set; } = 1f;

  [ExportGroup("Sky")]
  [Export] public Color Zenith { get; set; } = Colors.White;
  [Export] public Color Horizon { get; set; } = Colors.White;
  [Export] public Color FloorFar { get; set; } = Colors.Gray;
  [Export] public Color Floor { get; set; } = Colors.Gray;
  [Export(PropertyHint.Range, "0,2,0.01")] public float Ambient { get; set; } = 1f;

  /// <summary>What the lamp does to the cloth around the board, color by color: more than 1 is brighter.</summary>
  [ExportGroup("Table")]
  [Export] public Vector3 Pool { get; set; } = Vector3.One;
  /// <summary>How far that light gets, compared with the corners of the board.</summary>
  [Export(PropertyHint.Range, "1,4,0.05")] public float Reach { get; set; } = 2.7f;
  /// <summary>The far end of the table, where no light gets.</summary>
  [Export] public Color Dark { get; set; } = Colors.Black;
  /// <summary>Behind the table.</summary>
  [Export] public Color Room { get; set; } = Colors.Black;
  /// <summary>What a candle that burns does to the cloth around it.</summary>
  [Export] public Vector3 Candle { get; set; } = Vector3.Zero;
  /// <summary>The dark that comes between the light and what is far from it. The alpha is how thick it gets.</summary>
  [Export] public Color Dusk { get; set; } = Colors.Transparent;
  /// <summary>How far from the middle of the board the light is, compared with a side of it: it only matters where there is some dusk.</summary>
  [Export(PropertyHint.Range, "0,3,0.05")] public float Away { get; set; } = 1f;

  /// <summary>A look on the way from this one to another: <paramref name="t"/> goes from 0 to 1.</summary>
  public RoomLook Towards(RoomLook other, float t) {
    ArgumentNullException.ThrowIfNull(other);
    if (t <= 0f) return this;
    if (t >= 1f) return other;
    return new RoomLook {
      From = From.Normalized().Slerp(other.From.Normalized(), t), Lamp = Lamp.Lerp(other.Lamp, t), Energy = Mathf.Lerp(Energy, other.Energy, t),
      Shade = Mathf.Lerp(Shade, other.Shade, t), Blur = Mathf.Lerp(Blur, other.Blur, t),
      Zenith = Zenith.Lerp(other.Zenith, t), Horizon = Horizon.Lerp(other.Horizon, t), FloorFar = FloorFar.Lerp(other.FloorFar, t),
      Floor = Floor.Lerp(other.Floor, t), Ambient = Mathf.Lerp(Ambient, other.Ambient, t),
      Pool = Pool.Lerp(other.Pool, t), Reach = Mathf.Lerp(Reach, other.Reach, t), Dark = Dark.Lerp(other.Dark, t), Room = Room.Lerp(other.Room, t),
      Candle = Candle.Lerp(other.Candle, t), Dusk = Veil(Dusk, other.Dusk, t), Away = Mathf.Lerp(Away, other.Away, t),
    };
  }

  /// <summary>A mix of two veils: the color of one that can't be seen counts for nothing.</summary>
  private static Color Veil(Color a, Color b, float t) {
    var alpha = Mathf.Lerp(a.A, b.A, t);
    return alpha <= 0f ? Colors.Transparent : new Color(a.Lerp(b, b.A * t / alpha), alpha);
  }
}
