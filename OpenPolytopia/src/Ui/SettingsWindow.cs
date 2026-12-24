namespace OpenPolytopia;

using System;
using Godot;

/// <summary>Window with the few things that can be adjusted, and the keys worth knowing next to them.</summary>
internal sealed partial class SettingsWindow : Control {
  private const float SLIDER_WIDTH = 190f;

  private static readonly (TableLight Light, string Name)[] _lights = [
    (TableLight.LikeOutside, "Like outside"), (TableLight.Day, "Day"), (TableLight.Evening, "Evening"), (TableLight.Night, "Night"),
  ];
  private static readonly (string Key, string Meaning)[] _keys = [
    ("Space", "Next unit that can act"),
    ("Enter", "End the turn"),
    ("T", "Technologies"),
    ("G", "Map"),
    ("C", "Go to your capital"),
    ("P", "Take a picture of the table"),
    ("E", "Throw a token on the table"),
    ("H", "Ask a bot for advice"),
    ("Alt", "Read the health of every unit"),
    ("Alt + click", "Point at a tile for the others"),
    ("F1 or ?", "The rulebook"),
    ("M", "Sound on and off"),
    ("F11", "Full screen on and off"),
    ("Esc", "Go back"),
  ];

  private HSlider _music = null!, _effects = null!;
  private CheckBox _silence = null!, _fullscreen = null!, _lighter = null!, _follow = null!, _numbers = null!, _botsTalk = null!, _notes = null!;
  private OptionButton _light = null!;
  private Label _playing = null!;
  private Control _stage = null!;
  private bool _reading;

  /// <summary>Whoever has one already shares it. The others get one when somebody asks for it.</summary>
  private ParcelWindow? _parcel;

  public SettingsWindow() : this(null) { }

  /// <param name="parcel">The window about new versions, where there is one already.</param>
  public SettingsWindow(ParcelWindow? parcel) => (MouseFilter, _parcel) = (MouseFilterEnum.Ignore, parcel);

  public bool Shown => _stage.Visible;

