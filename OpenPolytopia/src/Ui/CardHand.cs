namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>
/// The cards that somebody holds. When there are more than fit side by side they slide below two wooden stops: with the wheel, with two
/// fingers, by dragging them, or with the stops themselves. The first one that isn't all there peeps out, so that nobody has to be told.
/// </summary>
internal sealed partial class CardHand : Control {
  /// <summary>Cards come up when the pointer is on them, and their coins stick out of the corner.</summary>
  private const float ABOVE = 26f, BESIDE = 14f;
  private const float GAP = 9f, STOP = 40f;
  /// <summary>How far one notch of the wheel goes, and how fast the cards get there.</summary>
  private const float NOTCH = 110f, SPEED = 14f;
  private const float DRAG_FROM = 8f;

  private readonly HBoxContainer _row = Ui.Row((int)GAP);
  private readonly Control _window = new() { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
  private readonly Button _back, _forward;
  private float _at, _goal;
  private float? _draggedFrom;
  private bool _isDragging;

  /// <summary>How much room there is for all of them.</summary>
  public float Room { get; private set; }
  public int Count => _row.GetChildCount();
  public IEnumerable<ActionCard> Cards {
    get {
      foreach (var card in _row.GetChildren()) if (card is ActionCard action && !card.IsQueuedForDeletion()) yield return action;
    }
  }
  /// <summary>Whether some of them are out of sight.</summary>
  public bool Slides => Width > Room;
  private float Width => _row.GetCombinedMinimumSize().X;
  private float Farthest => Mathf.Max(0f, Width - Room);

  public CardHand() {
    // What happens between two cards isn't for the board behind them.
    MouseFilter = MouseFilterEnum.Ignore;
    SizeFlagsVertical = SizeFlags.ShrinkEnd;
    AddChild(_window);
    _window.AddChild(_row);
    _back = Stop("back", -1f);
    _forward = Stop("back", 1f);
    _forward.PivotOffset = new Vector2(STOP, STOP) * 0.5f;
    _forward.Rotation = Mathf.Pi;
    SetProcess(false);
  }

  private Button Stop(string icon, float way) {
    var stop = Ui.IconButton(icon, () => SlideTo(_goal + (way * Mathf.Max(NOTCH, Room - NOTCH))), "");
    stop.ThemeTypeVariation = "FloatButton";
    stop.CustomMinimumSize = stop.Size = new Vector2(STOP, STOP);
    stop.IconAlignment = HorizontalAlignment.Center;
    stop.Visible = false;
    AddChild(stop);
    return stop;
  }

  /// <summary>Puts other cards in it.</summary>
  /// <param name="cards">The cards.</param>
  /// <param name="room">How wide they can be all together.</param>
  /// <param name="stays">Whether somebody is in the middle of them, and they are more or less the same.</param>
  public void Deal(IReadOnlyList<ActionCard> cards, float room, bool stays) {
    Ui.Clear(_row);
    foreach (var card in cards) _row.AddChild(card);
    Room = room;
    var height = ActionCard.HEIGHT;
    var shown = Mathf.Min(Width, room);
    CustomMinimumSize = new Vector2(shown, height);
    // Without a reason to cut anything off, nothing is.
    _window.ClipContents = Slides;
    _window.Position = new Vector2(-BESIDE, -ABOVE);
    _window.Size = new Vector2(shown + (BESIDE * 2f), height + ABOVE + 4f);
    // Next to the pictures: the names below them can be read all the time.
    _back.Position = new Vector2(-STOP * 0.55f, ActionCard.HEIGHT * 0.18f);
    _forward.Position = new Vector2(shown - (STOP * 0.45f), ActionCard.HEIGHT * 0.18f);
    _draggedFrom = null;
    _goal = stays ? Mathf.Clamp(_goal, 0f, Farthest) : 0f;
    Place(stays ? Mathf.Clamp(_at, 0f, Farthest) : 0f);
  }

  public void SlideTo(float place) {
    _goal = Mathf.Clamp(place, 0f, Farthest);
    if (_goal != _at) SetProcess(true);
  }

  private void Place(float at) {
    _at = at;
    _row.Position = new Vector2(BESIDE - Mathf.Round(at), ABOVE);
    (_back.Visible, _forward.Visible) = (Slides && _goal > 1f, Slides && _goal < Farthest - 1f);
  }

  public override void _Process(double delta) {
    var next = Mathf.Lerp(_at, _goal, 1f - Mathf.Exp(-SPEED * (float)delta));
    if (Mathf.Abs(next - _goal) < 0.5f) {
      next = _goal;
      SetProcess(false);
    }
    Place(next);
  }

  /// <summary>
  /// It hears of everything before the cards do: they would keep the wheel for themselves, and a card that has been dragged isn't one that
  /// has been played.
  /// </summary>
  public override void _Input(InputEvent @event) {
    if (!Slides || !IsVisibleInTree() || @event is not InputEventFromWindow) return;
    var isInside = @event is InputEventMouse mouse && new Rect2(GlobalPosition - new Vector2(0f, ABOVE), new Vector2(Room, ActionCard.HEIGHT + ABOVE)).HasPoint(mouse.Position);
    switch (@event) {
      case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelLeft } wheel when isInside:
        Turn(-NOTCH * Mathf.Max(0.2f, wheel.Factor));
        break;
      case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelRight } wheel when isInside:
        Turn(NOTCH * Mathf.Max(0.2f, wheel.Factor));
        break;
      case InputEventPanGesture pan when new Rect2(GlobalPosition, Size).Grow(ABOVE).HasPoint(GetViewport().GetMousePosition()):
        Turn((Mathf.Abs(pan.Delta.X) > Mathf.Abs(pan.Delta.Y) ? pan.Delta.X : pan.Delta.Y) * NOTCH * 0.25f);
        break;
      case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
        if (press.Pressed) _draggedFrom = isInside ? press.Position.X : null;
        else {
          // Whoever has dragged them lets go of them, and plays none.
          if (_isDragging) GetViewport().SetInputAsHandled();
          (_draggedFrom, _isDragging) = (null, false);
          foreach (var card in Cards) card.LetGo();
        }
        break;
      case InputEventMouseMotion motion when _draggedFrom is { } from:
        if (!_isDragging && Mathf.Abs(motion.Position.X - from) < DRAG_FROM) return;
        _isDragging = true;
        _goal = Mathf.Clamp(_goal - motion.Relative.X, 0f, Farthest);
        Place(_goal);
        GetViewport().SetInputAsHandled();
        break;
    }
  }

  private void Turn(float way) {
    SlideTo(_goal + way);
    GetViewport().SetInputAsHandled();
  }
}
