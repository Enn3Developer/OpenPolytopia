namespace OpenPolytopia;

using Godot;

/// <summary>Something painted that hangs over the board.</summary>
internal abstract partial class BoardSign : Control {
  protected float TextWidth(string text, int size) => GetThemeFont("font", "BadgeLabel").GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

  /// <summary>Writes centered on the given height.</summary>
  protected void Write(float x, float middle, string text, int size, Color color) {
    var font = GetThemeFont("font", "BadgeLabel");
    DrawString(font, new Vector2(x, middle + ((font.GetAscent(size) - font.GetDescent(size)) * 0.5f)), text, HorizontalAlignment.Left, -1, size, color);
  }

  protected void Plate(Rect2 area, Color color) => DrawStyleBox(UiTheme.Sign(color), area);
}

/// <summary>Health before and after the attack under the pointer.</summary>
internal sealed partial class ForecastTag : BoardSign {
  private const int FONT = 21;

  private readonly string _text = "";
  private readonly Color _color;

  /// <summary>What it's about, and where on the board it hangs.</summary>
  public Vector2I Tile { get; init; }
  public Vector3 Place { get; init; }

  public ForecastTag() { }
  public ForecastTag(string text, Color color) => (_text, _color, MouseFilter, ZIndex, Visible) = (text, color, MouseFilterEnum.Ignore, 10, false);

  public override void _Ready() => Size = new Vector2(Mathf.Ceil(TextWidth(_text, FONT)) + 24f, 34f);

  public override void _Draw() {
    Plate(new Rect2(Vector2.Zero, Size), _color);
    Write(12f, (Size.Y * 0.5f) - 2f, _text, FONT, UiTheme.Cream);
  }
}