  public override void _Ready() {
    _music = Volume(value => Settings.Instance!.Music = value);
    _music.TooltipText = "Instruments from MuseScore_General by S. Christian Collins,\n" +
                         "made out of FluidR3 by Frank Wen and FluidR3Mono by Michael Cowgill";
    _effects = Volume(value => Settings.Instance!.Effects = value);
    _effects.TooltipText = "Pages, water, dishes and coins recorded by Voltiment555, rubberduck and Kenney";
    // A sample of what has just been chosen.
    _effects.DragEnded += _ => SoundManager.Instance?.PlayTrain();
    _silence = Check("Sound off", on => Settings.Instance!.Muted = on);
    _fullscreen = Check("Full screen", on => Settings.Instance!.Fullscreen = on);
    _lighter = Check("Lighter graphics", on => Settings.Instance!.Lighter = on);
    _lighter.TooltipText = "No shadows and rougher edges, for slower computers";
    _follow = Check("Follow what the others do", on => Settings.Instance!.Follow = on);
    _numbers = Check("Health in numbers", on => Settings.Instance!.Numbers = on);
    _numbers.TooltipText = "Always written on the units, and not only while you hold Alt";
    _light = new OptionButton { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(SLIDER_WIDTH, 0f) };
    foreach (var (light, name) in _lights) _light.AddItem(name, (int)light);
    _light.TooltipText = "The light on the table follows the hour of your computer, or stays as you like it";
    _light.ItemSelected += item => {
      Settings.Instance!.Light = (TableLight)_light.GetItemId((int)item);
      SoundManager.Instance?.PlayClick();
    };
    _botsTalk = Check("Let the bots talk", on => Settings.Instance!.BotsTalk = on);
    _notes = Check("Notes for beginners", on => Settings.Instance!.Notes = on);
    _notes.TooltipText = "A few words next to what can be done, until the end of a match";
    _playing = Ui.Text("", "Caption");
    var music = Ui.Column(2, _music, _playing);
    var choices = Ui.Column(13, Line("note", "Music", music), Line("bell", "Effects", _effects), Line("torch", "Light", _light), Ui.Rule(), _silence, _fullscreen, _lighter, _follow, _numbers, _botsTalk, _notes);

    var keys = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
    keys.AddThemeConstantOverride("h_separation", 14);
    keys.AddThemeConstantOverride("v_separation", 5);
    foreach (var (key, meaning) in _keys) {
      var cap = Ui.Pill(key, UiTheme.Walnut);
      cap.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
      keys.AddChild(cap);
      keys.AddChild(Ui.Text(meaning));
    }

    var quit = Ui.Button("Quit the game", "QuietButton", () => GetTree().Quit());
    var gazette = new Gazette();
    var news = Ui.Button("What's new", "QuietButton", () => {
      Close();
      gazette.Open();
    }, tooltip: "Read the Gazette again");
    var updates = Ui.Button("Updates", "QuietButton", () => {
      Close();
      if (_parcel == null) {
        AddChild(_parcel = new ParcelWindow());
        _parcel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
      }
      _parcel.Open();
    }, tooltip: "Whether new versions arrive on their own, and whether all the pieces are there");
    // On a phone somebody else looks after that.
    updates.Visible = !OS.HasFeature("mobile");
    var done = Ui.Button("Done", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 50f);
    _stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(18,
      Ui.NamePlate(Ui.Text("Settings"), 56f, centered: true, room: 6f),
      Ui.Row(26, choices, Ui.Panel("Inset", keys)),
      Ui.Row(12, quit, news, updates, new Control().Grow(), done))), Close);
    foreach (var layer in (Control[])[_stage, gazette]) {
      AddChild(layer);
      layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Close();
    GetViewport().SetInputAsHandled();
  }

  public void Open() {
    if (Settings.Instance is not { } settings) return;
    Read(settings);
    settings.Changed += Reread;
    if (MusicPlayer.Instance is { } band) {
      band.TitleChanged += ReadTitle;
      ReadTitle();
    }
    _stage.Visible = true;
  }

  public void Close() {
    if (!Shown) return;
    _stage.Visible = false;
    if (Settings.Instance is { } settings) settings.Changed -= Reread;
    if (MusicPlayer.Instance is { } band) band.TitleChanged -= ReadTitle;
  }

  public override void _ExitTree() {
    if (_stage != null) Close();
  }

  private void Reread() => Read(Settings.Instance!);

  private void Read(Settings settings) {
    _reading = true;
    (_music.Value, _effects.Value) = (settings.Music, settings.Effects);
    (_silence.ButtonPressed, _fullscreen.ButtonPressed) = (settings.Muted, settings.Fullscreen);
    (_lighter.ButtonPressed, _follow.ButtonPressed, _numbers.ButtonPressed) = (settings.Lighter, settings.Follow, settings.Numbers);
    (_botsTalk.ButtonPressed, _notes.ButtonPressed) = (settings.BotsTalk, settings.Notes);
    _light.Select(_light.GetItemIndex((int)settings.Light));
    _reading = false;
  }

  /// <summary>What is playing, for those who want to know; nothing at all in the breaks between two tunes.</summary>
  private void ReadTitle() {
    _playing.Text = MusicPlayer.Instance!.Title;
    _playing.Visible = _playing.Text.Length > 0;
  }

  private HSlider Volume(Action<float> changed) {
    var slider = new HSlider {
      MinValue = 0.0, MaxValue = 1.0, Step = 0.05, CustomMinimumSize = new Vector2(SLIDER_WIDTH, 30f),
      FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };
    slider.ValueChanged += value => {
      if (!_reading) changed((float)value);
    };
    return slider;
  }

  private CheckBox Check(string text, Action<bool> changed) {
    var box = new CheckBox { Text = text, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
    box.Toggled += on => {
      if (_reading) return;
      changed(on);
      SoundManager.Instance?.PlayClick();
    };
    return box;
  }

  private static HBoxContainer Line(string token, string name, Control control) {
    var text = Ui.Text(name, "Strong");
    text.CustomMinimumSize = new Vector2(66f, 0f);
    return Ui.Row(12, Ui.Token(token, 34f), text, control);
  }
}
