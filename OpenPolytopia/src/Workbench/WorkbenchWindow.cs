namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// Where players paint their set: some pieces on a turntable, and next to it the drawers with the paints, the crests, the woods and the dances.
/// There is nothing to confirm: whatever is taken out of a drawer is on the pieces right away, and everybody else sees it, too.
/// </summary>
internal sealed partial class WorkbenchWindow : Control {
  private const float DRAWER_WIDTH = 520f, DRAWER_HEIGHT = 392f;
  private const float POT = 74f, SMALL = 64f, SYMBOL = 58f, DOT = 30f;
  private const int PAINTS_IN_A_ROW = 5, DOTS_IN_A_ROW = 10, SYMBOLS_IN_A_ROW = 8;

  private enum Drawer { Paint, Crest, Symbol, Stand, Party }

  private readonly Dictionary<Drawer, Button> _tabs = [];
  /// <summary>Everything in the open drawer, and whether it's what the set has now.</summary>
  private readonly List<(Button Button, Func<Kit, bool> IsTaken)> _things = [];
  private readonly List<(TextureRect Picture, Func<Texture2D> Take)> _pictures = [];

  private Control _stage = null!, _drawer = null!;
  private MarginContainer _table = null!;
  private Label _name = null!;
  private SetStage? _set;
  private Drawer _open = Drawer.Paint;
  private TribeType _tribe;

  public bool Shown => _stage.Visible;
  /// <summary>Raised when it goes away.</summary>
  public event Action? Closed;

  public WorkbenchWindow() => MouseFilter = MouseFilterEnum.Ignore;

