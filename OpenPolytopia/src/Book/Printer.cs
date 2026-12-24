namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>Prints the pages of the rulebook, with the pieces in the color of whoever reads it and the head of their tribe.</summary>
/// <param name="book">What to print.</param>
/// <param name="reader">Tribe and color of who is reading.</param>
/// <param name="follow">Called with the name of the entry when somebody clicks on a link.</param>
internal sealed class Printer(Almanac book, (TribeType Tribe, Color Color) reader, Action<string> follow) {
  private const int GAP = 14;
  /// <summary>Longer names than this have their meaning after them, and not in a column of its own.</summary>
  private const int SHORT_NAME = 14;
  private const int COLUMNS = 5;
  private const float CHIP_HEIGHT = 54f, CHIP_PICTURE = 46f, CELL_PICTURE = 64f, CELL_HEIGHT = 96f;

  private static readonly CarvedBox _chip = Flat(UiTheme.PaperShade), _chipHot = Flat(Color.FromHtml("#FBE3A6")), _chipDown = Flat(Color.FromHtml("#F0CF82"));
  private static readonly CarvedBox _cellHot = Flat(Color.FromHtml("#FBE9BC"));

  private readonly PlateMaker _plates = new(book, reader.Tribe, reader.Color);

  private static CarvedBox Flat(Color color) => new() { Face = color, Cut = 9f, Bevel = 0f, Depth = 0f };

  // Pages ------------------------------------------------------------------------------------------------------------------

  /// <summary>One of the two pages of a spread.</summary>
  /// <param name="spread">What is open.</param>
  /// <param name="place">How many spreads there are before it.</param>
  /// <param name="left">Which of the two.</param>
  public BookPage Page(Spread spread, int place, bool left) {
    var paint = spread.Chapter?.PaintOf() ?? UiTheme.Brass;
    var print = spread switch {
      { Entry: { } entry } => left ? Front(entry, paint) : Back(entry, paint),
      { Chapter: { } chapter } => Shelves(left ? spread.Left : spread.Right, chapter, left, isFirst: Spreads.Shared.BeginningOf(chapter) == place),
      _ => left ? Title() : Contents(),
    };
    return new BookPage(left, place == 0 ? 0 : (place * 2) + (left ? 0 : 1), paint, print);
  }

  private static Label Head(string title, Color paint) => Ui.Text(title, "Heading", paint);

  /// <summary>Name, picture and numbers of an entry, and what is good to know but not needed.</summary>
  private Control Front(RuleEntry entry, Color paint) {
    var name = Ui.Text(entry.Name, "Title").Sized(entry.Name.Length > 18 ? 34 : 40);
    var picture = Ui.Picture(_plates.Big(entry), 0f, 120f).Tall();
    var story = Ui.Paragraph(entry.Story).Sized(19);
    var page = Ui.Column(8, Ui.Column(-6, Ui.Text(entry.Kind, "Strong", paint), name), picture, story);
    if (entry.Measures.Count > 0) page.AddChild(Numbers(entry.Measures));
    foreach (var section in entry.Sections.Where(section => section.Aside)) page.AddChild(Print(section, paint));
    return page;
  }

  private Control Back(RuleEntry entry, Color paint) => Ui.Column(GAP, [.. entry.Sections.Where(section => !section.Aside).Select(section => Print(section, paint))]);

  private VBoxContainer Print(Section section, Color paint) {
    var column = Ui.Column(6);
    if (section.Title.Length > 0) column.AddChild(Head(section.Title, paint));
    var facts = section.Passages.OfType<Fact>().ToList();
    foreach (var passage in section.Passages) {
      if (passage is Fact fact) {
        // They are written all together, one below the other.
        if (fact == facts[0]) column.AddChild(facts.All(one => one.Name.Length <= SHORT_NAME) ? Table(facts) : List(facts));
        continue;
      }
      column.AddChild(passage switch {
        Words words => Ui.Paragraph(words.Text),
        Cards { Small: true } cards => Grid(cards.To.Select(link => Cell(link.Id))),
        Cards cards => Chips(cards.To),
        Versus versus => Sides(versus),
        Figures figures => Gifts(figures.Of),
        Keys keys => KeyCaps(keys.Of),
        _ => throw new ArgumentOutOfRangeException(nameof(section), passage, "nobody knows how to print this"),
      });
    }
    return column;
  }

  // Words --------------------------------------------------------------------------------------------------------------------

