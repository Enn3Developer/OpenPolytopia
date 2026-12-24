namespace OpenPolytopia;

using Godot;

/// <summary>What the signs look like.</summary>
internal sealed partial class BoardBadges {
  private abstract partial class Sign : Control {
    protected float TextWidth(string text, int size) => GetThemeFont("font", "BadgeLabel").GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>Writes centered on the given height and returns the width.</summary>
    protected float Write(float x, float middle, string text, int size, Color color) {
      var font = GetThemeFont("font", "BadgeLabel");
      DrawString(font, new Vector2(x, middle + ((font.GetAscent(size) - font.GetDescent(size)) * 0.5f)), text, HorizontalAlignment.Left, -1, size, color);
      return TextWidth(text, size);
    }

    protected void Plate(Rect2 area, Color color) => DrawStyleBox(UiTheme.Sign(color), area);
  }

  /// <summary>
  /// Name of a city on a sign painted like its owner, after the level and a crown, or the mark of the cities that trade
  /// with the capital.
  /// </summary>
  private sealed partial class CitySign : Sign {
    private const int FONT = 17;
    private const float HEIGHT = 32f;
    private const float FACE = HEIGHT - 3f;
    private const float PAD = 9f;
    private const float MARK = 21f, TEAM = 30f;

    private CityBadge? _badge;
    private float _nameWidth;
    private float _open = 1f;
    private bool _lit;

    /// <summary>Gives it a golden edge, because it's about this city now.</summary>
    public void Light(bool on) {
      if (_lit == on) return;
      _lit = on;
      QueueRedraw();
    }

    public void Show(CityBadge badge) {
      if (_badge == badge) return;
      if (_badge?.Name != badge.Name) _nameWidth = TextWidth(badge.Name, FONT);
      _badge = badge;
      Size = SizeWith(_open);
      QueueRedraw();
    }

    /// <summary>Folds or unfolds the part with the name, from 0 to 1.</summary>
    public void Open(float name) {
      if (_open == name) return;
      _open = name;
      Size = SizeWith(name);
      QueueRedraw();
    }

    /// <summary>How large it is with a part of the name.</summary>
    public Vector2 SizeWith(float name) {
      if (_badge is not { } badge) return Vector2.Zero;
      var width = FACE + Mathf.Lerp(PAD + 4f, 5f + _nameWidth + PAD, name);
      if (badge.Capital || badge.Connected) width += MARK;
      if (badge.TeamId is >= 1 and <= 4) width += TEAM;
      return new Vector2(Mathf.Ceil(width), HEIGHT);
    }

    public override void _Draw() {
      if (_badge is not { } badge) return;
      var ground = UiTheme.Ground(badge.Color);
      var text = UiTheme.TextOn(ground);
      const float middle = FACE * 0.5f;
      if (_lit) Plate(new Rect2(-7f, -7f, Size.X + 11f, HEIGHT + 12f), UiTheme.BrassLight);
      Plate(new Rect2(0f, 0f, Size.X, HEIGHT), ground);
      Plate(new Rect2(-3f, -3f, FACE + 1f, HEIGHT + 3f), badge.RewardWaiting ? UiTheme.BrassLight : UiTheme.Paper);
      var level = badge.RewardWaiting ? "!" : $"{badge.Level}";
      Write((FACE * 0.5f) - 2.5f - (TextWidth(level, FONT + 2) * 0.5f), middle - 1f, level, FONT + 2, UiTheme.InkDeep);

      var x = FACE + 5f;
      if (badge.Capital || badge.Connected) {
        DrawTextureRect(UiTheme.Icon(badge.Capital ? "crown" : "link"), new Rect2(x, middle - 8.5f, 17f, 17f), false, text);
        x += MARK;
      }
      // While it folds there would be no room for the last letters.
      if (_open > 0.7f) Write(x, middle, badge.Name, FONT, text with { A = (_open - 0.7f) / 0.3f });
      if (badge.TeamId is not (>= 1 and <= 4)) return;
      Plate(new Rect2(Size.X - TEAM - 3f, 4f, 26f, FACE - 7f), UiTheme.Ground(BoardRenderer.TeamColor(badge.TeamId)));
      Write(Size.X - TEAM + 1f, middle - 1f, $"T{badge.TeamId}", 15, UiTheme.Cream);
    }
  }

  /// <summary>The health of a piece in numbers, red when there isn't much left.</summary>
  private sealed partial class HealthTag : Sign {
    private const int FONT = 16;

    private string _health = "";
    private bool _low;

    public void Show(uint health, bool low) {
      (_health, _low) = ($"{health}", low);
      Size = new Vector2(Mathf.Max(24f, Mathf.Ceil(TextWidth(_health, FONT)) + 10f), 21f);
      QueueRedraw();
    }

    public override void _Draw() {
      Plate(new Rect2(Vector2.Zero, Size), _low ? UiTheme.Danger : UiTheme.Walnut);
      Write((Size.X - TextWidth(_health, FONT)) * 0.5f, (Size.Y * 0.5f) - 1.5f, _health, FONT, UiTheme.Cream);
    }
  }

  /// <summary>Health before and after the attack under the pointer.</summary>
  private sealed partial class ForecastTag : Sign {
    private const int FONT = 21;

    private string _text = "";
    private Color _color;

    public void Show(string text, Color color) {
      (_text, _color) = (text, color);
      Size = new Vector2(Mathf.Ceil(TextWidth(text, FONT)) + 24f, 34f);
      QueueRedraw();
    }

    public override void _Draw() {
      Plate(new Rect2(Vector2.Zero, Size), _color);
      Write(12f, (Size.Y * 0.5f) - 2f, _text, FONT, UiTheme.Cream);
    }
  }
}
