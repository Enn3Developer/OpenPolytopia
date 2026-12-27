namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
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
  /// <summary>The record that somebody has chosen, as long as it isn't over.</summary>
  private string? _requested;
  /// <summary>What has to be heard first in a match that has just begun.</summary>
  internal string? Opening { get; private set; }
  private string? _loading;
  private double _break;
  private Tween? _fade;

  public static MusicPlayer? Instance { get; private set; }

  public Mood Mood { get; private set; }

  /// <summary>The name of the tune that is playing; empty while only the board is heard.</summary>
  public string Title { get; private set; } = "";

  /// <summary>The record on the gramophone; null while only the board is heard.</summary>
  internal Record? Now { get; private set; }

  /// <summary>Raised when a tune begins and when it is over.</summary>
  public event Action? TitleChanged;

  /// <summary>Who sits at the table, the player first: every tribe brings its own music.</summary>
  public IReadOnlyList<TribeType> Company { get; private set; } = [];

  /// <summary>
  /// Somebody sits down for a match, and everybody else is there: it begins with the music of whoever plays. When the same people only change
  /// seats, because they share a computer, the band just goes on.
  /// </summary>
  public void Welcome(IEnumerable<TribeType> company) {
    var before = Company;
    Company = [.. company.Distinct()];
    if (Mood is Mood.Match or Mood.War && Company.ToHashSet().SetEquals(before)) return;
    Opening = Company.Count > 0 ? Records.TuneOf(Company[0]) : null;
  }

  /// <summary>
  /// The files that can be played in each mood. A tune that has a loop goes on until the mood changes, or until another one
  /// is due. Those of the night and of the holidays are in <see cref="Moment"/>. Records that the player has put away are never played
  /// unless somebody asks for them.
  /// </summary>
  internal static string[] TunesFor(Mood mood, Moment moment = default, IReadOnlyList<TribeType>? company = null) {
    string[] tunes = mood switch {
      Mood.Menu => [.. moment.Tunes, Records.THEME],
      Mood.Match => [.. moment.Tunes, "one_more_turn", "firewood", "the_painted_sea", .. (company ?? []).Select(Records.TuneOf)],
      Mood.War => [Records.WAR],
      Mood.Victory => [Records.VICTORY],
      Mood.Defeat => [Records.DEFEAT],
      _ => [],
    };
    return Settings.Instance is { PutAway: { Length: > 0 } away } ? [.. tunes.Except(away)] : tunes;
  }

  internal static string PathOf(string tune) => ResourceLoader.Exists($"{FOLDER}{tune}.ogg") ? $"{FOLDER}{tune}.ogg" : $"{FOLDER}{tune}.wav";

  /// <summary>What a tune calls itself, or the name of its file when it doesn't say.</summary>
  internal static string TitleOf(AudioStream tune) {
    var tags = tune switch { AudioStreamWav wav => wav.Tags, AudioStreamOggVorbis ogg => ogg.Tags, _ => [] };
    return tags.TryGetValue("title", out var title) && title.AsString() is { Length: > 0 } name ? name : tune.ResourcePath.GetFile().GetBaseName().Capitalize();
  }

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
    // Whoever has asked for a record wants to hear all of it: only the end of the match is more important.
    if (_requested != null && mood is not (Mood.Victory or Mood.Defeat or Mood.Silence)) return;
    // There can be a war without music for it.
    if (mood == Mood.War && TunesFor(mood).Length == 0) return;
    _requested = null;
    _break = 0.0;
    PickTune();
  }

  /// <summary>Puts on a record that somebody has chosen.</summary>
  internal void PutOn(Record record) {
    (_requested, _break) = (record.Tune, 0.0);
    _playlist.Hear(record.Tune);
    Load(record.Tune);
  }

  /// <summary>Whatever is playing has been heard enough.</summary>
  public void Skip() {
    (_requested, _break) = (null, 0.0);
    // Not every moment has a second record. Then it's any other one that hasn't been put away, except for those that tell how a match has ended.
    if (Now is { } now && TunesFor(Mood, Moment.Now, Company).All(tune => tune == now.Tune) && Records.ALL.Where(record =>
          record != now && record.Tune is not (Records.VICTORY or Records.DEFEAT) && Settings.Instance?.PutAway.Contains(record.Tune) != true).ToArray() is { Length: > 0 } others)
      PutOn(others[Random.Shared.Next(others.Length)]);
    else PickTune();
  }

  private void PickTune() {
    if (Mood == Mood.Match && Opening is { } first) {
      Opening = null;
      if (TunesFor(Mood, Moment.Now, Company).Contains(first)) {
        _playlist.Hear(first);
        Load(first);
        return;
      }
    }
    if (_playlist.Next(Mood, Moment.Now, Company) is { } tune) {
      Load(tune);
      return;
    }
    // One that is still being fetched comes too late.
    _loading = null;
    FadeTo(null);
  }

  private void Load(string tune) {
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
  internal void FadeTo(AudioStream? tune) {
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
    if (at < length * 0.5 && ++_rounds >= ROUNDS && (_requested != null || _playlist.HasMore(Mood, Moment.Now, Company))) {
      FadeTo(null);
      Rest();
    }
    else _round.Start(Math.Max(0.05, length - at));
  }

  private void OnFinished(AudioStreamPlayer player) {
    if (player != _players[_current]) return;
    Announce(null);
    if (Mood is Mood.Match or Mood.War or Mood.Menu || _requested != null) Rest();
  }

  private void Rest() {
    _requested = null;
    _break = Mood == Mood.Menu ? MENU_BREAK_SECONDS : BREAK_SECONDS;
    SetProcess(true);
  }

  private void Announce(AudioStream? tune) {
    Now = tune == null ? null : Records.Find(tune.ResourcePath.GetFile().GetBaseName());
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