  private static GridContainer Table(List<Fact> facts) {
    var table = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
    table.AddThemeConstantOverride("h_separation", 12);
    table.AddThemeConstantOverride("v_separation", 4);
    foreach (var fact in facts) {
      var name = Ui.Text(fact.Name, "Strong");
      name.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
      table.AddChild(name);
      var meaning = Ui.Paragraph(fact.Meaning);
      meaning.Paint(UiTheme.InkSoft);
      table.AddChild(meaning);
    }
    return table;
  }

  private static VBoxContainer List(List<Fact> facts) => Ui.Column(5, [.. facts.Select(fact => {
    var line = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
    line.AddThemeFontOverride("bold_font", GD.Load<Font>("res://assets/ui/fonts/body_strong.tres"));
    foreach (var size in (string[])["normal_font_size", "bold_font_size"]) line.AddThemeFontSizeOverride(size, 17);
    line.AddThemeColorOverride("default_color", UiTheme.InkSoft);
    line.Text = $"[b][color=#{UiTheme.Ink.ToHtml(false)}]{fact.Name}[/color][/b]  {fact.Meaning}";
    return line;
  })]);

  private static HBoxContainer Numbers(IReadOnlyList<Measure> measures) => Ui.Row(0, [.. measures.Select(measure => {
    var value = Ui.Row(3, Ui.Token(measure.Token, 30f), Ui.Text(measure.Value, "Number"));
    value.Alignment = BoxContainer.AlignmentMode.Center;
    return Ui.Column(-3, value, Ui.Text(measure.Name, "Caption", align: HorizontalAlignment.Center)).Grow();
  })]);

  private static HFlowContainer KeyCaps((string Key, string Meaning)[] keys) {
    var row = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    row.AddThemeConstantOverride("h_separation", 20);
    row.AddThemeConstantOverride("v_separation", 6);
    foreach (var (key, meaning) in keys) row.AddChild(Ui.Row(8, Ui.Pill(key, UiTheme.Walnut), Ui.Text(meaning)));
    return row;
  }

  // Links ----------------------------------------------------------------------------------------------------------------------

  private Button Clickable(string id, CarvedBox? rest) {
    var button = Ui.Button("", "", () => follow(id));
    foreach (var (state, look) in ((string, StyleBox)[])[("normal", rest ?? (StyleBox)new StyleBoxEmpty()), ("hover", rest == null ? _cellHot : _chipHot), ("pressed", _chipDown), ("focus", new StyleBoxEmpty())]) button.AddThemeStyleboxOverride(state, look);
    return button;
  }

