namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Shortcuts to put screens together. The look comes from the project theme: controls only say which variation
/// they are (<c>PrimaryButton</c>, <c>Heading</c>, <c>Inset</c>…), see <c>assets/ui/theme.tres</c>.
/// </summary>
internal static class Ui {
  private static readonly Dictionary<Color, StyleBoxFlat> _pills = [];
  private static readonly string[] _pieces = ["meeple", "cat", "bear", "rabbit", "duck", "whale", "turtle", "elephant", "fox"];

  // Text --------------------------------------------------------------------------------------------------------

  public static Label Text(string text, string variation = "", Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left) {
    var label = new Label {
      Text = text,
      ThemeTypeVariation = variation,
      HorizontalAlignment = align,
      VerticalAlignment = VerticalAlignment.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    if (color is { } c) label.Paint(c);
    return label;
  }

  /// <summary>Text that goes to a new line instead of widening its panel.</summary>
  public static Label Paragraph(string text, string variation = "", HorizontalAlignment align = HorizontalAlignment.Left) {
    var label = Text(text, variation, align: align);
    label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    return label;
  }

  public static void Paint(this Label label, Color color) => label.AddThemeColorOverride("font_color", color);

  /// <summary>What doesn't fit ends with three dots.</summary>
  public static Label CutShort(this Label label) {
    (label.ClipText, label.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsisForce);
    return label;
  }

  public static void CutShort(params Label[] labels) {
    foreach (var label in labels) label.CutShort();
  }

  /// <summary>Writes something as large as it can be in the room there is, without getting larger than usual.</summary>
  /// <param name="label">Where it's written.</param>
  /// <param name="text">What it says.</param>
  /// <param name="width">The room there is.</param>
  /// <param name="usual">How large the letters are when there is enough of it; 0 for what the theme says.</param>
  public static void Fit(this Label label, string text, float width, int usual = 0) {
    label.Text = text;
    label.RemoveThemeFontSizeOverride("font_size");
    if (usual > 0) label.Sized(usual);
    else usual = label.GetThemeFontSize("font_size");
    var wide = label.GetThemeFont("font").GetStringSize(text, fontSize: usual).X;
    if (wide > width) label.Sized(Mathf.FloorToInt(usual * width / wide));
  }

  public static T Sized<T>(this T control, int fontSize) where T : Control {
    control.AddThemeFontSizeOverride("font_size", fontSize);
    return control;
  }

  // Pictures ----------------------------------------------------------------------------------------------------

  public static TextureRect Icon(string name, float size, Color color) {
    var icon = Picture(UiTheme.Icon(name), size, size);
    icon.Modulate = color;
    icon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    return icon;
  }

  public static TextureRect Picture(Texture2D texture, float width, float height) => new() {
    Texture = texture,
    CustomMinimumSize = new Vector2(width, height),
    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
    TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
    MouseFilter = Control.MouseFilterEnum.Ignore,
  };

  /// <summary>One of the carved miniatures, see <see cref="PortraitStudio.Token"/>.</summary>
  public static TextureRect Token(string name, float size, Color? color = null) {
    var token = Picture(PortraitStudio.Token(name, color), size, size);
    token.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    return token;
  }

  /// <summary>The wooden piece of a player, always the same one for the same name.</summary>
  public static Texture2D PieceOf(string name) {
    var seed = 7u;
    foreach (var letter in name.ToLowerInvariant()) seed = unchecked((seed * 31) + letter);
    return PortraitStudio.Token(_pieces[seed % _pieces.Length], Palette.OfSeat(1 + (seed / (uint)_pieces.Length % 8)));
  }

  /// <summary>Miniature followed by a number.</summary>
  public static HBoxContainer Counter(string token, string value, string? tooltip = null, Color? color = null, float size = 28f) {
    var row = Row(5, Token(token, size, color), Text(value, "Number"));
    if (tooltip != null) (row.MouseFilter, row.TooltipText) = (Control.MouseFilterEnum.Pass, tooltip);
    return row;
  }

  // Layout -------------------------------------------------------------------------------------------------------

  public static HBoxContainer Row(int gap, params Control[] children) => Fill(new HBoxContainer(), gap, children);
  public static VBoxContainer Column(int gap, params Control[] children) => Fill(new VBoxContainer(), gap, children);

  private static T Fill<T>(T box, int gap, Control[] children) where T : BoxContainer {
    box.MouseFilter = Control.MouseFilterEnum.Ignore;
    box.AddThemeConstantOverride("separation", gap);
    foreach (var child in children) box.AddChild(child);
    return box;
  }

  /// <summary>Rows of the same number of things each.</summary>
  /// <param name="columns">How many.</param>
  /// <param name="across">Room between one and the next.</param>
  /// <param name="down">Room between two rows.</param>
  /// <param name="children">What is in there from the beginning.</param>
  public static GridContainer Grid(int columns, int across, int down, params Control[] children) => Spread(new GridContainer { Columns = columns }, across, down, children);

  /// <summary>As many things in a row as there is room for.</summary>
  public static HFlowContainer Flow(int across, int down, params Control[] children) => Spread(new HFlowContainer(), across, down, children);

  private static T Spread<T>(T shelf, int across, int down, Control[] children) where T : Container {
    shelf.MouseFilter = Control.MouseFilterEnum.Ignore;
    shelf.AddThemeConstantOverride("h_separation", across);
    shelf.AddThemeConstantOverride("v_separation", down);
    foreach (var child in children) shelf.AddChild(child);
    return shelf;
  }

  /// <summary>Several things that take each other's place.</summary>
  public static MarginContainer InOnePlace(params Control[] views) {
    var place = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    foreach (var view in views) place.AddChild(view);
    return place;
  }

  /// <summary>Puts something over everything that is there already.</summary>
  public static T Cover<T>(this Node wall, T layer) where T : Control {
    wall.AddChild(layer);
    layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    return layer;
  }

  /// <summary>Room for nothing.</summary>
  public static Control Spacer(float width = 0f) => new() { CustomMinimumSize = new Vector2(width, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };

  public static MarginContainer Margin(int left, int top, int right, int bottom, Control content) {
    var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    margin.AddThemeConstantOverride("margin_left", left);
    margin.AddThemeConstantOverride("margin_top", top);
    margin.AddThemeConstantOverride("margin_right", right);
    margin.AddThemeConstantOverride("margin_bottom", bottom);
    margin.AddChild(content);
    return margin;
  }

  public static T Grow<T>(this T control, float ratio = 1f) where T : Control {
    control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    control.SizeFlagsStretchRatio = ratio;
    return control;
  }

  /// <summary>Takes all the height there is.</summary>
  public static T Tall<T>(this T control) where T : Control {
    control.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
    return control;
  }

  public static T Centered<T>(this T control) where T : Control {
    control.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
    return control;
  }

  /// <summary>Lets a picture stick out of its place in the layout: only <paramref name="room"/> is taken, the rest overlaps.</summary>
  public static Control Overhang(Control picture, Vector2 room, Vector2 offset) {
    var place = new Control { CustomMinimumSize = room, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
    place.AddChild(picture);
    picture.Position = offset;
    picture.Size = picture.CustomMinimumSize;
    return place;
  }

  /// <summary>Wooden name plate nailed across the top edge of a sheet.</summary>
  public static Control NamePlate(Label title, float rise, bool centered = false, float room = 26f, Control? before = null) {
    title.ThemeTypeVariation = "OnWood";
    var place = new Control { CustomMinimumSize = new Vector2(0f, room), MouseFilter = Control.MouseFilterEnum.Ignore }.Grow();
    var plate = Panel("NamePlate", before == null ? title : Row(10, before, title));
    plate.MouseFilter = Control.MouseFilterEnum.Ignore;
    place.AddChild(plate);
    plate.SetAnchorsPreset(centered ? Control.LayoutPreset.CenterTop : Control.LayoutPreset.TopLeft);
    plate.GrowHorizontal = centered ? Control.GrowDirection.Both : Control.GrowDirection.End;
    (plate.OffsetLeft, plate.OffsetRight, plate.OffsetTop, plate.OffsetBottom) = (0f, 0f, -rise, -rise);
    return place;
  }

  /// <summary>On the corner of a button, while there is something behind it that has not been seen.</summary>
  public static TextureRect NewsDot() {
    var dot = Icon("dot", 17f, UiTheme.Danger);
    dot.Visible = false;
    dot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
    (dot.OffsetLeft, dot.OffsetRight, dot.OffsetTop, dot.OffsetBottom) = (-15f, 2f, -3f, 14f);
    return dot;
  }

  public static HSeparator Rule() => new() { MouseFilter = Control.MouseFilterEnum.Ignore };

  public static ScrollContainer Scroll(Control content, float height = 0f) {
    var scroll = new ScrollContainer {
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
      CustomMinimumSize = new Vector2(0f, height),
      MouseFilter = Control.MouseFilterEnum.Pass,
    };
    scroll.AddChild(content.Grow());
    return scroll;
  }

  public static void Clear(Node parent) {
    foreach (var child in parent.GetChildren()) {
      parent.RemoveChild(child);
      child.QueueFree();
    }
  }

  // Panels --------------------------------------------------------------------------------------------------------

  public static PanelContainer Panel(string variation, Control content) {
    var panel = new PanelContainer { ThemeTypeVariation = variation };
    panel.AddChild(content);
    return panel;
  }

  /// <summary>Wooden plaque with a big miniature sticking out on the left.</summary>
  public static PanelContainer Plaque(string token, params Control[] content) {
    var row = Row(9, content);
    var picture = Overhang(Token(token, 72f), new Vector2(46f, 44f), new Vector2(-26f, -14f));
    row.AddChild(picture);
    row.MoveChild(picture, 0);
    return Panel("Plaque", row);
  }

  /// <summary>Things that move on the interface stick out of their place: whatever covers the screen has to be above them.</summary>
  public const int ABOVE_THINGS = 10;

  /// <summary>Seconds that it takes to see that something has come up, and when somebody has pressed a key for it and expects it.</summary>
  public const float UNSEEN = 0.3f, EXPECTED = 0.12f;

  /// <summary>Covers the whole screen and puts a window in the middle of it.</summary>
  /// <param name="window">What goes in the middle.</param>
  /// <param name="dismissed">Called by a click outside the window.</param>
  /// <param name="top">Room kept free above the window.</param>
  public static Control Stage(Control window, Action? dismissed = null, float top = 0f) {
    var stage = new Control { MouseFilter = Control.MouseFilterEnum.Stop, Visible = false, ZIndex = ABOVE_THINGS };
    var curtain = new ColorRect { Color = new Color(0.06f, 0.09f, 0.10f, 0.66f), MouseFilter = Control.MouseFilterEnum.Stop };
    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    center.AddChild(window);
    if (dismissed != null) {
      // Whoever has clicked twice to open it doesn't want it to go away again.
      var since = Time.GetTicksMsec();
      stage.VisibilityChanged += () => since = Time.GetTicksMsec();
      curtain.GuiInput += input => {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && Time.GetTicksMsec() - since > UNSEEN * 1000f) dismissed();
      };
    }
    stage.Cover(curtain);
    stage.Cover(center).OffsetTop = top;
    return stage;
  }

  /// <summary>Sheet with its name nailed on the top edge.</summary>
  public static PanelContainer Sheet(string title, Control content) => new PanelContainer().Lay(title, content);

  /// <summary>Makes a sheet like that out of a panel.</summary>
  public static T Lay<T>(this T panel, string title, Control content) where T : PanelContainer {
    panel.AddChild(Column(8, NamePlate(Text(title), 38f, room: 6f), content.Tall()));
    return panel;
  }

  /// <summary>Little tag in a tint of the given color.</summary>
  public static PanelContainer Pill(string text, Color tone, string? tooltip = null) {
    if (!_pills.TryGetValue(tone, out var style)) {
      style = new StyleBoxFlat { BgColor = tone.Lerp(UiTheme.Paper, 0.66f), CornerDetail = 1, ContentMarginLeft = 9f, ContentMarginRight = 9f, ContentMarginTop = 1f, ContentMarginBottom = 2f };
      style.SetCornerRadiusAll(6);
      _pills[tone] = style;
    }
    var pill = Panel("", Text(text, "Pill", UiTheme.OnPaper(tone).Darkened(0.35f)));
    pill.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    pill.MouseFilter = tooltip == null ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Pass;
    pill.TooltipText = tooltip ?? "";
    pill.AddThemeStyleboxOverride("panel", style);
    return pill;
  }

  // Buttons --------------------------------------------------------------------------------------------------------

  public static Button Button(string text, string variation, Action? pressed = null, string? icon = null, string? tooltip = null) => Button<Button>(text, variation, pressed, icon, tooltip);

  public static T Button<T>(string text, string variation, Action? pressed = null, string? icon = null, string? tooltip = null) where T : Button, new() {
    var button = new T {
      Text = text,
      ThemeTypeVariation = variation,
      Icon = icon == null ? null : UiTheme.Icon(icon),
      TooltipText = tooltip ?? "",
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
    };
    if (pressed != null) {
      button.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        pressed();
      };
    }
    return button;
  }

  /// <summary>
  /// What comes up below the pointer doesn't notice it for a moment. A click that was already on its way then was for something
  /// else, and what a match does can't be taken back.
  /// </summary>
  public static Button WakesUpSlowly(this Button button, Func<float>? seconds = null) {
    var awake = button.MouseFilter;
    Tween? wait = null;
    void Doze() {
      wait?.Kill();
      if (!button.IsVisibleInTree()) return;
      button.MouseFilter = Control.MouseFilterEnum.Ignore;
      wait = button.CreateTween();
      wait.TweenCallback(Callable.From(() => button.MouseFilter = awake)).SetDelay(seconds?.Invoke() ?? UNSEEN);
    }
    button.TreeEntered += Doze;
    button.VisibilityChanged += Doze;
    return button;
  }

  /// <summary>Once is enough: until somebody lays it out again there is nothing more to press.</summary>
  public static Button OnlyOnce(this Button button) {
    button.Pressed += () => button.Disabled = true;
    return button;
  }

  /// <summary>Button with a miniature instead of a flat icon.</summary>
  public static Button TokenButton(string text, string variation, string token, int size, Action? pressed = null, string? tooltip = null, Color? color = null) {
    var button = Button(text, variation, pressed, tooltip: tooltip);
    button.Dress(PortraitStudio.Token(token, color), size);
    return button;
  }

  /// <summary>Puts a picture in its own colors on a button.</summary>
  public static void Dress(this Button button, Texture2D picture, int size) {
    button.Icon = picture;
    button.AddThemeConstantOverride("icon_max_width", size);
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "focus"]) button.AddThemeColorOverride($"icon_{state}_color", Colors.White);
    button.AddThemeColorOverride("icon_disabled_color", new Color(1f, 1f, 1f, 0.45f));
  }

  /// <summary>Button that stays down until it is pressed again.</summary>
  public static Button Toggle(string text, string variation, Action<bool> toggled, string? icon = null, string? tooltip = null) {
    var button = Button(text, variation, icon: icon, tooltip: tooltip);
    button.ToggleMode = true;
    button.Toggled += on => {
      SoundManager.Instance?.PlayClick();
      toggled(on);
    };
    return button;
  }

  /// <summary>A box to tick. Whoever only wants to show how things are uses <c>SetPressedNoSignal</c>.</summary>
  public static CheckBox Check(string text, Action<bool> toggled, string tooltip = "") {
    var box = new CheckBox { Text = text, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
    box.Toggled += on => toggled(on);
    return box;
  }

  /// <summary>A button with a list of things below it, one of which counts.</summary>
  /// <param name="options">What is on the list, and the number of each.</param>
  /// <param name="chosen">Called with the number of what somebody takes.</param>
  /// <param name="width">The least room that it takes.</param>
  public static OptionButton Choice(IEnumerable<(string Name, int Id)> options, Action<int> chosen, float width = 0f) {
    var button = new OptionButton { FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand, CustomMinimumSize = new Vector2(width, 0f) };
    foreach (var (name, id) in options) button.AddItem(name, id);
    button.Select(0);
    button.ItemSelected += item => {
      SoundManager.Instance?.PlayClick();
      chosen(button.GetItemId((int)item));
    };
    return button;
  }

  /// <summary>Shows one of the things on the list, if it's there.</summary>
  public static void Choose(this OptionButton button, int id) {
    var index = button.GetItemIndex(id);
    if (index >= 0) button.Select(index);
  }

  public static Button IconButton(string icon, Action pressed, string tooltip) {
    var button = Button("", "IconButton", pressed, icon, tooltip);
    button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    return button;
  }

  /// <summary>An icon that takes no more room than it's given, for a corner where a whole button would stick out.</summary>
  /// <param name="icon">Which one.</param>
  /// <param name="side">The room there is.</param>
  /// <param name="face">What it has behind it while the pointer is on it.</param>
  /// <param name="pressed">What it does.</param>
  /// <param name="tooltip">What it does, in words.</param>
  public static Button CornerButton(string icon, float side, Color face, Action pressed, string tooltip) {
    var button = IconButton(icon, pressed, tooltip);
    foreach (var (state, color) in ((string, Color)[])[("normal", Colors.Transparent), ("hover", face), ("pressed", face.Darkened(0.12f)), ("hover_pressed", face.Darkened(0.12f))])
      button.AddThemeStyleboxOverride(state, new CarvedBox { Face = color, Cut = side * 0.24f, Bevel = 0f, Depth = 0f });
    button.AddThemeConstantOverride("icon_max_width", Mathf.RoundToInt(side * 0.62f));
    button.IconAlignment = HorizontalAlignment.Center;
    button.CustomMinimumSize = new Vector2(side, side);
    // Until it is on the screen it measures itself with the look of any other button, and by itself it never gets smaller.
    button.Ready += () => button.Size = button.CustomMinimumSize;
    return button;
  }
}
