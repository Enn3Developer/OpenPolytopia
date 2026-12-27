namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// The newspaper of the table: what is new in the game, for who has already played it. It lands on the screen once for every
/// issue, and can be read again from the settings.
/// </summary>
internal sealed partial class Gazette : Dialog {
  /// <summary>One for every release with something to tell. Whoever has read the last one doesn't get it again.</summary>
  public const int ISSUE = 5;

  private const float WIDTH = 940f, TILT = -0.9f;
  private const string PAPER_NAME = "The Square Gazette", DATE_LINE = "Faithful news from all four corners", PRICE = "Still 1 coin";

  private static readonly Color _paper = Color.FromHtml("#F3EAD4"), _fold = Color.FromHtml("#D9CBAA");

  /// <summary>Something that has happened: a picture, a title and a few words.</summary>
  private readonly record struct Story(Func<Texture2D> Picture, string Title, string Words);

  private static readonly Story[] _stories = [
    new(() => PortraitStudio.Model("table/paint_pot", Palette.OfPaint(2), 45f, -28f), "Brass and paint run low", "Press Paint your set in the lobby: 20 pots, 32 symbols, and stands of wood, brass, slate, or marble. Crests hang over capitals. The wind took two."),
    new(() => PortraitStudio.Model("table/cat_head_awake", SleepingCat.ColorOf(Cat.Ginger), 45f, -8f), "Cat ignores whole match", "Everyone may pick the table cloth, drink, plant, and cat next to the board. Three cities fell by noon. The cat did not open one eye."),
    new(() => PortraitStudio.Model("table/gramophone", Palette.OfPaint(1), 60f, -16f), "Gramophone runs all day", "Each of the 16 tribes has a tune now, and yours plays first. Click the gramophone to change it. A dog howled in key."),
    new(() => PortraitStudio.Token("door"), "Hosts bend the old rules", "Six house rule cards let the host change a match. They give no medals and skip the rankings. Fred won anyway and still complained."),
    new(() => Portraits.Building(BuildingType.Windmill, TribeType.Bardur, Palette.OfPaint(3), 4), "Scaffolds rise in town", "Builders set scaffolds as mills, markets, and temples grow each level. New people walk into the city one by one. One carried a duck."),
    new(() => Portraits.Building(BuildingType.Lighthouse, TribeType.Imperius, Palette.OfPaint(1)), "Four towers shine at night", "The four corner lighthouses now sit on their own tiles. Each finder adds a floor in their color, and they shine at night. Two owls moved away."),
  ];

  private static readonly string[] _classifieds = [
    "LOST: Clouds over unknown lands. View is better now. No reward.",
    "LOST TOWN: Someone clicked city, then pencil. We are \"Mud\" now.",
    "SETTINGS: Every keyboard shortcut may be changed. Otto moved Z.",
    "WATCH: Two shields on a unit mean extra defense. Walls give most.",
    "SHOE SHOP: Roads that reach the capital got paved. Boot sales fell.",
    "SKATERS: Ships land units on ice; any unit breaks it. No rink.",
    "HELP: My windmill must sit by a farm, my market by a mill or forge.",
    "GOSSIP: Nobody sees which technologies others learn now. Dull.",
    "RUMOR: Only Elyrion see glowing bellflowers by hidden ruins. Odd.",
    "ODD: 16 locked boxes on the workbench. Everyone looks away fast.",
    "MONK: Altar of Peace counts 5 quiet turns only after Meditation.",
    "STILL FOR SALE: My oak stool, two legs and a wedge. Two coins.",
  ];

  private readonly PanelContainer _sheet;
  private Tween? _landing;

  public Gazette() {
    var paper = new StyleBoxFlat { BgColor = _paper, BorderColor = _fold, ShadowColor = new Color(0f, 0f, 0f, 0.42f), ShadowSize = 22, ShadowOffset = new Vector2(0f, 12f) };
    paper.SetBorderWidthAll(1);
    (paper.ContentMarginLeft, paper.ContentMarginRight, paper.ContentMarginTop, paper.ContentMarginBottom) = (30f, 30f, 20f, 20f);

    var stories = Ui.Grid(3, 22, 14, [.. _stories.Select(Piece)]);
    var done = Ui.Button("Fold it", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 46f);
    done.SizeFlagsVertical = SizeFlags.ShrinkEnd;
    var ads = Ui.Grid(2, 26, 1, [.. _classifieds.Select(ad => Ui.Text(ad, "Caption").Sized(13))]);

    _sheet = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(WIDTH, 0f) };
    _sheet.AddThemeStyleboxOverride("panel", paper);
    // It turns around its middle, and nobody knows where that is before the words have found their lines.
    _sheet.Resized += () => _sheet.PivotOffset = _sheet.Size * 0.5f;
    _sheet.AddChild(Ui.Column(10, Masthead(), Line(2f), Lead(), Line(1f), stories, Line(1f), Ui.Row(16, ads.Grow(), done)));
    Furnish(_sheet);
  }

  private static VBoxContainer Masthead() {
    var name = Ui.Text(PAPER_NAME, "Display", align: HorizontalAlignment.Center).Sized(50).Grow();
    var (issue, price) = (Ui.Text($"No. {ISSUE}", "Caption").Sized(14), Ui.Text(PRICE, "Caption", align: HorizontalAlignment.Right).Sized(14));
    foreach (var ear in (Label[])[issue, price]) ear.CustomMinimumSize = new Vector2(96f, 0f);
    return Ui.Column(-6, Ui.Row(0, issue, name, price), Ui.Text(DATE_LINE, "Caption", align: HorizontalAlignment.Center).Sized(14));
  }

  private static HBoxContainer Lead() {
    var words = Ui.Column(4,
      Ui.Text("Village takes up painting", "Title").Sized(30),
      Ui.Paragraph("Until yesterday, every match used the same units. Now everyone insists on painting wood, carving crests, naming cities, and picking stands and victory moves like a somersault. Even the table cloth, drink, plant, music, and sleeping cat are chosen at will. The town clerk called it untidy and went home early.").Sized(16)).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    return Ui.Row(22, Print(Crests.Picture(new Kit { Shape = CrestShape.Shield, Pattern = CrestPattern.Quarters, SecondPaint = 18, Symbol = CrestSymbol.Fox, Ink = 17 }, Palette.OfPaint(2)), 158f, 62f), words);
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
    Appear();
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

  protected override void OnVanished() => _landing?.Kill();

  /// <summary>Whoever holds it in their hands does nothing else.</summary>
  protected override bool Takes(InputEventKey key) {
    if (key.Echo) return false;
    if (key.Keycode is Key.Escape or Key.Enter or Key.KpEnter or Key.Space) Close();
    return true;
  }
}
