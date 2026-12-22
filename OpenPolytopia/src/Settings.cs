namespace OpenPolytopia;

using System;
using Common;
using Godot;

/// <summary>
/// What the player has chosen for this computer: volumes, window, camera, favorite tribe. Everything is applied as soon
/// as it changes and kept in <c>user://settings.cfg</c>. It is always in the tree, see <c>project.godot</c>.
/// </summary>
public partial class Settings : Node {
  private const string FILE = "user://settings.cfg";
  private const string SOUND = "sound", VIEW = "view", PLAYER = "player";
  private const float SILENCE_DB = -80f;
  private const float LIGHTER_SCALE = 0.8f;
  /// <summary>Sliders change many times a second, the file only needs the last value.</summary>
  private const double SAVE_DELAY = 0.5;

  private static readonly StringName _musicBus = "Music", _effectsBus = "Effects", _masterBus = "Master";

  private readonly ConfigFile _file = new();
  private double _unsaved;

  public static Settings? Instance { get; private set; }

  /// <summary>Raised after anything has changed.</summary>
  public event Action? Changed;

  /// <summary>Volume of the music, from 0 to 1.</summary>
  public float Music {
    get => Volume("music", 0.75f);
    set => Keep(SOUND, "music", Mathf.Clamp(value, 0f, 1f));
  }

  /// <summary>Volume of everything else, from 0 to 1.</summary>
  public float Effects {
    get => Volume("effects", 0.8f);
    set => Keep(SOUND, "effects", Mathf.Clamp(value, 0f, 1f));
  }

  public bool Muted {
    get => _file.GetValue(SOUND, "muted", false).AsBool();
    set => Keep(SOUND, "muted", value);
  }

  /// <summary>Asks the window itself, because there are other ways to make it as big as the screen.</summary>
  public bool Fullscreen {
    get => DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
    set {
      if (value != Fullscreen) DisplayServer.WindowSetMode(value ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
      Keep(VIEW, "fullscreen", value);
    }
  }

  /// <summary>Whether shadows and smooth edges are left out, for computers that would be slow with them.</summary>
  public bool Lighter {
    get => _file.GetValue(VIEW, "lighter", false).AsBool();
    set {
      Keep(VIEW, "lighter", value);
      SetQuality();
    }
  }

  /// <summary>Whether the camera goes where the other players act.</summary>
  public bool Follow {
    get => _file.GetValue(VIEW, "follow", true).AsBool();
    set => Keep(VIEW, "follow", value);
  }

  /// <summary>The tribe played last.</summary>
  public TribeType Tribe {
    get => (TribeType)_file.GetValue(PLAYER, "tribe", 0).AsInt32() is var tribe && Enum.IsDefined(tribe) ? tribe : TribeType.Imperius;
    set => Keep(PLAYER, "tribe", (int)value);
  }

  public override void _EnterTree() {
    Instance ??= this;
    SetProcess(false);
    _file.Load(FILE);
    SetVolumes();
    SetQuality();
    if (_file.GetValue(VIEW, "fullscreen", false).AsBool()) Fullscreen = true;
  }

  public override void _ExitTree() {
    if (IsProcessing()) Save();
    if (Instance == this) Instance = null;
  }

  public override void _Process(double delta) {
    _unsaved += delta;
    if (_unsaved >= SAVE_DELAY) Save();
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: false, MetaPressed: false } key) return;
    if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
    switch (key.Keycode) {
      case Key.M when !key.AltPressed: Muted = !Muted; break;
      case Key.F11: Fullscreen = !Fullscreen; break;
      default: return;
    }
    SoundManager.Instance?.PlayClick();
    GetViewport().SetInputAsHandled();
  }

  private float Volume(string key, float usual) =>
    (float)_file.GetValue(SOUND, key, usual).AsDouble() is var volume && float.IsFinite(volume) ? Mathf.Clamp(volume, 0f, 1f) : usual;

  private void Keep(string section, string key, Variant value) {
    _file.SetValue(section, key, value);
    _unsaved = 0.0;
    SetProcess(true);
    SetVolumes();
    Changed?.Invoke();
  }

  private void Save() {
    SetProcess(false);
    if (_file.Save(FILE) is var error && error != Error.Ok) GD.PushWarning($"Cannot save the settings: {error}");
  }

  /// <summary>Shadows are up to whoever owns the lamp, see <see cref="BoardRenderer"/>.</summary>
  private void SetQuality() {
    var window = GetTree().Root;
    window.Msaa3D = Lighter ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa4X;
    window.Scaling3DScale = Lighter ? LIGHTER_SCALE : 1f;
  }

  private void SetVolumes() {
    SetVolume(_musicBus, Music);
    SetVolume(_effectsBus, Effects);
    if (AudioServer.GetBusIndex(_masterBus) is >= 0 and var master) AudioServer.SetBusMute(master, Muted);
  }

  /// <summary>Ears hear volumes in proportion: half way on the slider has to sound like half.</summary>
  private static void SetVolume(StringName bus, float volume) {
    if (AudioServer.GetBusIndex(bus) is not (>= 0 and var index)) return;
    AudioServer.SetBusVolumeDb(index, volume <= 0f ? SILENCE_DB : Mathf.LinearToDb(volume * volume));
  }
}
