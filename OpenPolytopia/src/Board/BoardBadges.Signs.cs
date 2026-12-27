namespace OpenPolytopia;

using System;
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
    /// <summary>The part that comes out from below, and the people on it.</summary>
    private const float DRAWER = 23f, PERSON = 18f, CLOSEST = 9f;

    private CityBadge? _badge;
    private float _nameWidth;
    private float _open = 1f;
    private bool _lit;
    private Growth? _growth;
    private (int, int, float, float) _filled;
    private float _jump;

    /// <summary>Shows how many people live there, or doesn't any more.</summary>
    public void Fill(Growth? growth) {
      _growth = growth;
      var now = growth == null ? default : (growth.People, growth.Coming, growth.Unfolded, growth.Hop);
      if (_filled == now) return;
      _filled = now;
      QueueRedraw();
    }

    /// <summary>Lifts the number off the sign, from 0 to 1.</summary>
    public void Jump(float height) {
      if (_jump == height) return;
      _jump = height;
      QueueRedraw();
    }

    private void DrawPeople(Growth growth, Color color) {
      var (level, taken) = growth.Now;
      var (room, places) = (Size.X - 14f, level + 1);
      var step = Mathf.Clamp(room / places, CLOSEST, PERSON - 3f);
      var width = Mathf.Max(Size.X - 8f, (step * places) + 14f);
      var top = HEIGHT - 9f - (DRAWER * (1f - Mathf.SmoothStep(0f, 1f, growth.Unfolded)));
      Plate(new Rect2((Size.X - width) * 0.5f, top, width, DRAWER + 9f), UiTheme.Paper);
      if (growth.Unfolded < 0.5f) return;
      var x = (Size.X - (step * (places - 1)) - PERSON) * 0.5f;
      for (var i = 0; i < places; i++) {
        var isHome = i < taken;
        var hop = isHome && i == taken - 1 ? Mathf.Sin(growth.Hop * Mathf.Pi) * 6f : 0f;
        DrawTextureRect(PortraitStudio.Token("meeple", isHome ? color : UiTheme.PaperEdge.Darkened(0.12f)), new Rect2(x + (i * step), top + 10f - hop, PERSON, PERSON), false, new Color(1f, 1f, 1f, isHome ? 1f : 0.8f));
      }
    }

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
      if (_growth is { Unfolded: > 0f } growing) DrawPeople(growing, badge.Color);
      if (_lit) Plate(new Rect2(-7f, -7f, Size.X + 11f, HEIGHT + 12f), UiTheme.BrassLight);
      // As long as people are on their way it's still as large as it was.
      var shown = _growth?.Now.Level ?? badge.Level;
      var isWaiting = badge.RewardWaiting && shown >= badge.Level;
      Plate(new Rect2(0f, 0f, Size.X, HEIGHT), ground);

      var x = FACE + 5f;
      if (badge.Capital || badge.Connected) {
        DrawTextureRect(UiTheme.Icon(badge.Capital ? "crown" : "link"), new Rect2(x, middle - 8.5f, 17f, 17f), false, text);
        x += MARK;
      }
      // While it folds there would be no room for the last letters.
      if (_open > 0.7f) Write(x, middle, badge.Name, FONT, text with { A = (_open - 0.7f) / 0.3f });
      if (badge.TeamId is >= 1 and <= 4) {
        Plate(new Rect2(Size.X - TEAM - 3f, 4f, 26f, FACE - 7f), UiTheme.Ground(BoardRenderer.TeamColor(badge.TeamId)));
        Write(Size.X - TEAM + 1f, middle - 1f, $"T{badge.TeamId}", 15, UiTheme.Cream);
      }

      // The number comes last: when it jumps it's above everything else.
      var (heart, size) = (new Vector2((FACE * 0.5f) - 2.5f, middle - 1f), 1f + (0.55f * _jump));
      if (_jump > 0f) DrawSetTransform((heart * (1f - size)) - new Vector2(0f, 7f * _jump), 0f, Vector2.One * size);
      Plate(new Rect2(-3f, -3f, FACE + 1f, HEIGHT + 3f), isWaiting || _jump > 0f ? UiTheme.BrassLight : UiTheme.Paper);
      var level = isWaiting ? "!" : $"{shown}";
      Write(heart.X - (TextWidth(level, FONT + 2) * 0.5f), heart.Y, level, FONT + 2, UiTheme.InkDeep);
      if (_jump > 0f) DrawSetTransform(Vector2.Zero);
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
