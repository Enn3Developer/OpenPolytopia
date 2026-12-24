namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// The rulebook open on the table, with everything around it: a field to look for something, the way back to where one came
/// from, and the way out. It takes all the keys as long as it is there.
/// </summary>
internal sealed partial class RulebookWindow : Control {
  private const float TOP = 74f, MARGIN = 14f;
  private const int MOST_RESULTS = 7;
  private const float RESULTS_WIDTH = 440f;
  /// <summary>How far two fingers have to go to turn a page, and how long they have to stop before the next one.</summary>
  private const float SWIPE = 2f;
  private const ulong SWIPE_PAUSE_MS = 120;
  /// <summary>However fast somebody scrolls, pages need this long.</summary>
  private const ulong WHEEL_PAUSE_MS = 260;

  private readonly Spreads _spreads = Spreads.Shared;
  private readonly Printer _printer;
  private readonly Stack<int> _trail = [];
  private OpenBook _book = null!;
  private LineEdit _search = null!;
  private PanelContainer _results = null!;
  private VBoxContainer _resultRows = null!;
  private Button _back = null!;
  private PanelContainer _news = null!;
  private Label _newsLabel = null!;
  private List<RuleEntry> _found = [];
  private int _chosen;
  private float _swiped, _lastSwipe;
  private bool _hasSwiped;
  private ulong _swipedAt, _wheeledAt;
  private readonly int _begin;
  private Tween? _arrival;

  /// <summary>Raised when the reader wants to go back to whatever they were doing.</summary>
  public event Action? Closed;

  public int Place => _book.Place;
  internal OpenBook Book => _book;

  public RulebookWindow() : this((TribeType.Imperius, TechCatalog.PlayerColor(1)), 0) { }

  /// <param name="reader">Tribe and color of the pieces in the pictures.</param>
  /// <param name="place">Where it is open.</param>
  public RulebookWindow((TribeType Tribe, Color Color) reader, int place) {
    (_begin, _printer) = (place, new Printer(Almanac.Shared, reader, Follow));
    (MouseFilter, MouseForcePassScrollEvents) = (MouseFilterEnum.Stop, false);
  }

  public override void _Ready() {
    SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    var curtain = new ColorRect { Color = new Color(0.06f, 0.09f, 0.10f, 0.78f), MouseFilter = MouseFilterEnum.Stop };
    AddChild(curtain);
    curtain.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    curtain.GuiInput += input => {
      if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) Closed?.Invoke();
    };

    // What was at the top of the screen would only be in the way of what is there now.
    var shade = new TextureRect {
      MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      Texture = new GradientTexture2D { Gradient = new Gradient { Colors = [new Color(0.05f, 0.075f, 0.08f, 0.94f), new Color(0.05f, 0.075f, 0.08f, 0.90f), new Color(0.05f, 0.075f, 0.08f, 0f)], Offsets = [0f, 0.62f, 1f] }, FillFrom = Vector2.Zero, FillTo = Vector2.Down, Width = 4, Height = 64 },
    };
    AddChild(shade);
    shade.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
    shade.OffsetBottom = TOP * 1.7f;

