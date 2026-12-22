namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>
/// Colors and icons shared by all screens. The shapes and fonts of the controls live in
/// <c>assets/ui/theme.tres</c>, which is the theme of the whole project.
/// </summary>
public static class UiTheme {
  public static readonly Color Paper = Color.FromHtml("#FBF3E0");
  public static readonly Color PaperShade = Color.FromHtml("#EFE1C4");
  public static readonly Color PaperEdge = Color.FromHtml("#DCC79C");
  public static readonly Color Cream = Color.FromHtml("#FFF6E3");
  public static readonly Color Ink = Color.FromHtml("#33251D");
  public static readonly Color InkSoft = Color.FromHtml("#6E5846");
  public static readonly Color InkFaint = Color.FromHtml("#A8937B");
  public static readonly Color InkDeep = Color.FromHtml("#241813");
  public static readonly Color Walnut = Color.FromHtml("#54372A");
  public static readonly Color Brass = Color.FromHtml("#B97A1C");
  public static readonly Color BrassLight = Color.FromHtml("#F2BE49");
  public static readonly Color Success = Color.FromHtml("#4F8D37");
  public static readonly Color Danger = Color.FromHtml("#BE4639");
  public static readonly Color Sea = Color.FromHtml("#2F75A1");
  public static readonly Color Magic = Color.FromHtml("#80509F");
  public static readonly Color Toxic = Color.FromHtml("#8FCB3C");

  private static readonly Dictionary<string, Texture2D> _icons = [];
  private static readonly Dictionary<Color, CarvedBox> _signs = [];

  /// <summary>White silhouette from <c>assets/ui/icons</c>, to be colored with <c>Modulate</c>.</summary>
  public static Texture2D Icon(string name) {
    if (!_icons.TryGetValue(name, out var icon)) _icons[name] = icon = GD.Load<Texture2D>($"res://assets/ui/icons/{name}.svg");
    return icon;
  }

  /// <summary>Little wooden sign painted in the given color, shared by everybody who asks for the same one.</summary>
  public static CarvedBox Sign(Color color) {
    if (!_signs.TryGetValue(color, out var sign)) _signs[color] = sign = CarvedBox.Painted(color, cut: 8f);
    return sign;
  }

  /// <summary>Color of a player as the ground for a text: deep enough for light letters, unless it is a really light one.</summary>
  public static Color Ground(Color color) {
    while (Brightness(color) is > 0.18f and < 0.46f) color = color.Darkened(0.05f);
    return color;
  }

  public static Color TextOn(Color ground) => Brightness(ground) > 0.30f ? InkDeep : Cream;

  private static float Brightness(Color color) => color.SrgbToLinear().Luminance;

  /// <summary>Accents come from the game rules in bright colors; this makes them readable as text on paper.</summary>
  public static Color OnPaper(Color color) {
    var luminance = color.Luminance;
    return luminance < 0.30f ? color : color.Darkened(Mathf.Clamp((luminance - 0.22f) * 1.05f, 0f, 0.65f));
  }
}
