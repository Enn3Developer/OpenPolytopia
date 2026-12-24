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
  public const int ISSUE = 4;

  private const float WIDTH = 940f, TILT = -0.9f;
  private const string PAPER_NAME = "The Square Gazette", DATE_LINE = "All the news that fits on a tile", PRICE = "Price: 1 coin";

  private static readonly Color _paper = Color.FromHtml("#F3EAD4"), _fold = Color.FromHtml("#D9CBAA");

  /// <summary>Something that has happened: a picture, a title and a few words.</summary>
  private readonly record struct Story(Func<Texture2D> Picture, string Title, string Words);

  private static readonly Story[] _stories = [
    new(() => PortraitStudio.Head(TribeType.Luxidoor, UiTheme.Sea), "Sixteenth tribe arrives, late", "The Luxidoor have a palace, an elephant and no education. Asked what took them so long, they said that they were choosing the hat."),
    new(() => PortraitStudio.Token("robot"), "Bots want names, get them", "Old Stump, Dovetail Dora and 34 colleagues have a temper and a tongue. Hard is finally hard, but press H and one of them will even give you advice."),
    new(() => DayCalendar.Picture(13), "One match a day", "The same land, the same tribe and one try for everybody. Mondays are kind. Saturdays are not."),
    new(() => PortraitStudio.Unit(TroopType.Mermaid, TribeType.Aquarion, UiTheme.Sea), "Ground floor flooded", "Aquarion call it home. Polaris slide, Cymanti recycle, Elyrion build on mountains: four tribes play by rules of their own now."),
    new(() => PortraitStudio.Token("hourglass"), "What did I miss?", "Come back to a match and see what they did to you, move by move, from where you left it."),
    new(() => PortraitStudio.Token("rulebook"), "Rules found in the box", "They were under the pieces all the time. Press F1, or ?, wherever you are, and read what the piece in front of you can do."),
  ];

  private static readonly string[] _classifieds = [
    "FOR SALE: stool, hardly used. Has all of its legs.",
    "LESSONS: throwing faces at friends. Press E.",
    "THE POST: new versions come to your table on their own.",
    "PORTRAITS: your table, on good paper. Press P.",
    "WARNING: click an enemy to see where it can go.",
    "DOCTOR: the band at your feet is your health. Hold Alt for numbers.",
    "CENSUS: click a city, and all its units light up.",
    "LOST: daylight, around five. A candle has been lit.",
    "CORRECTION: turn one had two coins too many. Sorry.",
    "NOTICE: things on the table can be touched.",
    "MEDALS: twenty, on a shelf in your profile. Three are secret.",
    "TONIGHT: a tune for late hours, and one for snow.",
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
      Ui.Text("Server moves into living room", "Title").Sized(30),
      Ui.Paragraph("It has always lived far away. Now there is one inside the game as well: choose \"On this computer\" and play with the bots, without internet and without an account. There is room for friends too: give them a seat and pass the computer around. At the end of every turn the lid of the box falls on the table, and nobody has been caught peeking so far.").Sized(16)).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    return Ui.Row(22, Print(PortraitStudio.Unit(TroopType.Giant, TribeType.Bardur, UiTheme.Sea), 158f, 62f), words);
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
