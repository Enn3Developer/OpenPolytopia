namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Window with the few things that can be adjusted, and the keys worth knowing next to them.</summary>
internal sealed partial class SettingsWindow : Control {
  private const float SLIDER_WIDTH = 290f;

  private static readonly (TableLight Light, string Name)[] _lights = [
    (TableLight.LikeOutside, "Like outside"), (TableLight.Day, "Day"), (TableLight.Evening, "Evening"), (TableLight.Night, "Night"),
  ];
  private static readonly (KeyCap Key, string Meaning)[] _keys = [
    (Shortcut.NextUnit, "Next unit that can act"),
    (Shortcut.EndTurn, "End the turn"),
    (Shortcut.Technologies, "Technologies"),
    (Shortcut.Map, "Map"),
    (Shortcut.Capital, "Go to your capital"),
    (Shortcut.Picture, "Take a picture of the table"),
    (Shortcut.Token, "Throw a token on the table"),
    (Shortcut.Advice, "Ask a bot for advice"),
    ("Alt + click", "Point at a tile for the others"),
    (Shortcut.Rulebook, "The rulebook"),
    (Shortcut.Sound, "Sound on and off"),
    (Shortcut.FullScreen, "Full screen on and off"),
    ("Esc", "Go back"),
  ];

  private HSlider _music = null!, _effects = null!;
  private CheckBox _silence = null!, _fullscreen = null!, _lighter = null!, _follow = null!, _botsTalk = null!, _notes = null!;
  private OptionButton _light = null!;
  private Label _playing = null!;
  private Control _stage = null!;
  private bool _reading;

  private readonly RecordShelf _shelf = new();
  private readonly List<KeyButton> _caps = [];
  private Label _keyNote = null!;
  private Button _usualKeys = null!;
  private WorkbenchWindow? _bench;

  /// <summary>Whoever has a workbench already opens that one. The others get one when somebody asks for it.</summary>
  public Action? BenchAsked { get; set; }

  /// <summary>Whoever has one already shares it. The others get one when somebody asks for it.</summary>
  private ParcelWindow? _parcel;

  public SettingsWindow() : this(null) { }

  /// <param name="parcel">The window about new versions, where there is one already.</param>
  public SettingsWindow(ParcelWindow? parcel) => (MouseFilter, _parcel) = (MouseFilterEnum.Ignore, parcel);

  public bool Shown => _stage.Visible || _shelf.Shown || _bench is { Shown: true };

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
    _lighter.TooltipText = "For slower computers";
    _follow = Check("Follow what the others do", on => Settings.Instance!.Follow = on);
    _light = new OptionButton { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(SLIDER_WIDTH, 0f) };
    foreach (var (light, name) in _lights) _light.AddItem(name, (int)light);
    _light.ItemSelected += item => {
      Settings.Instance!.Light = (TableLight)_light.GetItemId((int)item);
      SoundManager.Instance?.PlayClick();
    };
    _botsTalk = Check("Let the bots talk", on => Settings.Instance!.BotsTalk = on);
    _notes = Check("Notes for beginners", on => Settings.Instance!.Notes = on);
    _playing = Ui.Text("", "Caption");
    var records = Ui.Button("Records", "SmallButton", OpenRecords);
    _playing.ClipText = true;
    var music = Ui.Column(2, _music, Ui.Row(8, _playing.Grow(), records));
    var choices = Ui.Column(17, Line("note", "Music", music), Line("bell", "Effects", _effects), Line("torch", "Light", _light), Line("bucket", "Pieces", Ui.Button("Make them yours", "SmallButton", OpenBench)), Ui.Rule());
    var ticks = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
    ticks.AddThemeConstantOverride("h_separation", 22);
    ticks.AddThemeConstantOverride("v_separation", 8);
    foreach (var tick in (CheckBox[])[_silence, _follow, _fullscreen, _botsTalk, _lighter, _notes]) ticks.AddChild(tick);
    choices.AddChild(ticks);

