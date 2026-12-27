namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Network;
using Godot;
using Updates;

/// <summary>What there is to say about a new version of the game: everything that the parcel, its window and its sign show.</summary>
/// <param name="Update">How far it is.</param>
/// <param name="Habit">What the player has chosen.</param>
/// <param name="Obstacle">Why this copy can't replace itself.</param>
/// <param name="Version">The version that is running.</param>
/// <param name="IsWelcome">Whether the new one is put in place the next time that somebody opens the game.</param>
/// <param name="IsForeign">Whether the new one can't play together with this one.</param>
/// <param name="IsPlaying">Whether somebody is in the middle of a match.</param>
internal sealed record Delivery(UpdateStatus Update, Habit Habit, Obstacle Obstacle, string Version, bool IsWelcome = false, bool IsForeign = false, bool IsPlaying = false) {
  /// <summary>Whether there is a parcel on the table: something new, or something that has come back and nobody knows it yet. It doesn't go away while somebody has another look.</summary>
  public bool HasParcel => Update is { News: not null, IsRepair: false, Stage: not Stage.Resting, IsOldNews: false };
}

/// <summary>
/// Brings the new versions of the game. It's in the tree before everybody else, see <c>project.godot</c>, because sometimes the
/// game isn't started to play: a new version is tried without a window, or puts itself in the place of the old one. Everything
/// that it does for that is in the library, see <see cref="Updater"/> and <see cref="Handover"/>.
/// </summary>
internal sealed partial class Postman : Node {
  /// <summary>Seconds between a look at how far the update is and the next one.</summary>
  private const double GLANCE = 0.2;
  /// <summary>How many frames somebody has to have seen before the first screen counts.</summary>
  private const int SEEN = 3, UNSEEN = 30;
  private const string DOWNLOADS = "https://github.com/" + ReleaseNews.OUR_REPOSITORY + "/releases/latest";

  private static readonly string[] _scenes = ["res://src/Screens/StartScreen.tscn", "res://src/Screens/LobbyScreen.tscn", "res://src/Screens/MatchScreen.tscn"];

  public static Postman? Instance { get; private set; }

  /// <summary>Whether this copy of the game hasn't been started to play: then nobody opens anything, and nothing is saved.</summary>
  public static bool IsAtWork { get; private set; }

  private Installation? _game;
  private Handover? _handover;
  private Updater? _updater;
  private Rehearsal? _rehearsal;
  private IDisposable? _hold;
  private Task? _errand;
  private Delivery? _delivery;
  private Delivery _unknown = null!;
  private int _firstFrame = -1, _frames;
  private double _waited;
  private bool _isLeaving, _isPretending, _isKnown;

  /// <summary>There is something new to say. It's always the main thread that says it.</summary>
  internal event Action? Changed;

  internal Delivery Delivery => _delivery ?? _unknown;

  // The game starts --------------------------------------------------------------------------------------------------

  public override void _EnterTree() {
    if (Instance != null) return;
    Instance = this;
    SetProcess(false);
    _unknown = new Delivery(new UpdateStatus(Stage.Resting), Habit.OnTheirOwn, Obstacle.NotAPackage, ProjectSettings.GetSetting("application/config/version").AsString());
    // On a phone it's the store that looks after this.
    if (OS.HasFeature("mobile")) return;
    var arguments = OS.GetCmdlineUserArgs();
    if (Errand.In(arguments) is { } errand) {
      IsAtWork = true;
      SetProcess(true);
      _errand = errand.Kind == ErrandKind.Install ? Task.Run(() => new Handover(Installation.Of(errand.Target), errand.Log).Run(errand)) : null;
      if (_errand == null) CallDeferred(nameof(SayAWord), errand.Target);
      return;
    }
    _rehearsal = Rehearsal.In(arguments);
    // Whoever is working on the game doesn't want it to become another one.
    if (_rehearsal == null && (OS.HasFeature("editor") || OS.IsDebugBuild())) return;
    _game = Installation.Of(OS.GetExecutablePath());
    if (_game.Card == null) return;
    _hold = _game.Hold();
    // What is in the project was there when the engine started. In a rehearsal the versions are only different on paper.
    _handover = new Handover(_game, _rehearsal?.Log ?? LogFile, _rehearsal == null ? _unknown.Version : null);
    if (_handover.Arrive(HowToStart(), LetGo, _rehearsal?.Patience ?? Errand.USUAL_PATIENCE) == Arrival.Leave) {
      IsAtWork = true;
      GetTree().Quit();
    }
    // A version for a rehearsal that is there to see what happens when one doesn't work.
    else if (_rehearsal != null && Rehearsal.MannersOf(_game) == "crash") OS.Kill(OS.GetProcessId());
  }

  /// <summary>As long as somebody holds the game nobody moves its files.</summary>
  private void LetGo(bool isFree) {
    _hold?.Dispose();
    _hold = isFree ? null : _game!.Hold();
  }

  private static string LogFile => ProjectSettings.GlobalizePath("user://updates.log");

  public override void _Ready() {
    if (IsAtWork || _game?.Card == null || _handover == null || Instance != this) return;
    var keys = _rehearsal == null ? Keyring.OfTheGame() : Keyring.Of(_rehearsal.Key);
    _updater = new Updater(_game, NetworkConstants.VERSION, _rehearsal?.Feed ?? Feed.Official, keys, _rehearsal == null ? Settings.Instance?.Updates ?? Habit.OnTheirOwn : Habit.OnTheirOwn, _rehearsal?.Log ?? LogFile) {
      IsBlind = _rehearsal?.IsBlind == true,
    };
    Read();
  }

