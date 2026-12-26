namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>
/// The newspaper of the table: what is new in the game, for who has already played it. It lands on the screen once for every
/// issue, and can be read again from the settings.
/// </summary>
internal sealed partial class Gazette : Control {
  /// <summary>One for every release with something to tell. Whoever has read the last one doesn't get it again.</summary>
  public const int ISSUE = 5;

  private const float WIDTH = 940f, TILT = -0.9f;
  private const string PAPER_NAME = "The Square Gazette", DATE_LINE = "All the news that fits on a tile", PRICE = "Price: 1 coin";

  private static readonly Color _paper = Color.FromHtml("#F3EAD4"), _fold = Color.FromHtml("#D9CBAA");

  /// <summary>Something that has happened: a picture, a title and a few words.</summary>
  private readonly record struct Story(Func<Texture2D> Picture, string Title, string Words);

  private static readonly Story[] _stories = [
    new(() => PortraitStudio.Model("table/paint_pot", TechCatalog.PaintColor(2), 45f, -28f), "Paint finally dry", "Twenty pots, thirty-two symbols and eight kinds of wood are on the workbench. Press Paint your set, and hang your own crest over your capital."),
    new(() => PortraitStudio.Model("table/cat_head_awake", SleepingCat.ColorOf(Cat.Ginger), 45f, -8f), "Cat found on table", "It has no opinion about your strategy. The cloth below it, the drink and the plant are yours to choose now. So is the cat."),
    new(() => PortraitStudio.Model("table/gramophone", TechCatalog.PaintColor(1), 60f, -16f), "All tribes buy instruments", "Sixteen new tunes, one for each of them, and yours is played first. Touch the gramophone to hear somebody else's."),
    new(() => PortraitStudio.Token("door"), "Every house has its rules", "Slow mornings, full pockets, crown jewels: whoever sets the table deals six new cards. Medals are only for matches by the book."),
    new(() => Portraits.Building(BuildingType.Windmill, TribeType.Bardur, TechCatalog.PaintColor(3), 4), "Building boom explained", "Mills, markets and temples get larger the more they have to do, behind a real scaffold. New people walk into town one by one."),
    new(() => Portraits.Building(BuildingType.Lighthouse, TribeType.Imperius, TechCatalog.PaintColor(1)), "Lighthouse on solid ground", "All four corners have a tile of their own, and whoever finds one adds a floor in their color. At night they do what lighthouses do."),
  ];

  private static readonly string[] _classifieds = [
    "FOR SALE: clouds, a whole map of them. Nobody could see a thing.",
    "SIGNS PAINTED: click your city, then the pencil.",
    "KEYS CUT: every shortcut can be on another one. See the settings.",
    "SHIELDS: two at your side mean that you're hard to hit.",
    "ROADS: paved, wherever goods travel to the capital.",
    "ICE: ships can land on it, and anybody can break it. Pick one.",
    "MILLERS: no farm, no mill. The market has a new law, too.",
    "SPIES: nobody sees what you research any more.",
    "BELLFLOWERS: around every hidden ruin. For Elyrion ears only.",
    "FOUND: sixteen boxes on the workbench. Locked. Whose are they?",
    "ALTARS OF PEACE: the five turns begin with Meditation.",
    "STILL FOR SALE: stool, hardly used. Price is negotiable.",
  ];

  private readonly Control _stage;
  private readonly PanelContainer _sheet;
  private Tween? _landing;

  public bool Shown => _stage.Visible;

  public Gazette() {
    MouseFilter = MouseFilterEnum.Ignore;
    var paper = new StyleBoxFlat { BgColor = _paper, BorderColor = _fold, ShadowColor = new Color(0f, 0f, 0f, 0.42f), ShadowSize = 22, ShadowOffset = new Vector2(0f, 12f) };
    paper.SetBorderWidthAll(1);
    (paper.ContentMarginLeft, paper.ContentMarginRight, paper.ContentMarginTop, paper.ContentMarginBottom) = (30f, 30f, 20f, 20f);

    var stories = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
    stories.AddThemeConstantOverride("h_separation", 22);
    stories.AddThemeConstantOverride("v_separation", 14);
    foreach (var story in _stories) stories.AddChild(Piece(story));
    var done = Ui.Button("Fold it", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 46f);
    done.SizeFlagsVertical = SizeFlags.ShrinkEnd;
    var ads = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
    ads.AddThemeConstantOverride("h_separation", 26);
    ads.AddThemeConstantOverride("v_separation", 1);
    foreach (var ad in _classifieds) ads.AddChild(Ui.Text(ad, "Caption").Sized(13));

    _sheet = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(WIDTH, 0f) };
    _sheet.AddThemeStyleboxOverride("panel", paper);
    // It turns around its middle, and nobody knows where that is before the words have found their lines.
    _sheet.Resized += () => _sheet.PivotOffset = _sheet.Size * 0.5f;
    _sheet.AddChild(Ui.Column(10, Masthead(), Line(2f), Lead(), Line(1f), stories, Line(1f), Ui.Row(16, ads.Grow(), done)));
    _stage = Ui.Stage(_sheet, Close);
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  private static Control Masthead() {
    var name = Ui.Text(PAPER_NAME, "Display", align: HorizontalAlignment.Center).Sized(50).Grow();
    var (issue, price) = (Ui.Text($"No. {ISSUE}", "Caption").Sized(14), Ui.Text(PRICE, "Caption", align: HorizontalAlignment.Right).Sized(14));
    foreach (var ear in (Label[])[issue, price]) ear.CustomMinimumSize = new Vector2(96f, 0f);
    return Ui.Column(-6, Ui.Row(0, issue, name, price), Ui.Text(DATE_LINE, "Caption", align: HorizontalAlignment.Center).Sized(14));
  }

