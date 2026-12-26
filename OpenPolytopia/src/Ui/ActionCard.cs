namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// Something that can be done, as a playing card: a picture that sticks out of its frame, the name, and the price
/// on a coin at the corner. It comes up from the hand when the pointer is on it.
/// </summary>
internal sealed partial class ActionCard : Control {
  public const float HEIGHT = 146f;
  public const float MIN_WIDTH = 96f;
  public const float MAX_WIDTH = 112f;

  private const float ART_HEIGHT = 80f;
  private const float FRAME = 9f;
  private const float COIN = 42f;
  private const float RAISE = 12f;

  private readonly Control _body = new() { MouseFilter = MouseFilterEnum.Ignore };
  private readonly Face _face;
  private readonly float _width;
  private readonly bool _available;

  /// <summary>Whether it can be played now.</summary>
  public bool IsAvailable => _available;
  /// <summary>Seconds until it takes clicks.</summary>
  public float WakesIn { get; set; } = Ui.UNSEEN;

  private Tween? _raise;

  public ActionCard() : this("", UiTheme.Icon("star"), MAX_WIDTH, UiTheme.PaperShade, null) { }

  /// <param name="name">What it does.</param>
  /// <param name="picture">What it gives.</param>
  /// <param name="width">How wide it is: names of cards next to each other share the room.</param>
  /// <param name="ground">The color behind the picture.</param>
  /// <param name="played">What happens when it is played; null when it cannot be.</param>
  /// <param name="tooltip">What there is to know about it.</param>
  /// <param name="special">Whether it stands out among the others.</param>
  public ActionCard(string name, Texture2D picture, float width, Color ground, Action? played, string tooltip = "", bool special = false) {
    (_width, _available) = (width, played != null);
    // Clicks end here, and don't go on to the board.
    MouseFilter = MouseFilterEnum.Stop;
    CustomMinimumSize = new Vector2(width, HEIGHT);
    AddChild(_body);
    _body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    var card = _face = Ui.Button<Face>("", special ? "CardPrimaryButton" : "CardButton", played, tooltip: tooltip);
    card.Disabled = !_available;
    if (!_available) card.MouseDefaultCursorShape = CursorShape.Arrow;
    // Who is on the button is on the card, too.
    card.MouseFilter = MouseFilterEnum.Pass;
    card.WakesUpSlowly(() => WakesIn);
    _body.AddChild(card);
    card.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    var art = new Panel { MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(FRAME, FRAME), Size = new Vector2(width - (FRAME * 2f), ART_HEIGHT) };
    art.AddThemeStyleboxOverride("panel", new CarvedBox { Face = ground, Cut = 9f, Bevel = 0f, Depth = 0f });
    _body.AddChild(art);

    var side = Mathf.Min(width - 14f, 88f);
    Place(Ui.Picture(picture, side, side), (width - side) * 0.5f, FRAME + ART_HEIGHT - side - 2f);
    if (!_available) art.Modulate = new Color(1f, 1f, 1f, 0.6f);

    var title = Ui.Paragraph(name, "CardName", HorizontalAlignment.Center);
    title.AutowrapMode = TextServer.AutowrapMode.Word;
    if (!_available) title.Paint(UiTheme.InkSoft);
    title.AddThemeConstantOverride("line_spacing", -4);
    title.CustomMinimumSize = new Vector2(width - (FRAME * 2f), HEIGHT - FRAME - ART_HEIGHT - 10f);
    Place(title, FRAME, FRAME + ART_HEIGHT + 1f);

    MouseEntered += () => Raise(true);
    MouseExited += () => Raise(false);
  }

  private void Place(Control control, float x, float y) {
    _body.AddChild(control);
    control.Position = new Vector2(x, y);
    control.Size = control.CustomMinimumSize;
  }

  public ActionCard Costs(uint stars) {
    if (stars == 0) return this;
    Place(Ui.Token("coin_blank", COIN), -10f, -11f);
    var number = Ui.Text($"{stars}", "Number", _available ? UiTheme.InkDeep : UiTheme.Danger, HorizontalAlignment.Center);
    number.CustomMinimumSize = new Vector2(COIN, COIN);
    Place(number, -10f, -12f);
    return this;
  }

  /// <summary>People the city wins by doing it.</summary>
  public ActionCard Gives(uint population, Color color) =>
    population == 0 ? this : Tag(Ui.Row(1, Ui.Text($"+{population}", "Pill"), Ui.Token("meeple", 20f, color)));

  /// <summary>Coins that come out of it.</summary>
  public ActionCard Earns(uint stars) => stars == 0 ? this : Tag(Ui.Row(1, Ui.Text($"+{stars}", "Pill"), Ui.Token("coin", 20f)));

  /// <summary>A word on the picture, for what cannot be done yet.</summary>
  public ActionCard Says(string text) => Tag(Ui.Text(text, "Pill"));

  /// <summary>Shows some numbers with their tokens, instead of words, to whoever leaves the pointer on it.</summary>
  public ActionCard Counts(params (string Token, string Value)[] numbers) {
    _face.Numbers = numbers;
    if (_face.TooltipText.Length == 0) _face.TooltipText = " ";
    return this;
  }

  /// <summary>Whoever has pressed it only wants to move it: it isn't played when they let go.</summary>
  public void LetGo() {
    if (_face.Disabled) return;
    // A button that is out of order for a moment forgets that anybody has pressed it.
    _face.Disabled = true;
    _face.Disabled = false;
  }

  /// <summary>Knows its page in the rulebook.</summary>
  public ActionCard ReadsAbout(string entry) {
    this.Explains(() => entry, on: _body);
    return this;
  }

  private ActionCard Tag(Control content) {
    var tag = Ui.Panel("", content);
    tag.MouseFilter = MouseFilterEnum.Ignore;
    tag.AddThemeStyleboxOverride("panel", new CarvedBox { Face = UiTheme.Paper, Cut = 6f, Bevel = 0f, Depth = 0f, ContentMarginLeft = 6f, ContentMarginRight = 4f, ContentMarginTop = 1f, ContentMarginBottom = 1f });
    _body.AddChild(tag);
    tag.Position = new Vector2(_width - FRAME - 3f - tag.GetCombinedMinimumSize().X, FRAME + ART_HEIGHT - 26f);
    return this;
  }

  /// <summary>The front of the card, which can have more to say than fits on it.</summary>
  private sealed partial class Face : Button {
    public (string Token, string Value)[] Numbers { get; set; } = [];

    public override GodotObject? _MakeCustomTooltip(string forText) {
      if (Numbers.Length == 0) return null;
      var numbers = Ui.Row(14);
      foreach (var (token, value) in Numbers) numbers.AddChild(Ui.Counter(token, value, size: 26f));
      var all = Ui.Column(3, numbers);
      if (forText.Trim() is { Length: > 0 } words) all.AddChild(Ui.Text(words, "Caption"));
      return Ui.Panel("Inset", Ui.Margin(4, 3, 8, 4, all));
    }
  }

  private void Raise(bool up) {
    if (up && !_available) return;
    _raise?.Kill();
    _raise = CreateTween();
    _raise.TweenProperty(_body, "position:y", up ? -RAISE : 0f, 0.12f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    ZIndex = up ? 1 : 0;
  }
}
