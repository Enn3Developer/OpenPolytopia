namespace OpenPolytopia;

using System;
using Godot;

/// <summary>What is going on, as far as the music is concerned.</summary>
public enum Mood {
  Silence,
  Menu,
  Match,
  War,
  Victory,
  Defeat,
}

/// <summary>
/// The band in the corner of the room: plays what suits the moment and lets one tune fade into the next. It is always
/// in the tree, so that the music goes on from screen to screen, see <c>project.godot</c>. It looks out of the window only
/// when it needs another tune: nobody stops in the middle of one because it's getting dark.
/// </summary>
public partial class MusicPlayer : Node {
  private const string FOLDER = "res://assets/music/";
  private const float FADE_SECONDS = 2.5f;
  private const float QUIET_DB = -50f;
  /// <summary>Between two tunes of a match only the board is heard for a while; in the menus there is no board.</summary>
  private const double BREAK_SECONDS = 12.0, MENU_BREAK_SECONDS = 4.0;
  /// <summary>How many times a tune with a loop goes round before it leaves room for the others, if there are any.</summary>
  private const int ROUNDS = 2;

  private static readonly StringName _bus = "Music";

  private readonly AudioStreamPlayer[] _players = [new() { Bus = _bus }, new() { Bus = _bus }];
  private readonly Playlist _playlist = new();
  private readonly Timer _round = new() { OneShot = true };

  private int _current;
  private int _rounds;
  private string? _loading;
  private double _break;
  private Tween? _fade;

  public static MusicPlayer? Instance { get; private set; }

  public Mood Mood { get; private set; }

  /// <summary>The name of the tune that is playing; empty while only the board is heard.</summary>
  public string Title { get; private set; } = "";

  /// <summary>Raised when a tune begins and when it is over.</summary>
  public event Action? TitleChanged;

  /// <summary>
  /// The files that can be played in each mood. A tune that has a loop goes on until the mood changes, or until another one
  /// is due. Those of the night and of the holidays are in <see cref="Moment"/>.
  /// </summary>
  internal static string[] TunesFor(Mood mood, Moment moment = default) => mood switch {
    Mood.Menu => [.. moment.Tunes, "opening_the_box"],
    Mood.Match => [.. moment.Tunes, "one_more_turn", "firewood", "the_painted_sea"],
    Mood.War => ["splinters"],
    Mood.Victory => ["last_piece_standing"],
    Mood.Defeat => ["back_in_the_box"],
    _ => [],
  };

  internal static string PathOf(string tune) => $"{FOLDER}{tune}.wav";

  /// <summary>What a tune calls itself, or the name of its file when it doesn't say.</summary>
  internal static string TitleOf(AudioStream tune) =>
    tune is AudioStreamWav wav && wav.Tags.TryGetValue("title", out var title) && title.AsString() is { Length: > 0 } name
      ? name
      : tune.ResourcePath.GetFile().GetBaseName().Capitalize();

  public override void _EnterTree() => Instance ??= this;

  public override void _Ready() {
    foreach (var player in _players) AddChild(player);
    foreach (var player in _players) player.Finished += () => OnFinished(player);
    AddChild(_round);
    _round.Timeout += OnRound;
    SetProcess(false);
  }

  public override void _ExitTree() {
    if (Instance == this) Instance = null;
  }

  public override void _Process(double delta) {
    if (_loading is { } path) {
      if (ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InProgress) return;
      _loading = null;
      if (ResourceLoader.LoadThreadedGet(path) is AudioStream tune) FadeTo(tune);
    }
    else if (_break > 0.0) {
      _break -= delta;
      if (_break <= 0.0) PickTune();
    }
    SetProcess(_loading != null || _break > 0.0);
  }

  public void Play(Mood mood) {
    if (Mood == mood) return;
    Mood = mood;
    _break = 0.0;
    PickTune();
  }

  private void PickTune() {
    if (_playlist.Next(Mood, Moment.Now) is not { } tune) {
      FadeTo(null);
      return;
    }
    var path = PathOf(tune);
    if (!ResourceLoader.Exists(path)) {
      GD.PushWarning($"Tune not found: {path}");
      return;
    }
    _loading = path;
    ResourceLoader.LoadThreadedRequest(path);
    SetProcess(true);
  }

  /// <summary>Starts a tune while the one before it goes away; null leaves silence behind.</summary>
  private void FadeTo(AudioStream? tune) {
    Announce(tune);
    var (old, next) = (_players[_current], _players[1 - _current]);
    _current = 1 - _current;
    _fade?.Kill();
    next.Stop();
    (next.Stream, next.VolumeDb) = (tune, old.Playing ? QUIET_DB : 0f);
    if (old.Playing) {
      _fade = CreateTween().SetParallel();
      _fade.TweenProperty(old, "volume_db", QUIET_DB, FADE_SECONDS).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
      _fade.TweenCallback(Callable.From(old.Stop)).SetDelay(FADE_SECONDS);
      _fade.TweenProperty(next, "volume_db", 0f, FADE_SECONDS * 0.6f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }
    if (tune != null) next.Play();
    _rounds = 0;
    if (tune is AudioStreamWav { LoopMode: not AudioStreamWav.LoopModeEnum.Disabled }) _round.Start(tune.GetLength());
    else _round.Stop();
  }

  /// <summary>A tune with a loop is back at its beginning, which is the only place where it can stop without being cut off.</summary>
  internal void OnRound() {
    var player = _players[_current];
    if (_loading != null || player.Stream is not { } tune) return;
    // The clock of the music and the one of the game never quite agree.
    var (at, length) = (player.GetPlaybackPosition(), tune.GetLength());
    if (at < length * 0.5 && ++_rounds >= ROUNDS && _playlist.HasMore(Mood, Moment.Now)) {
      FadeTo(null);
      Rest();
    }
    else _round.Start(Math.Max(0.05, length - at));
  }

  private void OnFinished(AudioStreamPlayer player) {
    if (player != _players[_current]) return;
    Announce(null);
    if (Mood is Mood.Match or Mood.War or Mood.Menu) Rest();
  }

  private void Rest() {
    _break = Mood == Mood.Menu ? MENU_BREAK_SECONDS : BREAK_SECONDS;
    SetProcess(true);
  }

  private void Announce(AudioStream? tune) {
    Title = tune == null ? "" : TitleOf(tune);
    TitleChanged?.Invoke();
  }
}

/// <summary>Tells a war from a skirmish: it takes some fights close to each other to begin, and quiet turns to end.</summary>
public sealed class WarDrums {
  private const int WAR = 3;
  private const int TENSEST = 6;
  private const int RELIEF = 2;

  private int _tension;

  public bool War { get; private set; }

  /// <summary>Somebody fought with the player.</summary>
  /// <param name="weight">1 for a blow, more for what hurts more.</param>
  public void Fight(int weight = 1) {
    _tension = Math.Min(TENSEST, _tension + weight);
    War |= _tension >= WAR;
  }

  /// <summary>Another turn of the player begins.</summary>
  public void NewTurn() {
    _tension = Math.Max(0, _tension - RELIEF);
    War &= _tension > 0;
  }
}