  /// <summary>Two in a row, each with a picture, a name and a few words.</summary>
  private GridContainer Chips(IReadOnlyList<Link> links) {
    var grid = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) grid.AddThemeConstantOverride(side, 8);
    foreach (var link in links) {
      var name = Ui.Paragraph(book[link.Id]?.Name ?? link.Id, "CardName");
      name.AddThemeConstantOverride("line_spacing", -5);
      var words = Ui.Column(-4, name).Grow();
      words.Alignment = BoxContainer.AlignmentMode.Center;
      if (link.Note.Length > 0) words.AddChild(Ui.Text(link.Note, "Caption"));
      var picture = Ui.Picture(_plates.Small(link.Id), CHIP_PICTURE, CHIP_PICTURE);
      picture.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      var content = Ui.Margin(6, 0, 6, 0, Ui.Row(8, picture, words));
      var chip = Clickable(link.Id, _chip);
      chip.CustomMinimumSize = new Vector2((BookPage.Room.X - 8f) / 2f, CHIP_HEIGHT);
      chip.AddChild(content);
      content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
      grid.AddChild(chip);
    }
    return grid;
  }

  /// <summary>A picture with its name below: they stand next to each other like pieces in a box.</summary>
  private Button Cell(string id) {
    var name = Ui.Paragraph(book[id]?.Name ?? id, "CardName", HorizontalAlignment.Center);
    (name.AutowrapMode, name.VerticalAlignment) = (TextServer.AutowrapMode.Word, VerticalAlignment.Top);
    name.AddThemeConstantOverride("line_spacing", -6);
    var content = Ui.Column(-2, Ui.Picture(_plates.Small(id), CELL_PICTURE, CELL_PICTURE).Centered(), name);
    var cell = Clickable(id, null);
    cell.CustomMinimumSize = new Vector2(BookPage.Room.X / COLUMNS, CELL_HEIGHT);
    cell.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    return cell;
  }

  private static GridContainer Grid(IEnumerable<Button> cells, int columns = COLUMNS) {
    var grid = new GridContainer { Columns = columns, MouseFilter = Control.MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) grid.AddThemeConstantOverride(side, 0);
    foreach (var cell in cells) grid.AddChild(cell);
    return grid;
  }

  /// <summary>Who to look for on the first line, who to avoid on the second.</summary>
  private VBoxContainer Sides(Versus versus) {
    HBoxContainer Side(string title, IReadOnlyList<Link> others, string nobody) {
      var name = Ui.Paragraph(title, "Strong");
      (name.SizeFlagsHorizontal, name.CustomMinimumSize) = (Control.SizeFlags.ShrinkBegin, new Vector2(BookPage.Room.X - (BookPage.Room.X / COLUMNS * Versus.MOST), 0f));
      return Ui.Row(0, name, others.Count > 0 ? Grid(others.Select(link => Cell(link.Id)), Versus.MOST) : Ui.Paragraph(nobody, "Caption"));
    }
    return Ui.Column(0, Side("Good against", versus.Good, "Nobody."), Side("Bad against", versus.Bad, "Nobody, as long as it's one at a time."));
  }

  private HBoxContainer Gifts(IReadOnlyList<Figure> gifts) => Ui.Row(8, [.. gifts.Select(gift => {
    var words = Ui.Column(-3, Ui.Text(gift.Name, "CardName"), Ui.Paragraph(gift.Note, "Caption")).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    return Ui.Row(8, Ui.Picture(_plates.Figure(gift.Picture), 76f, 70f), words).Grow();
  })]);

  // The first pages --------------------------------------------------------------------------------------------------------------

  private Control Title() {
    var name = Ui.Text("The Rulebook", "Display", align: HorizontalAlignment.Center).Sized(52);
    var words = Ui.Paragraph("Keep it next to the board, and don't read it all at once.", align: HorizontalAlignment.Center).Sized(19);
    var hint = Ui.Row(8, Ui.Pill("F1", UiTheme.Walnut), Ui.Text("opens it wherever you are")).Centered();
    return Ui.Column(10, new Control { CustomMinimumSize = new Vector2(0f, 6f) }, Ui.Picture(PortraitStudio.Wordmark(), 0f, 70f), name, Ui.Picture(_plates.Cover(), 0f, 200f).Tall(), words, hint);
  }

  private Control Contents() {
    var list = Ui.Column(8, Head("What is in it", UiTheme.Brass));
    foreach (var chapter in Enum.GetValues<Chapter>()) {
      var words = Ui.Column(-4, Ui.Text(chapter.TitleOf(), "Heading", chapter.PaintOf()), Ui.Paragraph(chapter.PromiseOf(), "Caption")).Grow();
      words.Alignment = BoxContainer.AlignmentMode.Center;
      var content = Ui.Margin(10, 0, 10, 0, Ui.Row(12, Ui.Token(chapter.TokenOf(), 52f), words));
      var row = Clickable(Spreads.IdOf(chapter), _chip);
      row.CustomMinimumSize = new Vector2(0f, 74f);
      row.AddChild(content);
      content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
      list.AddChild(row);
    }
    return list;
  }

  /// <summary>The beginning of a chapter: everything in it, ready to be picked.</summary>
  private Control Shelves(IReadOnlyList<Shelf> shelves, Chapter chapter, bool left, bool isFirst) {
    var page = Ui.Column(GAP - 4);
    if (left && isFirst) page.AddChild(Ui.Row(12, Ui.Token(chapter.TokenOf(), 54f), Ui.Column(-6, Ui.Text(chapter.TitleOf(), "Title").Sized(38), Ui.Text(chapter.PromiseOf(), "Caption"))));
    foreach (var shelf in shelves) {
      var column = Ui.Column(2);
      if (shelf.Title.Length > 0) column.AddChild(Head(shelf.Title, chapter.PaintOf()));
      column.AddChild(chapter == Chapter.Rules ? Lines(shelf.Ids) : Grid(shelf.Ids.Select(Cell)));
      page.AddChild(column);
    }
    return page;
  }

  /// <summary>Lessons have an order: a number says which one comes next.</summary>
  private VBoxContainer Lines(IReadOnlyList<string> lessons) => Ui.Column(6, [.. lessons.Select(id => {
    var number = Ui.Text($"{Spreads.Shared.PlaceOf(id) - Spreads.Shared.BeginningOf(Chapter.Rules)}", "Number", Chapter.Rules.PaintOf(), HorizontalAlignment.Center);
    number.CustomMinimumSize = new Vector2(30f, 0f);
    var content = Ui.Margin(8, 0, 10, 0, Ui.Row(10, number, Ui.Token(_plates.TokenOf(id), 40f), Ui.Text(book[id]!.Name, "Strong").Sized(19)));
    var row = Clickable(id, _chip);
    row.CustomMinimumSize = new Vector2(0f, 56f);
    row.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    return row;
  })]);
}
