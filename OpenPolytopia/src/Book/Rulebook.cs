namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>Whoever can tell the rulebook what the player is looking at, and which pieces are theirs.</summary>
internal interface IReader {
  /// <summary>The entry about it, or null when there is nothing special to read about.</summary>
  string? Subject { get; }
  (TribeType Tribe, Color Color) Pieces { get; }
}

/// <summary>
/// The rulebook that comes in the box. There is one for all the screens, and it is always in the tree, see
/// <c>project.godot</c>: F1 opens it wherever one is, about whatever one is looking at. It lies on top of everything, and
/// when it closes everything is as it was.
/// </summary>
internal sealed partial class Rulebook : CanvasLayer {
  /// <summary>Over the windows of a match and over the replays.</summary>
  private const int ON_TOP = 90;

  private readonly List<IReader> _readers = [];
  /// <summary>The card below the pointer, and what there is to read about it.</summary>
  private (Control Card, Func<string> Subject)? _pointed;
  private RulebookWindow? _window;
  private Control? _focus;
  /// <summary>Where it was open the last time.</summary>
  private int _place;

  /// <summary>Raised every time somebody opens it.</summary>
  public event Action? Opened;

  public static Rulebook? Instance { get; private set; }
  public static bool IsOpen => Instance?._window != null;
  internal RulebookWindow? Window => _window;

  public override void _EnterTree() => Instance ??= this;

  public override void _Ready() {
    Layer = ON_TOP;
    ProcessMode = ProcessModeEnum.Always;
    GetTree().Root.ChildEnteredTree += KeepOnTop;
  }

  public override void _ExitTree() {
    GetTree().Root.ChildEnteredTree -= KeepOnTop;
    if (Instance == this) Instance = null;
  }

  /// <summary>As long as somebody is in the tree, F1 is about what they are looking at.</summary>
  public void Welcome<TReader>(TReader reader) where TReader : Node, IReader {
    _readers.Add(reader);
    reader.TreeExiting += () => _readers.Remove(reader);
  }

  public void Point(Control card, Func<string> subject) => _pointed = (card, subject);

  public void LookAway(Control card) {
    if (_pointed?.Card == card) _pointed = null;
  }

  private string? Subject => _pointed?.Subject() ?? (_readers.Count > 0 ? _readers[^1].Subject : null);

  /// <summary>F1, or a question mark: on many laptops the first one changes the brightness of the screen.</summary>
  internal static bool IsItsKey(InputEventKey key) => key.Keycode == Key.F1 || (key.Unicode == '?' && !key.CtrlPressed && !key.MetaPressed);

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (_window != null || @event is not InputEventKey { Pressed: true, Echo: false } key || !IsItsKey(key)) return;
    Open(Subject);
    GetViewport().SetInputAsHandled();
  }

  /// <summary>Opens it at an entry, or where it was left.</summary>
  public void Open(string? subject = null) {
    if (_window != null) {
      if (subject != null) _window.Follow(subject);
      return;
    }
    _focus = GetViewport().GuiGetFocusOwner();
    _focus?.ReleaseFocus();
    if (subject != null) _place = Spreads.Shared.PlaceOf(subject);
    _window = new RulebookWindow(_readers.Count > 0 ? _readers[^1].Pieces : (Settings.Instance?.Tribe ?? TribeType.Imperius, TechCatalog.PlayerColor(1)), _place);
    _window.Closed += Close;
    AddChild(_window);
    ComeForward();
    SoundManager.Instance?.PlayBook();
    Opened?.Invoke();
  }

  public void Close() {
    if (_window is not { } window) return;
    _place = window.Place;
    _window = null;
    RemoveChild(window);
    window.QueueFree();
    PortraitStudio.ForgetPlates();
    SoundManager.Instance?.PlayShut();
    // Whoever was writing goes on writing.
    if (_focus != null && IsInstanceValid(_focus) && _focus.IsInsideTree() && _focus.IsVisibleInTree()) _focus.GrabFocus();
    _focus = null;
  }

  /// <summary>Tells whoever is reading that something is waiting for them outside.</summary>
  public static void Tell(string news) => Instance?._window?.Tell(news);

  private void KeepOnTop(Node newcomer) {
    if (_window != null && newcomer != this) Callable.From(ComeForward).CallDeferred();
  }

  /// <summary>The last one in the tree is the first to hear about the keys, and Escape has to close what is on top.</summary>
  private void ComeForward() {
    if (IsInsideTree()) GetParent().MoveChild(this, -1);
  }
}