  public override void _Ready() {
    _table = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(430f, 424f) };
    _name = Ui.Text("", "Caption", align: HorizontalAlignment.Center);
    _name.CustomMinimumSize = new Vector2(0f, 22f);
    foreach (var drawer in Enum.GetValues<Drawer>()) _tabs[drawer] = Ui.Toggle(TitleOf(drawer), "TabButton", _ => OpenDrawer(drawer)).Grow();
    _drawer = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(DRAWER_WIDTH, DRAWER_HEIGHT) };
    var die = new RollingDie(() => { }, "Surprise me");
    die.Landed += TakeAnything;
    var done = Ui.Button("Done", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 46f);
    _stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(16,
      Ui.NamePlate(Ui.Text("Your set"), 56f, centered: true, room: 6f),
      Ui.Row(22,
        Ui.Column(6, _table, Ui.Row(10, die, Ui.Text("Or let the die decide", "Caption")).Centered()),
        Ui.Column(10, Ui.Row(6, [.. _tabs.Values]), Ui.Panel("Inset", Ui.Column(6, _drawer, _name)))),
      done.Centered())), Close);
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Close();
    GetViewport().SetInputAsHandled();
  }

  /// <param name="tribe">Whose pieces are on the table.</param>
  public void Open(TribeType tribe) {
    _tribe = tribe;
    Ui.Clear(_table);
    _table.AddChild(_set = new SetStage(tribe, MySet.Kit, MySet.Color));
    _stage.Visible = true;
    OpenDrawer(_open);
  }

  public void Close() {
    if (!Shown) return;
    _stage.Visible = false;
    Ui.Clear(_table);
    _set = null;
    Closed?.Invoke();
  }

  private static string TitleOf(Drawer drawer) => drawer switch {
    Drawer.Crest => "Crest",
    Drawer.Symbol => "Symbol",
    Drawer.Stand => "Stand",
    Drawer.Party => "Party",
    _ => "Paint",
  };

  // Drawers --------------------------------------------------------------------------------------------------------------------------

  private void OpenDrawer(Drawer drawer) {
    _open = drawer;
    foreach (var (tab, button) in _tabs) button.SetPressedNoSignal(tab == drawer);
    _things.Clear();
    _pictures.Clear();
    Ui.Clear(_drawer);
    _drawer.AddChild(drawer switch {
      Drawer.Crest => CrestDrawer(),
      Drawer.Symbol => SymbolDrawer(),
      Drawer.Stand => StandDrawer(),
      Drawer.Party => PartyDrawer(),
      _ => PaintDrawer(),
    });
    Mark();
  }

  private static GridContainer Shelf(int columns, int gap) {
    var shelf = new GridContainer { Columns = columns, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    foreach (var side in (string[])["h_separation", "v_separation"]) shelf.AddThemeConstantOverride(side, gap);
    return shelf;
  }

  private Control PaintDrawer() {
    var shelf = Shelf(PAINTS_IN_A_ROW, 8);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      shelf.AddChild(Thing(Paints.All[paint].Name, new Vector2(POT + 18f, POT + 12f), () => PortraitStudio.Model("table/paint_pot", TechCatalog.PaintColor(paint), 45f, -34f), POT,
        kit => kit.Paint == paint || (kit.Paint == 0 && paint == 1), kit => kit with { Paint = paint }));
    }
    return shelf;
  }

  private Control CrestDrawer() {
    var shapes = Shelf(Enum.GetValues<CrestShape>().Length, 8);
    foreach (var shape in Enum.GetValues<CrestShape>())
      shapes.AddChild(Thing(shape.ToString(), new Vector2(SMALL + 24f, SMALL + 14f), () => Crests.Picture(MySet.Kit with { Shape = shape }, MySet.Color), SMALL, kit => kit.Shape == shape, kit => kit with { Shape = shape }));
    var patterns = Shelf(5, 8);
    foreach (var pattern in Enum.GetValues<CrestPattern>()) {
      patterns.AddChild(Thing(TechCatalog.Spaced(pattern.ToString()), new Vector2(SMALL + 24f, SMALL + 8f), () => Crests.Picture(MySet.Kit with { Pattern = pattern }, MySet.Color), SMALL - 4f,
        kit => kit.Pattern == pattern, kit => kit with { Pattern = pattern }));
    }
    return Ui.Column(12, shapes, Ui.Rule(), patterns, Dots(kit => kit.SecondPaint, (kit, paint) => kit with { SecondPaint = paint, Pattern = kit.Pattern == CrestPattern.Plain ? CrestPattern.Half : kit.Pattern }));
  }

  private Control SymbolDrawer() {
    var shelf = Shelf(SYMBOLS_IN_A_ROW, 5);
    foreach (var symbol in Enum.GetValues<CrestSymbol>().Where(symbol => symbol != CrestSymbol.None)) {
      shelf.AddChild(Thing(TechCatalog.Spaced(symbol.ToString()), new Vector2(SYMBOL, SYMBOL + 2f), () => PortraitStudio.Model($"crest/symbol_{symbol.ToString().ToLowerInvariant()}", UiTheme.InkDeep, 45f, -4f), SYMBOL - 18f,
        kit => kit.Symbol == symbol, kit => kit with { Symbol = kit.Symbol == symbol && kit.Pattern != CrestPattern.Plain ? CrestSymbol.None : symbol }));
    }
    return Ui.Column(12, shelf, Dots(kit => kit.Ink, (kit, paint) => kit with { Ink = paint, Symbol = kit.Symbol == CrestSymbol.None ? CrestSymbol.Star : kit.Symbol }));
  }

  private Control StandDrawer() {
    var shelf = Shelf(4, 10);
    foreach (var wood in Enum.GetValues<StandWood>()) {
      shelf.AddChild(Thing(Crests.NameOf(wood), new Vector2(112f, 142f), () => PortraitStudio.Scene($"stand/{_tribe}/{MySet.Color.ToHtml()}/{wood}", models => {
        var figure = models.PlaceUnit(TroopType.Archer, _tribe, MySet.Color, stand: Crests.ColorOf(wood));
        figure.RotationDegrees = new Vector3(0f, 45f, 0f);
        return figure;
      }, -44f), 106f, kit => kit.Stand == wood, kit => kit with { Stand = wood }));
    }
    return shelf;
  }

  private Control PartyDrawer() {
    var shelf = Shelf(2, 12);
    foreach (var cheer in Enum.GetValues<Cheer>()) {
      var button = Ui.Button(Cheers.NameOf(cheer), "CardButton", () => {
        // Whoever takes the same one again wants to see it once more.
        if (MySet.Kit.Cheer == cheer) _set?.Cheer();
        else Take(MySet.Kit with { Cheer = cheer });
      });
      button.CustomMinimumSize = new Vector2(236f, 74f);
      _things.Add((button, kit => kit.Cheer == cheer));
      shelf.AddChild(button);
    }
    return shelf;
  }

  // What is in them ------------------------------------------------------------------------------------------------------------------------

  /// <summary>Something that can be taken out of a drawer: its picture says what it is, and its name is written below when the pointer is on it.</summary>
  private Button Thing(string name, Vector2 size, Func<Texture2D> picture, float width, Func<Kit, bool> isTaken, Func<Kit, Kit> take) {
    var button = Ui.Button("", "CardButton", () => Take(take(MySet.Kit)));
    button.CustomMinimumSize = size;
    var print = Ui.Picture(picture(), width, width);
    button.AddChild(print);
    print.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
    (print.OffsetLeft, print.OffsetRight, print.OffsetTop, print.OffsetBottom) = (-width * 0.5f, width * 0.5f, -width * 0.5f, width * 0.5f);
    Names(button, name);
    _things.Add((button, isTaken));
    _pictures.Add((print, picture));
    return button;
  }

  private void Names(Button button, string name) {
    button.SetMeta("name", name);
    button.MouseEntered += () => _name.Text = name;
    button.MouseExited += () => _name.Text = NameOfTaken();
  }

  private string NameOfTaken() => _things.Find(thing => thing.IsTaken(MySet.Kit)).Button is { } taken && taken.HasMeta("name") ? taken.GetMeta("name").AsString() : "";

  /// <summary>All the paints once more, as small as they can be, for the parts of a crest.</summary>
  private Control Dots(Func<Kit, byte> which, Func<Kit, byte, Kit> take) {
    var shelf = Shelf(DOTS_IN_A_ROW, 7);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      var dot = new PaintDot(TechCatalog.PaintColor(paint), DOT);
      dot.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        Take(take(MySet.Kit, paint));
      };
      Names(dot, Paints.All[paint].Name);
      _things.Add((dot, kit => which(kit) == paint));
      shelf.AddChild(dot);
    }
    return shelf;
  }

  private void Take(Kit kit) {
    MySet.Paint(kit);
    _set?.Show(MySet.Kit, MySet.Color);
    Mark();
  }

  /// <summary>Shows what the set has now.</summary>
  private void Mark() {
    var kit = MySet.Kit;
    foreach (var (button, isTaken) in _things) {
      if (button is PaintDot dot) dot.IsTaken = isTaken(kit);
      else button.ThemeTypeVariation = isTaken(kit) ? "CardPrimaryButton" : "CardButton";
    }
    foreach (var (picture, take) in _pictures) picture.Texture = take();
    _name.Text = NameOfTaken();
  }

  /// <summary>A set that nobody would have thought of, but not one that nobody could look at.</summary>
  private void TakeAnything() {
    static T Any<T>() where T : struct, Enum => Enum.GetValues<T>()[Random.Shared.Next(Enum.GetValues<T>().Length)];
    static byte Another(params byte[] others) {
      var free = Enumerable.Range(1, Paints.COUNT).Select(i => (byte)i).Where(paint => !others.Any(other => Paints.AreAlike(paint, other))).ToList();
      return free[Random.Shared.Next(free.Count)];
    }
    var paint = Another(Math.Max((byte)1, MySet.Kit.Paint));
    var second = Another(paint);
    var symbols = Enum.GetValues<CrestSymbol>();
    Take(new Kit {
      Paint = paint, SecondPaint = second, Ink = Another(paint, second), Shape = Any<CrestShape>(), Pattern = Any<CrestPattern>(), Symbol = symbols[1 + Random.Shared.Next(symbols.Length - 1)],
      Stand = Any<StandWood>(), Cheer = Any<Cheer>(),
    });
  }
}