  /// <summary>This version is tried on this computer: everything that a player sees first has to be there. Nobody connects to anything.</summary>
  private void SayAWord(string file) {
    try {
      foreach (var scene in _scenes) GD.Load<PackedScene>(scene).Instantiate().Free();
      if (EmbeddedResources.LoadTroops() == null || EmbeddedResources.LoadTribes() == null) throw new InvalidDataException("The rules are missing");
      // The word is in the package itself: whoever tries it knows which one it has to be.
      Handover.Say(new Errand(ErrandKind.Try, file), Installation.Of(OS.GetExecutablePath()).Card?.Version ?? "");
    }
    catch (Exception e) { GD.PushError($"This version doesn't work here: {e}"); }
    GetTree().Quit();
  }

  /// <summary>Everything that the game was started with. Some computers only show anything at all with the right words on the command line.</summary>
  private static List<string> HowToStart() {
    var arguments = System.Environment.GetCommandLineArgs().Skip(1).ToList();
    if (OperatingSystem.IsLinux()) arguments = [.. File.ReadAllText("/proc/self/cmdline").Split('\0').Skip(1).SkipLast(1)];
    if (arguments.Count > 0) return arguments;
    var ours = OS.GetCmdlineUserArgs();
    return [.. DisplayServer.GetName() == "headless" ? (string[])["--headless"] : [], .. ours.Length > 0 ? (string[])["--", .. ours] : []];
  }

  // Behind the back of who plays --------------------------------------------------------------------------------------

  /// <summary>The first screen is there: as soon as somebody has seen it, a new version has shown that it works.</summary>
  public void OpenTheDoor() {
    if (_updater == null || _firstFrame >= 0) return;
    _firstFrame = Engine.GetFramesDrawn();
    SetProcess(true);
  }

  public override void _Process(double delta) {
    if (IsAtWork) {
      if (_errand?.IsCompleted == true) GetTree().Quit();
      return;
    }
    if (_firstFrame >= 0 && _frames >= 0) {
      // Without a window, or behind another one, nothing is drawn: then it's enough that it runs.
      if (Engine.GetFramesDrawn() < _firstFrame + SEEN && (DisplayServer.WindowCanDraw() || ++_frames < UNSEEN)) return;
      _frames = -1;
      _isKnown = _handover!.Pass();
      _updater!.Start();
    }
    _waited += delta;
    if (_waited < GLANCE) return;
    _waited = 0.0;
    // On a full disk nothing can be written down. Later there may be room again.
    if (_frames < 0 && !_isKnown) _isKnown = _handover!.Pass();
    Read();
    if (_rehearsal is { IsNow: true } or { IsLater: true }) Rehearse();
  }

  private void Read() {
    if (_updater is not { } updater || _isPretending) return;
    updater.IsPlaying = GetTree().CurrentScene is MatchScreen;
    var now = new Delivery(updater.Status, updater.Habit, updater.Obstacle, _game!.Card!.Version, updater.IsWelcome, updater.IsAnotherProtocol, updater.IsPlaying);
    if (now == _delivery) return;
    _delivery = now;
    Changed?.Invoke();
  }

  /// <summary>Nobody is there to press any button.</summary>
  private void Rehearse() {
    switch (_updater!.WhatNow) {
      case WhatNow.Restart when _rehearsal!.IsNow && Restart(): break;
      case WhatNow.Wait: break;
      default:
        if (_isLeaving) break;
        Handover.Write(_rehearsal!.Log, Rehearsal.Verdict(_game!.Card!.Version, _updater.Status));
        _isLeaving = true;
        GetTree().Quit();
        break;
    }
  }

  // What the player says ----------------------------------------------------------------------------------------------

  public Habit Habit {
    get => Delivery.Habit;
    set {
      if (Settings.Instance is { } settings) settings.Updates = value;
      _updater?.Choose(value);
      Read();
    }
  }

  public void Look() => Tell(updater => updater.Look());
  public void Agree() => Tell(updater => updater.Agree());
  public void CountPieces() => Tell(updater => updater.CountPieces());
  public void Acknowledge() => Tell(updater => updater.Acknowledge());

  private void Tell(Action<Updater> what) {
    if (_updater == null) return;
    what(_updater);
    Read();
  }

  /// <summary>Closes the game and starts it again in the new version. If it can't, what there is to say has changed.</summary>
  public bool Restart() {
    if (_updater?.Restart(HowToStart(), LetGo, _rehearsal?.Patience ?? Errand.USUAL_PATIENCE) != true) {
      Read();
      return false;
    }
    _isLeaving = true;
    GetTree().Quit();
    return true;
  }

  /// <summary>Shows the new version to whoever has to put it in place by hand.</summary>
  public void ShowByHand() {
    if (_updater?.ByHand is { } package) OS.ShellShowInFileManager(package);
    else OpenDownloads();
  }

  public static void OpenDownloads() => OS.ShellOpen(DOWNLOADS);

  /// <summary>Shows something that isn't true, for tests of what one sees.</summary>
  internal void Pretend(Delivery? delivery) {
    (_isPretending, _delivery) = (delivery != null, delivery);
    Changed?.Invoke();
  }

  public override void _ExitTree() {
    if (Instance != this) return;
    Instance = null;
    if (_updater == null) return;
    // Somebody was in a hurry, and has closed the game before the first screen had been there for three frames. It wasn't its fault.
    if (_firstFrame >= 0 && _frames >= 0) _handover!.Pass();
    if (!_isLeaving) _updater.Leave();
    _updater.DisposeAsync().AsTask().Wait(500);
    _hold?.Dispose();
  }
}
