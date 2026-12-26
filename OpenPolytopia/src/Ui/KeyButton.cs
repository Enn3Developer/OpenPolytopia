namespace OpenPolytopia;

using System;
using Godot;

/// <summary>A key with its name on it. Whoever presses it on the screen can then press the one that they would like better.</summary>
internal sealed partial class KeyButton : Button {
  private const string ASKING = "Press a key";
  private readonly Shortcut _shortcut;

  /// <summary>Raised after it has got another one, with what has the old one now, if they have changed places.</summary>
  public event Action<Shortcut?>? Changed;
  /// <summary>Raised when somebody has pressed a key that can't be had.</summary>
  public event Action<Key>? Refused;

  public KeyButton() { }

  public KeyButton(Shortcut shortcut) {
    _shortcut = shortcut;
    (FocusMode, MouseDefaultCursorShape, ToggleMode) = (FocusModeEnum.None, CursorShape.PointingHand, true);
    (SizeFlagsHorizontal, SizeFlagsVertical) = (SizeFlags.ShrinkEnd, SizeFlags.ShrinkCenter);
    foreach (var (state, color) in ((string, Color)[])[("normal", UiTheme.Walnut.Lerp(UiTheme.Paper, 0.66f)), ("hover", UiTheme.Walnut.Lerp(UiTheme.Paper, 0.50f)), ("pressed", UiTheme.Brass), ("hover_pressed", UiTheme.Brass)]) {
      var style = new StyleBoxFlat { BgColor = color, CornerDetail = 1, ContentMarginLeft = 9f, ContentMarginRight = 9f, ContentMarginTop = 1f, ContentMarginBottom = 2f };
      style.SetCornerRadiusAll(6);
      AddThemeStyleboxOverride(state, style);
    }
    AddThemeFontOverride("font", ThemeDB.GetProjectTheme().GetFont("font", "Pill"));
    this.Sized(ThemeDB.GetProjectTheme().GetFontSize("font_size", "Pill"));
    foreach (var state in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color"]) AddThemeColorOverride(state, UiTheme.InkDeep);
    Toggled += asks => {
      SoundManager.Instance?.PlayClick();
      if (!asks) Write();
      else Text = ASKING;
    };
    Write();
  }

  public void Write() {
    SetPressedNoSignal(false);
    Text = Shortcuts.NameOf(_shortcut);
  }

  public override void _Input(InputEvent @event) {
    if (!ButtonPressed || !IsVisibleInTree()) return;
    // A click anywhere else means that everything is fine as it is.
    if (@event is InputEventMouseButton { Pressed: true } click && !GetGlobalRect().HasPoint(click.GlobalPosition)) Write();
    if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
    GetViewport().SetInputAsHandled();
    if (key.Keycode is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta) return;
    if (key.Keycode == Key.Escape) Write();
    else if (!Shortcuts.CanBe(key.Keycode)) {
      Write();
      Refused?.Invoke(key.Keycode);
    }
    else {
      var other = Shortcuts.Assign(_shortcut, key.Keycode);
      SoundManager.Instance?.PlayKnock(0.5f);
      Write();
      Changed?.Invoke(other);
    }
  }
}
