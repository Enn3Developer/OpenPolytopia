namespace OpenPolytopia;

using Godot;

/// <summary>
/// The card that has just been turned over on the table, close enough to read it. It goes away by itself, or as soon as somebody
/// does something else, and never stops a click on its way.
/// </summary>
internal sealed partial class SayingCard : CanvasLayer {
  private const float WIDTH = 300f, EDGE = 20f;
  /// <summary>Room for the interface of a match: what is at the top, and the button that ends the turn.</summary>
  private const float LEFT = 20f, TOP = 112f, RIGHT = 200f, BOTTOM = 24f;
  private const float COMES = 0.30f, GOES = 0.24f;
  /// <summary>Seconds to notice it, and to read every letter without hurry.</summary>
  private const float NOTICE = 1.6f, LETTER = 0.055f;

  private PanelContainer? _card;
  private Tween? _tween;

  /// <summary>Above the signs of the board, below everything else.</summary>
  public SayingCard() => Layer = 6;

  public override void _Ready() => SetProcessInput(false);

  public string Words { get; private set; } = "";
  public bool IsShown => _card != null;

  /// <param name="words">What it says.</param>
  /// <param name="paint">The color of its picture.</param>
  /// <param name="from">Where the real card is, on the screen.</param>
  public void Say(string words, Color paint, Vector2 from) {
    Drop();
    Words = words;
    var picture = Ui.Panel("", Ui.Margin(0, 3, 0, 5, Ui.Token("star", 46f)));
    picture.AddThemeStyleboxOverride("panel", new CarvedBox { Face = paint, Cut = 9f, Bevel = 0f, Depth = 0f });
    var text = Ui.Paragraph(words, align: HorizontalAlignment.Center).Sized(19);
    _card = Ui.Panel("", Ui.Column(14, picture, text));
    _card.AddThemeStyleboxOverride("panel", new CarvedBox {
      Face = UiTheme.Paper, Light = Colors.White, Side = UiTheme.PaperEdge.Darkened(0.25f), Line = new Color(UiTheme.Sea, 0.55f), Cut = 15f, Bevel = 2f, Depth = 5f, LineInset = 7f,
      Shadow = new Color(0f, 0f, 0f, 0.42f), ShadowSize = 16f, ContentMarginLeft = EDGE, ContentMarginRight = EDGE, ContentMarginTop = EDGE, ContentMarginBottom = EDGE + 6f,
    });
    foreach (var control in (Control[])[_card, picture]) control.MouseFilter = Control.MouseFilterEnum.Ignore;
    _card.CustomMinimumSize = new Vector2(WIDTH, 0f);
    AddChild(_card);
    // A paragraph only knows how tall it is once it knows how wide.
    text.Size = new Vector2(WIDTH - (EDGE * 2f), 0f);
    text.CustomMinimumSize = new Vector2(text.Size.X, text.GetMinimumSize().Y);
    _card.ResetSize();

    // It comes up from the real one, and stays over it: that is where nobody is playing.
    var (size, screen) = (_card.GetCombinedMinimumSize(), GetViewport().GetVisibleRect().Size);
    var place = new Vector2(from.X - (size.X * 0.5f), from.Y - (size.Y * 0.6f));
    place = place.Clamp(new Vector2(LEFT, TOP), new Vector2(Mathf.Max(LEFT, screen.X - RIGHT - size.X), Mathf.Max(TOP, screen.Y - BOTTOM - size.Y)));
    _card.PivotOffset = size * 0.5f;
    Pose(0f);
    _tween = CreateTween();
    _tween.TweenMethod(Callable.From<float>(Pose), 0f, 1f, COMES).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    _tween.TweenInterval(NOTICE + (LETTER * words.Length));
    _tween.TweenCallback(Callable.From(Leave));
    SetProcessInput(true);

    void Pose(float t) {
      if (_card is not { } card) return;
      card.Position = (from - (size * 0.5f)).Lerp(place, t);
      card.Scale = Vector2.One * Mathf.Lerp(0.22f, 1f, t);
      card.Rotation = Mathf.Lerp(-0.32f, -0.018f, t);
      card.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(t * 3f, 0f, 1f));
    }
  }

  /// <summary>It sinks a little, and it's gone.</summary>
  private void Leave() {
    if (_card == null) return;
    SetProcessInput(false);
    _tween?.Kill();
    _tween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _tween.TweenProperty(_card, "modulate:a", 0f, GOES);
    _tween.TweenProperty(_card, "position:y", _card.Position.Y + 14f, GOES);
    _tween.Chain().TweenCallback(Callable.From(Drop));
  }

  public override void _Input(InputEvent @event) {
    if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Leave();
    if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Leave();
    GetViewport().SetInputAsHandled();
  }

  public void Drop() {
    SetProcessInput(false);
    _tween?.Kill();
    _card?.QueueFree();
    (_tween, _card, Words) = (null, null, "");
  }
}
