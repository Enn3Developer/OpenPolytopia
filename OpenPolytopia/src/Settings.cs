namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Updates;

/// <summary>
/// What the player has chosen for this computer: volumes, window, camera, favorite tribe. Everything is applied as soon
/// as it changes and kept in <c>user://settings.cfg</c>. It is always in the tree, see <c>project.godot</c>.
/// </summary>
public partial class Settings : Node {
  private const string FILE = "user://settings.cfg";
  private const string SOUND = "sound", VIEW = "view", PLAYER = "player", TABLE = "table", HOME = "home", LOOK = "look", KEYS = "keys";
  private const float SILENCE_DB = -80f;
  private const int MOST_FRIENDS = 4;
  private const float LIGHTER_SCALE = 0.8f;
  /// <summary>Sliders change many times a second, the file only needs the last value.</summary>
  private const double SAVE_DELAY = 0.5;
  /// <summary>The longest that the game waits for .NET before it closes.</summary>
  private const int LAST_WAIT = 1000;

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

  /// <summary>Records that stay in their sleeves unless somebody asks for them, by the name of their files.</summary>
  public string[] PutAway {
    get => _file.GetValue(SOUND, "put_away", Array.Empty<string>()).AsStringArray();
    set => Keep(SOUND, "put_away", value);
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

  /// <summary>Whether it's always the same time of the day on the table, or the one that it is outside.</summary>
  public TableLight Light {
    get => (TableLight)_file.GetValue(VIEW, "light", 0).AsInt32() is var light && Enum.IsDefined(light) ? light : TableLight.LikeOutside;
    set => Keep(VIEW, "light", (int)value);
  }

  /// <summary>The cloth on the table, and what stands on it.</summary>
  internal TableLook Look {
    get {
      int Kept(string key, int usual) => _file.GetValue(LOOK, key, usual).AsInt32();
      var usual = TableLook.Usual;
      return TableLook.From(Kept("cloth", usual.Cloth), Kept("weave", (int)usual.Weave), Kept("drink", (int)usual.Drink), Kept("plant", (int)usual.Plant), Kept("cat", (int)usual.Cat));
    }
    set {
      if (value == Look) return;
      foreach (var (key, kept) in ((string, int)[])[("cloth", value.Cloth), ("weave", (int)value.Weave), ("drink", (int)value.Drink), ("plant", (int)value.Plant)]) _file.SetValue(LOOK, key, kept);
      Keep(LOOK, "cat", (int)value.Cat);
    }
  }

  /// <summary>Whether the camera goes where the other players act.</summary>
  public bool Follow {
    get => _file.GetValue(VIEW, "follow", true).AsBool();
    set => Keep(VIEW, "follow", value);
  }

  /// <summary>Whether the bots are allowed to say something during a match.</summary>
  public bool BotsTalk {
    get => _file.GetValue(PLAYER, "bots_talk", true).AsBool();
    set => Keep(PLAYER, "bots_talk", value);
  }

  /// <summary>The day that the calendar of the lobby showed last, see <see cref="DateOnly.DayNumber"/>.</summary>
  public int LastDay {
    get => _file.GetValue(PLAYER, "last_day", 0).AsInt32() is var day && day >= 0 && day <= DateOnly.MaxValue.DayNumber ? day : 0;
    set => Keep(PLAYER, "last_day", value);
  }

  /// <summary>What to do with new versions of the game.</summary>
  public Habit Updates {
    get => (Habit)_file.GetValue(PLAYER, "updates", 0).AsInt32() is var habit && Enum.IsDefined(habit) ? habit : Habit.OnTheirOwn;
    set => Keep(PLAYER, "updates", (int)value);
  }

  /// <summary>The last issue of the <see cref="Gazette"/> that has been read.</summary>
  public int LastIssue {
    get => _file.GetValue(PLAYER, "last_issue", 0).AsInt32();
    set => Keep(PLAYER, "last_issue", value);
  }

  /// <summary>The key that the player wants for something; null as long as they haven't said a word about it.</summary>
  internal Key? KeyFor(Shortcut shortcut) => _file.HasSectionKey(KEYS, shortcut.ToString()) ? (Key)_file.GetValue(KEYS, shortcut.ToString()).AsInt64() : null;
  internal void KeepKey(Shortcut shortcut, Key key) => Keep(KEYS, shortcut.ToString(), (long)key);

  /// <summary>Who has played at this computer lately, the last one first.</summary>
  public string[] Friends {
    get => _file.GetValue(HOME, "friends", Array.Empty<string>()).AsStringArray();
    private set => Keep(HOME, "friends", value);
  }

  /// <summary>Remembers somebody who sat down at this computer: next time their name is already there.</summary>
  public void Meet(string friend) => Friends = [friend, .. Friends.Where(known => !known.Equals(friend, StringComparison.OrdinalIgnoreCase)).Take(MOST_FRIENDS - 1)];

  /// <summary>The tribe played last.</summary>
  public TribeType Tribe {
    get => (TribeType)_file.GetValue(PLAYER, "tribe", 0).AsInt32() is var tribe && Enum.IsDefined(tribe) ? tribe : TribeType.Imperius;
    set => Keep(PLAYER, "tribe", (int)value);
  }

  /// <summary>Whether the player is playing on this computer: one sets the table differently for bots and for friends.</summary>
  public bool AtHome { get; set; }
  private string TableSection => AtHome ? HOME : TABLE;

  /// <summary>The difficulty of the last bot that the player added.</summary>
  public byte BotDifficulty {
    get => (byte)Number("bots", 2, 1, 4);
    set => Keep(TableSection, "bots", (int)value);
  }

  /// <summary>The rules of the last table that the player set: the next one starts from them. Only at home a match can do without a clock.</summary>
  public TableRules Table {
    get {
      var size = Number("size", 14, LobbyRules.MIN_WORLD_SIZE, LobbyRules.MAX_WORLD_SIZE);
      var teams = (byte)Number("teams", 0, 0, LobbyRules.MAX_TEAMS);
      var slowest = AtHome ? TurnTimerMode.None : TurnTimerMode.Daily;
      return new TableRules {
        Map = (MapType)Number("map", 0, 0, (uint)Enum.GetValues<MapType>().Length - 1), WorldSize = size,
        MaxPlayers = Math.Min(Number("seats", 4, LobbyRules.MIN_PLAYERS, LobbyRules.MaxPlayersFor(LobbyRules.MAX_WORLD_SIZE)), LobbyRules.MaxPlayersFor(size)),
        Mode = (GameMode)Number("mode", 0, 0, (uint)Enum.GetValues<GameMode>().Length - 1),
        Timer = (TurnTimerMode)Number("timer", (uint)(AtHome ? TurnTimerMode.None : TurnTimerMode.Live), 0, (uint)slowest),
        Draft = (TribeDraft)Number("draft", 0, 0, (uint)Enum.GetValues<TribeDraft>().Length - 1), Teams = LobbyRules.IsValidTeams(teams) ? teams : (byte)0,
        HasFog = _file.GetValue(TableSection, "fog", true).AsBool(), AllowsSpectators = _file.GetValue(TableSection, "spectators", true).AsBool(),
        House = (HouseRules)Number("house", 0, 0, (uint)House.ALL),
      };
    }
  }

  /// <summary>Remembers the rules that the player has just chosen, but not the seed: the same map every time would be boring.</summary>
  public void KeepTable(TableRules rules) {
    foreach (var (key, value) in ((string, uint)[])[("map", (uint)rules.Map), ("size", rules.WorldSize), ("seats", rules.MaxPlayers), ("mode", (uint)rules.Mode),
      ("timer", (uint)rules.Timer), ("draft", (uint)rules.Draft), ("teams", rules.Teams), ("house", (uint)rules.House)]) _file.SetValue(TableSection, key, value);
    _file.SetValue(TableSection, "fog", rules.HasFog);
    Keep(TableSection, "spectators", rules.AllowsSpectators);
  }

  private uint Number(string key, uint usual, uint least, uint most) => _file.GetValue(TableSection, key, usual).AsUInt32() is var value && value >= least && value <= most ? value : usual;

  public override void _EnterTree() {
    Instance ??= this;
    SetProcess(false);
    Greet(areNew: _file.Load(FILE) != Error.Ok && Profiles.All.Count == 0);
    SetVolumes();
    SetQuality();
    if (_file.GetValue(VIEW, "fullscreen", false).AsBool()) Fullscreen = true;
  }

  public override void _ExitTree() {
    if (IsProcessing()) Save();
    if (Instance == this) Instance = null;
    // Nobody leaves the game after this. .NET lets go of what has been thrown away in a thread of its own, and if Godot is
    // gone by then the game crashes on its way out: better to do it now. It never takes long, but a game that doesn't close
    // would be worse.
    GC.Collect();
    Task.Run(GC.WaitForPendingFinalizers).Wait(LAST_WAIT); // cspell:ignore Finalizers
  }

  public override void _Process(double delta) {
    _unsaved += delta;
    if (_unsaved >= SAVE_DELAY) Save();
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: false, MetaPressed: false } key) return;
    if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
    switch (Shortcuts.Meant(key)) {
      case Shortcut.Sound: Muted = !Muted; break;
      case Shortcut.FullScreen: Fullscreen = !Fullscreen; break;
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
    // Somebody else is playing meanwhile, and these are their settings.
    if (Postman.IsAtWork) return;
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