  private static Control Lead() {
    var words = Ui.Column(4,
      Ui.Text("It's all yours now", "Title").Sized(30),
      Ui.Paragraph("For years everybody has played with somebody else's pieces. That's over: paint them, carve a crest for them, choose what they stand on and what they do when you win. Give your cities names that you can pronounce. Lay the table the way you like it, and put on your own music. The pieces have been asked for a comment, and did a somersault.").Sized(16)).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    return Ui.Row(22, Print(Crests.Picture(new Kit { Shape = CrestShape.Shield, Pattern = CrestPattern.Quarters, SecondPaint = 18, Symbol = CrestSymbol.Fox, Ink = 17 }, TechCatalog.PaintColor(2)), 158f, 62f), words);
  }

  private static Control Piece(Story story) {
    var title = Ui.Paragraph(story.Title, "Title").Sized(18);
    title.AddThemeConstantOverride("line_spacing", -7);
    var words = Ui.Paragraph(story.Words).Sized(13);
    words.AddThemeConstantOverride("line_spacing", -1);
    var picture = Print(story.Picture(), 74f, 36f);
    picture.SizeFlagsVertical = SizeFlags.ShrinkBegin;
    return Ui.Row(10, picture, Ui.Column(1, title, words).Grow()).Grow();
  }

  private static TextureRect Print(Texture2D picture, float size, float rows) {
    var print = Ui.Picture(picture, size, size);
    var ink = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/newsprint.gdshader") };
    ink.SetShaderParameter("rows", rows);
    print.Material = ink;
    return print;
  }

  private static Control Line(float thickness) {
    var line = new Control { CustomMinimumSize = new Vector2(0f, thickness), MouseFilter = MouseFilterEnum.Ignore };
    // The sheet lies crooked: without smooth edges the lines would have steps.
    line.Draw += () => line.DrawLine(new Vector2(0f, thickness * 0.5f), new Vector2(line.Size.X, thickness * 0.5f), UiTheme.Ink, thickness, antialiased: true);
    return line;
  }

  /// <summary>Puts it on the screen for who has not read this issue yet.</summary>
  public void Deliver() {
    if (Settings.Instance is not { } settings || settings.LastIssue >= ISSUE) return;
    settings.LastIssue = ISSUE;
    Open();
  }

  public void Open() {
    _stage.Visible = true;
    _landing?.Kill();
    _landing = CreateTween();
    // Thrown on the table: it comes from close to the eyes, and lies there a little crooked.
    SoundManager.Instance?.PlayRustle(0.45f);
    _sheet.Modulate = new Color(1f, 1f, 1f, 0f);
    _landing.TweenMethod(Callable.From<float>(Land), 0f, 1f, 0.34).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _landing.TweenCallback(Callable.From(() => SoundManager.Instance?.PlayBook(0.8f)));
    _landing.TweenMethod(Callable.From<float>(t => _sheet.Scale = Vector2.One * (1f + (0.012f * Mathf.Sin(t * Mathf.Pi)))), 0f, 1f, 0.16);
  }

  private void Land(float t) {
    _sheet.Modulate = new Color(1f, 1f, 1f, Mathf.Min(1f, t * 2.5f));
    _sheet.Scale = Vector2.One * Mathf.Lerp(1.5f, 1f, t);
    _sheet.RotationDegrees = Mathf.Lerp(9f, TILT, t);
  }

  public void Close() {
    _landing?.Kill();
    _stage.Visible = false;
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
    if (key.Keycode is Key.Escape or Key.Enter or Key.KpEnter or Key.Space) Close();
    GetViewport().SetInputAsHandled();
  }
}