    var keys = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
    keys.AddThemeConstantOverride("h_separation", 14);
    keys.AddThemeConstantOverride("v_separation", 5);
    foreach (var (key, meaning) in _keys) {
      keys.AddChild(CapOf(key));
      keys.AddChild(Ui.Text(meaning));
    }
    // One of them says what has just happened, the other one undoes all of it.
    _keyNote = Ui.Text("Click a key to change it", "Caption");
    _usualKeys = Ui.Button("As they were", "SmallButton", () => {
      Shortcuts.Reset();
      WriteKeys("");
    });
    var underKeys = Ui.Row(8, _keyNote.Grow(), _usualKeys);
    underKeys.CustomMinimumSize = new Vector2(0f, 34f);

    var quit = Ui.Button("Quit the game", "QuietButton", () => GetTree().Quit());
    var gazette = new Gazette();
    var news = Ui.Button("What's new", "QuietButton", () => {
      Close();
      gazette.Open();
    });
    var updates = Ui.Button("Updates", "QuietButton", () => {
      Close();
      if (_parcel == null) {
        AddChild(_parcel = new ParcelWindow());
        _parcel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
      }
      _parcel.Open();
    });
    // On a phone somebody else looks after that.
    updates.Visible = !OS.HasFeature("mobile");
    var done = Ui.Button("Done", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 50f);
    _stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(18,
      Ui.NamePlate(Ui.Text("Settings"), 56f, centered: true, room: 6f),
      Ui.Row(26, choices, Ui.Panel("Inset", Ui.Column(8, keys, underKeys))),
      Ui.Row(12, quit, news, updates, new Control().Grow(), done))), Close);
    foreach (var layer in (Control[])[_stage, gazette, _shelf]) {
      AddChild(layer);
      layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
  }

  public override void _Input(InputEvent @event) {
    if (!_stage.Visible || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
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
    WriteKeys("");
    _stage.Visible = true;
  }

  /// <summary>Goes to the shelf with the records.</summary>
  public void OpenRecords() {
    Close();
    _shelf.Open();
  }

  /// <summary>Goes to where pieces are painted, and tables are laid.</summary>
  private void OpenBench() {
    Close();
    if (BenchAsked is { } others) {
      others();
      return;
    }
    if (_bench == null) {
      AddChild(_bench = new WorkbenchWindow { IsLate = GetTree().CurrentScene is PolyGame });
      _bench.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
    _bench.Open((GetTree().CurrentScene as PolyGame)?.MyTribe ?? Settings.Instance?.Tribe ?? default);
  }

  private Control CapOf(KeyCap key) {
    if (key.Shortcut is not { } shortcut) {
      var pill = Ui.Pill(key.ToString(), UiTheme.Walnut);
      pill.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
      return pill;
    }
    var cap = new KeyButton(shortcut);
    cap.Changed += other => WriteKeys(other is { } moved ? $"They have changed places: {NameOf(moved)} is {Shortcuts.NameOf(moved)} now" : "");
    cap.Refused += refused => WriteKeys($"{Shortcuts.NameOf(refused)} is for looking around");
    _caps.Add(cap);
    return cap;
  }

  private static string NameOf(Shortcut shortcut) => Array.Find(_keys, line => line.Key.Shortcut == shortcut).Meaning;

  private void WriteKeys(string note) {
    foreach (var cap in _caps) cap.Write();
    _keyNote.Text = note.Length > 0 ? note : "Click a key to change it";
    _usualKeys.Visible = !Shortcuts.AreUsual;
  }

  public void Close() {
    if (!_stage.Visible) return;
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
    (_lighter.ButtonPressed, _follow.ButtonPressed, _botsTalk.ButtonPressed, _notes.ButtonPressed) = (settings.Lighter, settings.Follow, settings.BotsTalk, settings.Notes);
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
