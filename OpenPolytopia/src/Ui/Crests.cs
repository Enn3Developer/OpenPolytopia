namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>
/// What a <see cref="Kit"/> looks like: the woods for the stands, and crests, which are put together from carved parts, each in a paint of its
/// own.
/// </summary>
public static class Crests {
  private const string FOLDER = "crest/";
  /// <summary>
  /// Where the pole stands in a capital: whoever is on one of the tiles behind it can be seen from there, and so can whoever is in the city.
  /// </summary>
  public static readonly Vector3 BESIDE_THE_HALL = new(-0.455f, 0f, 0.030f);

  /// <summary>What pieces can stand on, and what it's called on the shelf.</summary>
  private static readonly Dictionary<StandWood, (string Name, Color Color)> _woods = new() {
    [StandWood.Walnut] = ("Walnut", Color.FromHtml("#5E3D2B")), [StandWood.Birch] = ("Birch", Color.FromHtml("#DDBE90")),
    [StandWood.Cherry] = ("Cherry", Color.FromHtml("#94402E")), [StandWood.Ebony] = ("Ebony", Color.FromHtml("#29242A")),
    [StandWood.Driftwood] = ("Driftwood", Color.FromHtml("#9C958A")), [StandWood.Brass] = ("Brass", Color.FromHtml("#CFA045")),
    [StandWood.Slate] = ("Slate", Color.FromHtml("#525E6C")), [StandWood.Marble] = ("Marble", Color.FromHtml("#E9E4DB")),
  };

  public static string NameOf(StandWood wood) => _woods[Known(wood)].Name;
  public static Color ColorOf(StandWood wood) => _woods[Known(wood)].Color;
  /// <summary>The color for the stand of a piece; null for the one that all of them come with.</summary>
  public static Color? StandOf(Kit kit) => kit.Stand == StandWood.Walnut ? null : ColorOf(kit.Stand);
  private static StandWood Known(StandWood wood) => _woods.ContainsKey(wood) ? wood : StandWood.Walnut;

  /// <summary>Whether there is anything on it. An empty board isn't a crest: then there is a star, as on the flags that everybody had before.</summary>
  private static bool IsBlank(Kit kit) => kit is { Symbol: CrestSymbol.None, Pattern: CrestPattern.Plain };

  private static Color PaintOr(byte paint, Color other) => paint > 0 ? TechCatalog.PaintColor(paint) : other;

  /// <summary>The carved parts of a crest, from the back to the front, with their paints.</summary>
  /// <param name="kit">Whose.</param>
  /// <param name="color">The paint of their pieces.</param>
  public static IEnumerable<(string Model, Color Paint)> PartsOf(Kit kit, Color color) {
    var shape = FOLDER + (Enum.IsDefined(kit.Shape) ? kit.Shape : CrestShape.Shield).ToString().ToLowerInvariant();
    yield return (shape, color);
    if (kit.Pattern != CrestPattern.Plain && Enum.IsDefined(kit.Pattern)) yield return ($"{shape}_{kit.Pattern.ToString().ToLowerInvariant()}", PaintOr(kit.SecondPaint, UiTheme.Cream));
    var symbol = IsBlank(kit) || !Enum.IsDefined(kit.Symbol) ? CrestSymbol.Star : kit.Symbol;
    if (symbol != CrestSymbol.None) yield return ($"{FOLDER}symbol_{symbol.ToString().ToLowerInvariant()}", PaintOr(kit.Ink, InkOn(kit, color)));
  }

  /// <summary>Something that can be seen on whatever is behind the symbol, for who hasn't chosen anything.</summary>
  private static Color InkOn(Kit kit, Color color) => kit.Pattern == CrestPattern.Plain || kit.SecondPaint == 0 ? UiTheme.Cream : color.Luminance > 0.6f ? UiTheme.InkDeep : UiTheme.Cream;

  /// <summary>Puts a crest together, upright, its middle in the origin and its front towards +Z.</summary>
  public static Node3D Build(ModelLibrary models, Kit kit, Color color) {
    ArgumentNullException.ThrowIfNull(models);
    var crest = new Node3D();
    foreach (var (model, paint) in PartsOf(kit, color)) crest.AddChild(models[model].Place(paint, stand: StandOf(kit)));
    return crest;
  }

  /// <summary>How a crest hangs on the pole of a capital: turned to the player, and leaning back, because everybody looks at the board from above.</summary>
  /// <param name="hook">Where it hangs, and how large it is there.</param>
  /// <param name="lean">How far back, in degrees.</param>
  public static Transform3D On(Transform3D hook, float lean = 28f) {
    var size = hook.Basis.X.Length();
    return new Transform3D((new Basis(Vector3.Up, Mathf.Pi * 0.25f) * new Basis(Vector3.Right, Mathf.DegToRad(-lean))).Scaled(new Vector3(size, size, size)), hook.Origin);
  }

  /// <summary>A picture of the crest, seen from the front.</summary>
  public static Texture2D Picture(Kit kit, Color color) =>
    PortraitStudio.Fitting($"crest/{color.ToHtml()}/{(byte)kit.Shape}/{(byte)kit.Pattern}/{kit.SecondPaint}/{(byte)kit.Symbol}/{kit.Ink}/{(byte)kit.Stand}", models => {
      var crest = Build(models, kit, color);
      crest.RotationDegrees = new Vector3(0f, 45f, 0f);
      return crest;
    }, -4f);
}