    _book = new OpenBook(_spreads, (place, left) => _printer.Page(_spreads[place], place, left), _begin);
    _book.ChapterPicked += chapter => Visit(_spreads.BeginningOf(chapter));
    _book.Turned += ShowTrail;
    _book.Landed += LookAhead;
    AddChild(_book);
    foreach (var forward in (bool[])[false, true]) _book.AddChild(new Corner(_book, forward));
    BuildHeader();
    Resized += PutDown;
    PutDown();
    Arrive();
  }

  /// <summary>In the middle of what is left below the header.</summary>
  private void PutDown() => _book.Position = new Vector2((Size.X - OpenBook.Extent.X) * 0.5f, Mathf.Max(TOP, TOP + ((Size.Y - TOP - OpenBook.Extent.Y - MARGIN) * 0.5f))).Round();

  /// <summary>Somebody puts it on the table.</summary>
  private void Arrive() {
    var rest = _book.Position;
    (_book.PivotOffset, _book.Position, _book.RotationDegrees, _book.Modulate) = (OpenBook.Extent * 0.5f, rest + new Vector2(0f, 46f), -1.6f, new Color(1f, 1f, 1f, 0f));
    _arrival = CreateTween().SetParallel();
    _arrival.TweenProperty(_book, "modulate:a", 1f, 0.10);
    _arrival.TweenProperty(_book, "position", rest, 0.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    _arrival.TweenProperty(_book, "rotation_degrees", 0f, 0.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    _arrival.Chain().TweenCallback(Callable.From(LookAhead));
  }

  /// <summary>Animations that go on after whoever they move has left the tree can make the game crash when it quits.</summary>
  public override void _ExitTree() => _arrival?.Kill();

  // Around the book ---------------------------------------------------------------------------------------------------------

  private void BuildHeader() {
    _search = new LineEdit { PlaceholderText = "Look something up", MaxLength = 40, CustomMinimumSize = new Vector2(250f, 38f), SizeFlagsVertical = SizeFlags.ShrinkCenter, CaretBlink = true };
    _search.TextChanged += Look;
    var plaque = Ui.Plaque("magnifier", _search);
    _back = Ui.Button("Back", "FloatButton", GoBack, "back", "Where you were before (Backspace)");
    _back.CustomMinimumSize = new Vector2(0f, 52f);
    _back.Visible = false;
    var left = Ui.Row(12, plaque, _back);
    AddChild(left);
    left.Position = new Vector2(MARGIN + 22f, MARGIN - 4f);

    var close = Ui.Button("Close", "FloatButton", () => Closed?.Invoke(), "close", "Back to where you were (Esc)");
    close.CustomMinimumSize = new Vector2(0f, 52f);
    AddChild(close);
    close.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
    close.GrowHorizontal = GrowDirection.Begin;
    (close.OffsetLeft, close.OffsetRight, close.OffsetTop, close.OffsetBottom) = (-MARGIN, -MARGIN, MARGIN - 4f, MARGIN - 4f);

    _newsLabel = Ui.Text("", "OnWoodStrong").Sized(20);
    _news = Ui.Plaque("bell", _newsLabel);
    _news.Visible = false;
    AddChild(_news);
    _news.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
    _news.GrowHorizontal = GrowDirection.Both;
    (_news.OffsetLeft, _news.OffsetRight, _news.OffsetTop, _news.OffsetBottom) = (0f, 0f, MARGIN - 4f, MARGIN - 4f);

    _resultRows = Ui.Column(3);
    _results = Ui.Panel("", _resultRows);
    _results.CustomMinimumSize = new Vector2(RESULTS_WIDTH, 0f);
    _results.Visible = false;
    AddChild(_results);
    _results.Position = new Vector2(MARGIN + 22f, TOP - 4f);
  }

  /// <summary>Lets the reader know that something is waiting for them outside.</summary>
  public void Tell(string news) {
    (_newsLabel.Text, _news.Visible) = (news, news.Length > 0);
    _news.ResetSize();
  }

  // Going somewhere ------------------------------------------------------------------------------------------------------------

  /// <summary>Goes to an entry, and remembers the way back.</summary>
  public void Follow(string id) => Visit(_spreads.PlaceOf(id));

  private void Visit(int place) {
    Drop();
    if (place == _book.Place) return;
    _trail.Push(_book.Place);
    _book.GoTo(place);
  }

  private void GoBack() {
    Drop();
    while (_trail.TryPop(out var place)) {
      if (place == _book.Place) continue;
      _book.GoTo(place);
      break;
    }
    ShowTrail();
  }

  private void ShowTrail() => _back.Visible = _trail.Count > 0;

  /// <summary>Whoever reads a page is likely to turn it.</summary>
  private void LookAhead() {
    foreach (var place in (int[])[_book.Place + 1, _book.Place - 1]) {
      if (place >= 0 && place < _spreads.Count) _printer.Prepare(_spreads[place]);
    }
  }

  // Looking for something ---------------------------------------------------------------------------------------------------------

  private void Look(string text) {
    (_found, _chosen) = (Almanac.Shared.Search(text, MOST_RESULTS), 0);
    Ui.Clear(_resultRows);
    _results.Visible = text.Trim().Length > 0;
    if (!_results.Visible) return;
    foreach (var entry in _found) _resultRows.AddChild(Result(entry));
    if (_found.Count == 0) _resultRows.AddChild(Ui.Paragraph("Nothing in this book has a name like that.", "Caption"));
    Choose(0);
    _results.ResetSize();
  }

  private Button Result(RuleEntry entry) {
    var picture = Ui.Picture(_printer.Small(entry.Id), 42f, 42f);
    var kind = Ui.Text(entry.Kind, "Caption", align: HorizontalAlignment.Right);
    var name = Ui.Text(entry.Name, "Strong").Sized(18).Grow();
    var content = Ui.Margin(8, 0, 10, 0, Ui.Row(10, picture, name, kind));
    var row = Ui.Button("", "RowButton", () => Follow(entry.Id));
    row.CustomMinimumSize = new Vector2(0f, 48f);
    row.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    row.MouseEntered += () => Choose(row.GetIndex());
    return row;
  }

  /// <summary>Marks the one that the Enter key goes to.</summary>
  private void Choose(int row) {
    _chosen = _found.Count == 0 ? 0 : (row + _found.Count) % _found.Count;
    for (var i = 0; i < _resultRows.GetChildCount(); i++) {
      if (_resultRows.GetChild(i) is not Button button) continue;
      button.ToggleMode = true;
      button.SetPressedNoSignal(i == _chosen);
    }
  }

  /// <summary>Forgets what was being looked for.</summary>
  private void Drop() {
    _search.Clear();
    _search.ReleaseFocus();
    (_found, _results.Visible) = ([], false);
  }

  // Keys ----------------------------------------------------------------------------------------------------------------------------

  public override void _Input(InputEvent @event) {
    if (@event is not InputEventKey key || !IsVisibleInTree()) return;
    // The whole screen and the sound are up to the reader even while reading.
    if (key.Keycode == Key.F11) return;
    // The key may be the one that closes the book, which is nowhere after that.
    var viewport = GetViewport();
    if (Handles(key)) viewport.SetInputAsHandled();
  }

  /// <summary>Whether a key stops here. What is written goes on to the field, everything else must not reach what is behind.</summary>
  private bool Handles(InputEventKey key) {
    var writing = _search.HasFocus();
    if (!key.Pressed) return !writing;
    var looking = _search.Text.Length > 0;
    switch (key.Keycode) {
      case Key.Escape when looking: Drop(); return true;
      case Key.Escape or Key.F1:
        if (!key.Echo) Closed?.Invoke();
        return true;
      case var _ when !writing && !key.Echo && Rulebook.IsItsKey(key): Closed?.Invoke(); return true;
      case Key.Enter or Key.KpEnter:
        if (_chosen < _found.Count && !key.Echo) Follow(_found[_chosen].Id);
        return true;
      case Key.Down when looking: Choose(_chosen + 1); return true;
      case Key.Up when looking: Choose(_chosen - 1); return true;
      case Key.Right or Key.Left when looking: return false;
      case Key.Right or Key.Pagedown or Key.Down: _book.Turn(forward: true); return true;
      case Key.Left or Key.Pageup or Key.Up: _book.Turn(forward: false); return true;
      case Key.Home when !looking: Visit(0); return true;
      case Key.Backspace when !looking: GoBack(); return true;
      case Key.Tab: return true;
    }
    if (writing) return false;
    // Whoever starts writing is looking for something.
    if (key.Unicode <= ' ' || key.CtrlPressed || key.MetaPressed || key.AltPressed) return true;
    _search.GrabFocus();
    return false;
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is InputEventKey { Keycode: not Key.F11 }) GetViewport().SetInputAsHandled();
  }

  // cspell:ignore Xbutton
  /// <summary>Two fingers turn the pages, and so does the wheel. Nothing of it reaches the board.</summary>
  public override void _GuiInput(InputEvent @event) {
    AcceptEvent();
    switch (@event) {
      case InputEventPanGesture pan: Swipe(Mathf.Abs(pan.Delta.X) > Mathf.Abs(pan.Delta.Y) ? pan.Delta.X : pan.Delta.Y); break;
      case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelRight }: Scroll(true); break;
      case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelLeft }: Scroll(false); break;
      case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Xbutton1 }: GoBack(); break;
    }
  }

  /// <summary>
  /// One page every time, no matter for how long the fingers go on. What comes after they have left only gets weaker: when it
  /// gets stronger again, it's another swipe.
  /// </summary>
  private void Swipe(float by) {
    var now = Time.GetTicksMsec();
    var again = _hasSwiped && Mathf.Abs(by) > (Mathf.Abs(_lastSwipe) * 2f) + 0.15f;
    if (again || now - _swipedAt > SWIPE_PAUSE_MS) (_swiped, _hasSwiped) = (0f, false);
    (_swipedAt, _lastSwipe) = (now, by);
    _swiped += by;
    if (_hasSwiped || Mathf.Abs(_swiped) < SWIPE) return;
    _hasSwiped = true;
    Scroll(_swiped > 0f);
  }

  private void Scroll(bool forward) {
    if (_wheeledAt != 0 && Time.GetTicksMsec() - _wheeledAt < WHEEL_PAUSE_MS) return;
    _wheeledAt = Time.GetTicksMsec();
    _book.Turn(forward);
  }

  /// <summary>The lower corner of a page, which comes up a little when the pointer is there and turns the page when it's clicked.</summary>
  private sealed partial class Corner : Control {
    private const float SIDE = 92f;

    public Corner() : this(null!, true) { }

    public Corner(OpenBook book, bool forward) {
      (Size, MouseDefaultCursorShape) = (new Vector2(SIDE, SIDE), CursorShape.PointingHand);
      TooltipText = forward ? "Next page (Right)" : "Previous page (Left)";
      Position = new Vector2((OpenBook.Extent.X * 0.5f) + (forward ? BookPage.WIDTH - SIDE : -BookPage.WIDTH), OpenBook.Extent.Y - SIDE - 23f);
      MouseEntered += () => book.Peek(forward, up: true);
      MouseExited += () => book.Peek(forward, up: false);
      GuiInput += input => {
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        book.Turn(forward);
        AcceptEvent();
      };
    }
  }
}
